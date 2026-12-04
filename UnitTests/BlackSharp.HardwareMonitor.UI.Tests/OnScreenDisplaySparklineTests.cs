// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.HardwareMonitoring.Client.History;
using SkiaSharp;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the graph that appears beside a sensor on the on-screen display.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class OnScreenDisplaySparklineTests
    {
        #region Public

        /// <summary>
        /// Checks that the sparkline scales to visible readings, leaving a gap for a missing value.
        /// A shorter range hides the older segments.
        /// </summary>
        [TestMethod]
        public async Task SparklineDrawsTheVisibleSegmentsWithoutBridgingMissingReadings()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var now  = DateTime.UtcNow;
                var size = new PixelSize(240, 80);
                var tile = new OnScreenDisplaySparkline
                {
                    HistoryDuration = TimeSpan.FromHours(10),
                    Stroke          = null,
                    Samples         =
                    [
                        new(now.AddHours(-12),          1000),
                        new(now.AddHours( -9),            10),
                        new(now.AddHours( -8),            30),
                        new(now.AddHours( -6),    double.NaN),
                        new(now.AddHours( -4),            25),
                        new(now.AddHours( -2),            15),
                    ],
                };

                var layout = new Size(size.Width, size.Height);
                tile.Measure(layout);
                tile.Arrange(new Rect(layout));

                // Act
                using var graph = Render(tile, size);

                tile.HistoryDuration = TimeSpan.FromHours(3);
                using var trimmed = Render(tile, size);

                tile.Samples =
                [
                    new(now.AddHours(-2), double.PositiveInfinity),
                    new(now.AddHours(-1), double.NaN),
                ];
                using var unavailable = Render(tile, size);

                // Assert
                Assert.IsTrue(ContainsStroke(graph, new SKRectI(28, 28, 43, 52)));
                Assert.IsTrue(ContainsStroke(graph, new SKRectI(155, 28, 181, 52)));
                Assert.IsFalse(ContainsStroke(graph, new SKRectI( 0,  0,  20, size.Height)));
                Assert.IsFalse(ContainsStroke(graph, new SKRectI(65,  0, 132, size.Height)));
                Assert.IsFalse(ContainsStroke(trimmed    , new SKRectI(0, 0, size.Width, size.Height)));
                Assert.IsFalse(ContainsStroke(unavailable, new SKRectI(0, 0, size.Width, size.Height)));
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Renders the chart to a transparent offscreen bitmap.
        /// </summary>
        /// <param name="chart">The arranged graph.</param>
        /// <param name="size">The offscreen surface size in pixels.</param>
        /// <returns>The rendered pixels.</returns>
        private static SKBitmap Render(OnScreenDisplaySparkline chart, PixelSize size)
        {
            using var bitmap = new RenderTargetBitmap(size);

            using (var drawing = bitmap.CreateDrawingContext())
            {
                chart.Render(drawing);
            }

            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            stream.Position = 0;

            return SKBitmap.Decode(stream);
        }

        /// <summary>
        /// Detects the visible blue stroke in a region of the rendered chart.
        /// </summary>
        /// <param name="bitmap">The chart image.</param>
        /// <param name="region">The image area to inspect.</param>
        /// <returns>Whether the chart paints the default stroke in this area.</returns>
        private static bool ContainsStroke(SKBitmap bitmap, SKRectI region)
        {
            // Inspect each pixel in the selected rows of the chart.
            for (var y = region.Top; y < region.Bottom; ++y)
            {
                // Inspect only the columns within the selected horizontal span.
                for (var x = region.Left; x < region.Right; ++x)
                {
                    var pixel = bitmap.GetPixel(x, y);

                    if (pixel.Alpha > 40 && pixel.Blue > pixel.Red + 20)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        #endregion
    }
}
