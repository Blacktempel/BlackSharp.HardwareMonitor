// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Input;

namespace BlackSharp.HardwareMonitor.UI
{
    /// <summary>
    /// Provides the global implementation used by the hardware monitoring system.
    /// </summary>
    public static class Global
    {
        #region Properties

        /// <summary>
        /// Gets or sets the font manager.
        /// </summary>
        public static IHardwareMonitorFontService FontManager { get; set; }

        /// <summary>
        /// Gets the shared client keyboard shortcuts.
        /// </summary>
        public static ClientHotKeys HotKeys { get; } = new();

        #endregion
    }
}
