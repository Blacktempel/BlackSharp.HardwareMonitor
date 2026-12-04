// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Describes the UI-independent data required to render a sensor screenshot.
    /// </summary>
    public sealed class SensorScreenshotExportRequest
    {
        #region Constructor

        /// <summary>
        /// Initializes a new sensor screenshot export request.
        /// </summary>
        /// <param name="reportKind">The requested report detail level.</param>
        /// <param name="hardware">A snapshot of the hardware tree to render.</param>
        /// <param name="fontSize">The preferred screenshot font size.</param>
        /// <param name="fontFamily">The preferred screenshot font family.</param>
        /// <param name="isDarkTheme">Whether a dark screenshot palette should be preferred.</param>
        public SensorScreenshotExportRequest(
            HardwareMonitorReportKind reportKind,
            IReadOnlyList<HardwareTreeNodeViewModel> hardware,
            double fontSize,
            string fontFamily,
            bool isDarkTheme)
        {
            ReportKind  = reportKind;
            Hardware    = hardware ?? throw new ArgumentNullException(nameof(hardware));
            FontSize    = fontSize;
            FontFamily  = fontFamily ?? string.Empty;
            IsDarkTheme = isDarkTheme;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the preferred screenshot font family.
        /// </summary>
        public string FontFamily { get; }

        /// <summary>
        /// Gets the preferred screenshot font size.
        /// </summary>
        public double FontSize { get; }

        /// <summary>
        /// Gets a snapshot of the hardware tree to render.
        /// </summary>
        public IReadOnlyList<HardwareTreeNodeViewModel> Hardware { get; }

        /// <summary>
        /// Gets whether a dark screenshot palette should be preferred.
        /// </summary>
        public bool IsDarkTheme { get; }

        /// <summary>
        /// Gets the requested report detail level.
        /// </summary>
        public HardwareMonitorReportKind ReportKind { get; }

        #endregion
    }
}
