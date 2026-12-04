// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for hardware monitor font service operations.
    /// </summary>
    public interface IHardwareMonitorFontService
    {
        #region Properties

        /// <summary>
        /// Gets or sets the global font family.
        /// </summary>
        string GlobalFontFamily { get; set; }

        /// <summary>
        /// Gets or sets the global font size.
        /// </summary>
        double GlobalFontSize { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Retrieves system font families.
        /// </summary>
        /// <returns>The requested system font families entries.</returns>
        IReadOnlyList<string> GetSystemFontFamilies();

        #endregion
    }
}
