// SPDX-License-Identifier: MPL-2.0

using Avalonia.Media;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Identifies a plotted history series by name and line color.
    /// </summary>
    /// <param name="DisplayName">The series name.</param>
    /// <param name="ColorText">The hexadecimal line color.</param>
    internal sealed record SensorHistoryLegendEntry(string DisplayName, string ColorText)
    {
        #region Properties

        /// <summary>
        /// Gets the brush used for the series color swatch.
        /// </summary>
        public IBrush Swatch => Brush.Parse(ColorText);

        #endregion
    }
}
