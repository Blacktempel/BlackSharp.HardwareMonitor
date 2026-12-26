// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Represents sensor screenshot render data.
    /// </summary>
    internal readonly struct SensorScreenshotRenderOptions
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="SensorScreenshotRenderOptions"/> class.
        /// </summary>
        /// <param name="width">The width used by the operation.</param>
        /// <param name="fontSize">The font size used by the operation.</param>
        /// <param name="fontFamily">The font family used by the operation.</param>
        /// <param name="isDarkTheme">The is dark theme used by the operation.</param>
        /// <param name="includeSMBIOS">The include SMBIOS used by the operation.</param>
        /// <param name="categories">The selected categories. Null includes all hardware.</param>
        public SensorScreenshotRenderOptions(
            int width,
            double fontSize,
            string fontFamily,
            bool isDarkTheme,
            bool includeSMBIOS = true,
            HardwareKind[] categories = null)
        {
            Width         = width;
            FontSize      = fontSize;
            FontFamily    = fontFamily ?? string.Empty;
            IsDarkTheme   = isDarkTheme;
            IncludeSMBIOS = includeSMBIOS;
            Categories    = categories;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the width.
        /// </summary>
        public int Width { get; }

        /// <summary>
        /// Gets the font size.
        /// </summary>
        public double FontSize { get; }

        /// <summary>
        /// Gets the font family.
        /// </summary>
        public string FontFamily { get; }

        /// <summary>
        /// Gets a value indicating whether the dark theme condition is present.
        /// </summary>
        public bool IsDarkTheme { get; }

        /// <summary>
        /// Gets the include SMBIOS.
        /// </summary>
        public bool IncludeSMBIOS { get; }

        /// <summary>
        /// Gets the selected hardware categories.
        /// </summary>
        public HardwareKind[] Categories { get; }

        #endregion
    }
}
