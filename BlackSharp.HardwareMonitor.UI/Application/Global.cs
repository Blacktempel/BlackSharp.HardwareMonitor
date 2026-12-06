// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Input;

namespace BlackSharp.HardwareMonitor.UI
{
    /// <summary>
    /// Provides the global implementation used by the hardware monitoring system.
    /// </summary>
    public static class Global
    {
        #region Fields

        /// <summary>
        /// Stores the default keyboard shortcuts for standalone views.
        /// </summary>
        private static readonly ClientHotKeys s_defaultHotKeys = new();

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the font manager.
        /// </summary>
        public static IHardwareMonitorFontService FontManager { get; set; }

        /// <summary>
        /// Gets the keyboard shortcuts for the current application.
        /// </summary>
        public static ClientHotKeys HotKeys => Application.Current is App app ? app.HotKeys : s_defaultHotKeys;

        #endregion
    }
}
