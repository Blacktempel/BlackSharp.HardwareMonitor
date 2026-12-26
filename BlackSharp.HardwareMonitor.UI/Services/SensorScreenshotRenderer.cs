// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using System.Runtime.InteropServices;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Renders the hardware tree to a PNG in reusable bitmap bands.
    /// </summary>
    internal static class SensorScreenshotRenderer
    {
        #region Fields

        /// <summary>
        /// Defines the height of the column header in pixels.
        /// </summary>
        private const int ColumnHeaderHeight = 30;

        /// <summary>
        /// Defines the outer padding in pixels.
        /// </summary>
        private const int ContentPadding = 20;

        /// <summary>
        /// Defines the default text size in device-independent pixels.
        /// </summary>
        private const double DefaultFontSize    = 13.0;

        /// <summary>
        /// Defines the row height in pixels.
        /// </summary>
        private const int RowHeight = 22;

        /// <summary>
        /// Defines the default image width in pixels.
        /// </summary>
        private const int    DefaultWidth       = 1400;

        /// <summary>
        /// Limits the reusable rendering bitmap to this many rows of pixels.
        /// </summary>
        private const int MaximumBandHeight = 1024;

        /// <summary>
        /// Defines the maximum image width in pixels.
        /// </summary>
        private const int    MaximumWidth       = 1600;

        /// <summary>
        /// Defines the minimum text size in device-independent pixels.
        /// </summary>
        private const double MinimumFontSize    = 8.0;

        /// <summary>
        /// Defines the minimum image width in pixels.
        /// </summary>
        private const int    MinimumWidth       = 1000;

        /// <summary>
        /// Defines the subtitle height in pixels.
        /// </summary>
        private const int SubtitleHeight = 24;

        /// <summary>
        /// Defines the title height in pixels.
        /// </summary>
        private const int TitleHeight = 42;

        /// <summary>
        /// Defines the vertical position of the first table row in pixels.
        /// </summary>
        private const int FirstRowOffset = ContentPadding + TitleHeight + SubtitleHeight + ColumnHeaderHeight;

        /// <summary>
        /// Defines the number of sensor rows that fit in a band with the header and bottom padding.
        /// </summary>
        private const int RowsPerBand = (MaximumBandHeight - FirstRowOffset - ContentPadding) / RowHeight;

        /// <summary>
        /// Defines the byte count per pixel in the RGBA and BGRA render targets.
        /// </summary>
        private const int BytesPerPixel = 4;

        #endregion

        #region Public

        /// <summary>
        /// Renders the selected hardware and writes its rows to a single PNG.
        /// </summary>
        /// <param name="hardware">The roots of the hardware tree.</param>
        /// <param name="stream">The writable PNG output stream.</param>
        /// <param name="options">The width, typography, theme and SMBIOS selection.</param>
        /// <param name="cancellationToken">The token checked for each render band.</param>
        /// <exception cref="ArgumentNullException"><paramref name="hardware"/> or <paramref name="stream"/> is null.</exception>
        /// <exception cref="OperationCanceledException">The cancellation token is signaled.</exception>
        /// <exception cref="InvalidOperationException">The render target has an unsupported pixel format.</exception>
        /// <exception cref="OverflowException">The image height exceeds the PNG dimension range.</exception>
        public static void Render(
            IReadOnlyList<HardwareTreeNodeViewModel> hardware,
            Stream stream,
            SensorScreenshotRenderOptions options,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(hardware);
            ArgumentNullException.ThrowIfNull(stream);

            cancellationToken.ThrowIfCancellationRequested();

            var normalizedOptions = NormalizeOptions(options);
            var rows              = FlattenRows(hardware, normalizedOptions);
            var layout            = CreateLayout(rows.Count, normalizedOptions);
            var maximumHeight     = Math.Min(MaximumBandHeight, layout.Height);
            var rowCount          = Math.Max(1, rows.Count);
            var stride            = layout.Width * BytesPerPixel;

            using var bitmap = new RenderTargetBitmap(new PixelSize(layout.Width, maximumHeight));
            var sourceIsBgra = bitmap.Format == PixelFormat.Bgra8888;

            if (!sourceIsBgra && bitmap.Format != PixelFormat.Rgba8888)
            {
                throw new InvalidOperationException("The sensor screenshot render target uses an unsupported pixel format.");
            }

            using var png = new SensorScreenshotPngWriter(stream, layout.Width, layout.Height);

            var pixels = new byte[stride * maximumHeight];
            var buffer = GCHandle.Alloc(pixels, GCHandleType.Pinned);

            try
            {
                var address = buffer.AddrOfPinnedObject();

                // Draw consecutive row bands into the same bitmap and append their scanlines to the PNG.
                for (int firstRow = 0; firstRow < rowCount;)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var bandRowCount = Math.Min(RowsPerBand, rowCount - firstRow);
                    var nextRow      = firstRow + bandRowCount;
                    var bandHeight   = bandRowCount * RowHeight;

                    if (firstRow == 0)
                    {
                        bandHeight += FirstRowOffset;
                    }

                    if (nextRow == rowCount)
                    {
                        bandHeight += ContentPadding;
                    }

                    using (var context = bitmap.CreateDrawingContext())
                    {
                        DrawBand(context, rows, layout, normalizedOptions, firstRow, bandRowCount, bandHeight);
                    }

                    var bandSize = stride * bandHeight;

                    bitmap.CopyPixels(new PixelRect(0, 0, layout.Width, bandHeight), address, bandSize, stride);
                    png.WriteRows(pixels.AsSpan(0, bandSize), stride, bandHeight, sourceIsBgra);

                    firstRow = nextRow;
                }

                cancellationToken.ThrowIfCancellationRequested();
                png.Complete();
            }
            finally
            {
                buffer.Free();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Appends the included nodes and their child rows in tree order.
        /// </summary>
        /// <param name="nodes">The nodes at the current tree level.</param>
        /// <param name="depth">The depth of the current tree level.</param>
        /// <param name="rows">The flattened rows to append to.</param>
        /// <param name="options">The screenshot options that select SMBIOS rows.</param>
        private static void AddRows(
            IEnumerable<HardwareTreeNodeViewModel> nodes,
            int depth,
            List<SensorScreenshotRow> rows,
            SensorScreenshotRenderOptions options)
        {
            // Append each included node and its descendants from the copied node list.
            foreach (var node in nodes.ToArray())
            {
                if (!options.IncludeSMBIOS && node.IsSMBIOSHardware)
                {
                    continue;
                }

                if (node.HardwareKind is { } kind && options.Categories != null && !options.Categories.Contains(kind))
                {
                    AddRows(node.Children.Where(child => child.HardwareKind.HasValue), depth, rows, options);
                    continue;
                }

                rows.Add(new SensorScreenshotRow(node, depth));

                if (node.Children.Count > 0)
                {
                    AddRows(node.Children, depth + 1, rows, options);
                }
            }
        }

        /// <summary>
        /// Calculates the image height from the header, row count and bottom padding.
        /// </summary>
        /// <param name="rowCount">The number of flattened hardware rows.</param>
        /// <param name="options">The normalized width and text size.</param>
        /// <returns>The dimensions and typography of the complete image.</returns>
        /// <exception cref="OverflowException">The image height exceeds the PNG dimension range.</exception>
        private static SensorScreenshotLayout CreateLayout(int rowCount, SensorScreenshotRenderOptions options)
        {
            var height = checked(FirstRowOffset + Math.Max(1, rowCount) * RowHeight + ContentPadding);

            return new SensorScreenshotLayout(options.Width, height, RowHeight, options.FontSize);
        }

        /// <summary>
        /// Creates a solid brush from three color components.
        /// </summary>
        /// <param name="red">The red component.</param>
        /// <param name="green">The green component.</param>
        /// <param name="blue">The blue component.</param>
        /// <returns>The opaque solid brush.</returns>
        private static IBrush CreateBrush(byte red, byte green, byte blue)
        {
            return new SolidColorBrush(Color.FromRgb(red, green, blue));
        }

        /// <summary>
        /// Draws vertically centered text clipped to a cell.
        /// </summary>
        /// <param name="context">The band's drawing context.</param>
        /// <param name="text">The cell text.</param>
        /// <param name="x">The cell's left edge in pixels.</param>
        /// <param name="y">The cell's top edge in pixels.</param>
        /// <param name="width">The cell width in pixels.</param>
        /// <param name="height">The cell height in pixels.</param>
        /// <param name="foreground">The text brush.</param>
        /// <param name="typeface">The text typeface.</param>
        /// <param name="fontSize">The font size in device-independent pixels.</param>
        /// <param name="alignment">The horizontal text alignment.</param>
        private static void DrawCellText(
            DrawingContext context,
            string text,
            double x,
            double y,
            double width,
            double height,
            IBrush foreground,
            Typeface typeface,
            double fontSize,
            TextAlignment alignment = TextAlignment.Left)
        {
            if (width <= 0.0 || height <= 0.0)
            {
                return;
            }

            using (context.PushClip(new Rect(x, y, width, height)))
            {
                var layout = new TextLayout(
                    text ?? string.Empty,
                    typeface,
                    fontSize,
                    foreground,
                    alignment,
                    TextWrapping.NoWrap,
                    TextTrimming.CharacterEllipsis,
                    maxWidth: width,
                    maxHeight: height);

                layout.Draw(context, new Point(x, y + Math.Max(0.0, (height - layout.Height) / 2.0)));
            }
        }

        /// <summary>
        /// Draws a band of table rows and draws the header in the first band.
        /// </summary>
        /// <param name="context">The band's drawing context.</param>
        /// <param name="rows">The flattened hardware rows.</param>
        /// <param name="layout">The layout of the complete image.</param>
        /// <param name="options">The theme, font family and SMBIOS selection.</param>
        /// <param name="firstRow">The zero-based index of the first row in the band.</param>
        /// <param name="bandRowCount">The number of rows in the band.</param>
        /// <param name="bandHeight">The height of this band in pixels.</param>
        private static void DrawBand(
            DrawingContext context,
            IReadOnlyList<SensorScreenshotRow> rows,
            SensorScreenshotLayout layout,
            SensorScreenshotRenderOptions options,
            int firstRow,
            int bandRowCount,
            int bandHeight)
        {
            var palette = SensorScreenshotPalette.Create(options.IsDarkTheme);

            var titleTypeface = new Typeface(options.FontFamily, FontStyle.Normal, FontWeight.SemiBold, FontStretch.Normal);

            var groupTypeface = titleTypeface;

            var normalTypeface = new Typeface(options.FontFamily, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);

            var valueTypeface = new Typeface("Consolas", FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);

            var separatorPen = new Pen(palette.Border, 1.0);

            // Place the fixed detail and value columns to the right of the name column.
            var    width        = layout.Width;
            double x            = ContentPadding;
            double contentWidth = width - ContentPadding * 2.0;
            double valueWidth   = 250.0;
            double detailWidth  = 370.0;
            var    sensorWidth  = Math.Max(300.0, contentWidth - detailWidth - valueWidth);
            double detailX      = x + sensorWidth;
            double valueX       = detailX + detailWidth;

            context.DrawRectangle(palette.Background, null, new Rect(0, 0, layout.Width, bandHeight));

            double y = 0.0;

            if (firstRow == 0)
            {
                y = ContentPadding;

                DrawCellText(
                    context,
                    LanguageResources.ApplicationTitle,
                    x,
                    y,
                    contentWidth,
                    TitleHeight,
                    palette.Title,
                    titleTypeface,
                    Math.Max(layout.FontSize + 8.0, 18.0));

                y += TitleHeight;

                DrawCellText(
                    context,
                    HardwareMonitorTranslation.SensorScreenshotSubtitle(rows.Count, options.IncludeSMBIOS, DateTime.Now),
                    x,
                    y,
                    contentWidth,
                    SubtitleHeight,
                    palette.MutedText,
                    normalTypeface,
                    Math.Max(layout.FontSize - 1.0, MinimumFontSize));

                y += SubtitleHeight;

                context.DrawRectangle(palette.HeaderBackground, null, new Rect(x, y, contentWidth, ColumnHeaderHeight));

                context.DrawLine(separatorPen, new Point(x, y), new Point(x + contentWidth, y));
                context.DrawLine(
                    separatorPen,
                    new Point(x, y + ColumnHeaderHeight),
                    new Point(x + contentWidth, y + ColumnHeaderHeight));

                DrawCellText(
                    context,
                    LanguageResources.HardwareSensorColumnHeader,
                    x + 8.0,
                    y,
                    sensorWidth - 16.0,
                    ColumnHeaderHeight,
                    palette.Title,
                    groupTypeface,
                    layout.FontSize);
                DrawCellText(
                    context,
                    LanguageResources.TypeDetailsColumnHeader,
                    detailX + 8.0,
                    y,
                    detailWidth - 16.0,
                    ColumnHeaderHeight,
                    palette.Title,
                    groupTypeface,
                    layout.FontSize);
                DrawCellText(
                    context,
                    LanguageResources.ValueControlColumnHeader,
                    valueX + 8.0,
                    y,
                    valueWidth - 16.0,
                    ColumnHeaderHeight,
                    palette.Title,
                    groupTypeface,
                    layout.FontSize,
                    TextAlignment.Right);

                y += ColumnHeaderHeight;
            }

            if (rows.Count == 0)
            {
                DrawCellText(
                    context,
                    LanguageResources.NoHardwareItemsAvailable,
                    x + 8.0,
                    y,
                    contentWidth - 16.0,
                    layout.RowHeight,
                    palette.MutedText,
                    normalTypeface,
                    layout.FontSize);

                return;
            }

            // Draw each row in this band with its indentation, details and value.
            for (int index = firstRow; index < firstRow + bandRowCount; index++)
            {
                var    row     = rows[index];
                var    node    = row.Node;
                bool   isGroup = node.Children.Count > 0;
                IBrush rowBackground;

                if (isGroup)
                {
                    rowBackground = palette.GroupBackground;
                }
                else if (index % 2 == 0)
                {
                    rowBackground = palette.RowBackground;
                }
                else
                {
                    rowBackground = palette.AlternateRowBackground;
                }

                context.DrawRectangle(rowBackground, null, new Rect(x, y, contentWidth, layout.RowHeight));

                context.DrawRectangle(
                    palette.Border,
                    null,
                    new Rect(x, y + layout.RowHeight - 1.0, contentWidth, 1.0));

                var indent = Math.Min(row.Depth * 16.0, sensorWidth * 0.45);
                var name   = isGroup ? "- " + node.Name : node.Name;

                DrawCellText(
                    context,
                    name,
                    x + 8.0 + indent,
                    y,
                    sensorWidth - 16.0 - indent,
                    layout.RowHeight,
                    isGroup ? palette.Title : palette.Text,
                    isGroup ? groupTypeface : normalTypeface,
                    layout.FontSize);

                DrawCellText(
                    context,
                    node.Detail,
                    detailX + 8.0,
                    y,
                    detailWidth - 16.0,
                    layout.RowHeight,
                    palette.MutedText,
                    normalTypeface,
                    layout.FontSize);

                DrawCellText(
                    context,
                    node.ValueText,
                    valueX + 8.0,
                    y,
                    valueWidth - 16.0,
                    layout.RowHeight,
                    palette.Text,
                    valueTypeface,
                    layout.FontSize,
                    TextAlignment.Right);

                y += layout.RowHeight;
            }
        }

        /// <summary>
        /// Collects the selected hardware rows in tree order.
        /// </summary>
        /// <param name="hardware">The roots of the hardware tree.</param>
        /// <param name="options">The screenshot options that select SMBIOS rows.</param>
        /// <returns>The rows with their tree depths.</returns>
        private static List<SensorScreenshotRow> FlattenRows(
            IReadOnlyList<HardwareTreeNodeViewModel> hardware,
            SensorScreenshotRenderOptions options)
        {
            var rows = new List<SensorScreenshotRow>();

            AddRows(hardware, 0, rows, options);

            return rows;
        }

        /// <summary>
        /// Applies the screenshot width, font size and font family defaults.
        /// </summary>
        /// <param name="options">The requested width, font and display options.</param>
        /// <returns>The options with width and font size within their supported ranges.</returns>
        private static SensorScreenshotRenderOptions NormalizeOptions(SensorScreenshotRenderOptions options)
        {
            var width = options.Width;

            if (width <= 0)
            {
                width = DefaultWidth;
            }

            width = Math.Clamp(width, MinimumWidth, MaximumWidth);

            var fontSize = options.FontSize;

            if (double.IsNaN(fontSize) || double.IsInfinity(fontSize) || fontSize <= 0.0)
            {
                fontSize = DefaultFontSize;
            }

            return new SensorScreenshotRenderOptions(
                width,
                Math.Max(MinimumFontSize, fontSize),
                string.IsNullOrWhiteSpace(options.FontFamily)
                    ? "Inter"
                    : options.FontFamily,
                options.IsDarkTheme,
                options.IncludeSMBIOS,
                options.Categories);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Represents sensor screenshot layout data.
        /// </summary>
        private readonly struct SensorScreenshotLayout
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="SensorScreenshotLayout"/> class.
            /// </summary>
            /// <param name="width">The width used by the operation.</param>
            /// <param name="height">The height used by the operation.</param>
            /// <param name="rowHeight">The row height used by the operation.</param>
            /// <param name="fontSize">The font size used by the operation.</param>
            public SensorScreenshotLayout(int width, int height, double rowHeight, double fontSize)
            {
                Width     = width;
                Height    = height;
                RowHeight = rowHeight;
                FontSize  = fontSize;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the width.
            /// </summary>
            public int Width { get; }

            /// <summary>
            /// Gets the height.
            /// </summary>
            public int Height { get; }

            /// <summary>
            /// Gets the row height.
            /// </summary>
            public double RowHeight { get; }

            /// <summary>
            /// Gets the font size.
            /// </summary>
            public double FontSize { get; }

            #endregion
        }

        /// <summary>
        /// Provides the sensor screenshot palette implementation used by the hardware monitoring system.
        /// </summary>
        private sealed class SensorScreenshotPalette
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="SensorScreenshotPalette"/> class.
            /// </summary>
            /// <param name="background">The background used by the operation.</param>
            /// <param name="headerBackground">The header background used by the operation.</param>
            /// <param name="rowBackground">The row background used by the operation.</param>
            /// <param name="alternateRowBackground">The alternate row background used by the operation.</param>
            /// <param name="groupBackground">The group background used by the operation.</param>
            /// <param name="border">The border used by the operation.</param>
            /// <param name="title">The title used by the operation.</param>
            /// <param name="text">The text used by the operation.</param>
            /// <param name="mutedText">The muted text used by the operation.</param>
            private SensorScreenshotPalette(
                IBrush background,
                IBrush headerBackground,
                IBrush rowBackground,
                IBrush alternateRowBackground,
                IBrush groupBackground,
                IBrush border,
                IBrush title,
                IBrush text,
                IBrush mutedText)
            {
                Background             = background;
                HeaderBackground       = headerBackground;
                RowBackground          = rowBackground;
                AlternateRowBackground = alternateRowBackground;
                GroupBackground        = groupBackground;
                Border                 = border;
                Title                  = title;
                Text                   = text;
                MutedText              = mutedText;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the alternate row background.
            /// </summary>
            public IBrush AlternateRowBackground { get; }

            /// <summary>
            /// Gets the background.
            /// </summary>
            public IBrush Background { get; }

            /// <summary>
            /// Gets the border.
            /// </summary>
            public IBrush Border { get; }

            /// <summary>
            /// Gets the group background.
            /// </summary>
            public IBrush GroupBackground { get; }

            /// <summary>
            /// Gets the header background.
            /// </summary>
            public IBrush HeaderBackground { get; }

            /// <summary>
            /// Gets the muted text.
            /// </summary>
            public IBrush MutedText { get; }

            /// <summary>
            /// Gets the row background.
            /// </summary>
            public IBrush RowBackground { get; }

            /// <summary>
            /// Gets the text.
            /// </summary>
            public IBrush Text { get; }

            /// <summary>
            /// Gets the title.
            /// </summary>
            public IBrush Title { get; }

            #endregion

            #region Public

            /// <summary>
            /// Processes create for the sensor screenshot palette component.
            /// </summary>
            /// <param name="isDarkTheme">The is dark theme used by the operation.</param>
            /// <returns>The value produced by create.</returns>
            public static SensorScreenshotPalette Create(bool isDarkTheme)
            {
                if (isDarkTheme)
                {
                    return new SensorScreenshotPalette(
                        CreateBrush(26, 26, 26),
                        CreateBrush(38, 38, 38),
                        CreateBrush(26, 26, 26),
                        CreateBrush(31, 31, 31),
                        CreateBrush(36, 36, 36),
                        CreateBrush(67, 67, 67),
                        CreateBrush(245, 245, 245),
                        CreateBrush(235, 235, 235),
                        CreateBrush(176, 176, 176));
                }

                return new SensorScreenshotPalette(
                    CreateBrush(250, 250, 250),
                    CreateBrush(238, 238, 238),
                    CreateBrush(250, 250, 250),
                    CreateBrush(245, 245, 245),
                    CreateBrush(232, 236, 242),
                    CreateBrush(211, 211, 211),
                    CreateBrush(24, 24, 24),
                    CreateBrush(32, 32, 32),
                    CreateBrush(96, 96, 96));
            }

            #endregion
        }

        /// <summary>
        /// Represents sensor screenshot row data.
        /// </summary>
        private readonly struct SensorScreenshotRow
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="SensorScreenshotRow"/> class.
            /// </summary>
            /// <param name="node">The node used by the operation.</param>
            /// <param name="depth">The depth used by the operation.</param>
            public SensorScreenshotRow(HardwareTreeNodeViewModel node, int depth)
            {
                Node  = node;
                Depth = depth;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the depth.
            /// </summary>
            public int Depth { get; }

            /// <summary>
            /// Gets the node.
            /// </summary>
            public HardwareTreeNodeViewModel Node { get; }

            #endregion
        }

        #endregion
    }
}
