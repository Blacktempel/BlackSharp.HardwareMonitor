// SPDX-License-Identifier: MPL-2.0

using BlackSharp.UI.Avalonia.Controls;

namespace BlackSharp.HardwareMonitor.UI.Controls
{
    /// <summary>
    /// Applies the application-specific window theme to a decorated window.
    /// </summary>
    public class HardwareMonitorWindow : DecoratedWindow
    {
        #region Properties

        /// <inheritdoc/>
        protected override Type StyleKeyOverride => typeof(HardwareMonitorWindow);

        #endregion
    }
}
