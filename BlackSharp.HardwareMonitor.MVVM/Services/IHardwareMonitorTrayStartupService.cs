// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Manages the current user's tray login registration and launch preference.
    /// </summary>
    public interface IHardwareMonitorTrayStartupService
    {
        /// <summary>
        /// Registers or removes the current user's login launch and starts an enabled tray now.
        /// </summary>
        /// <param name="enabled">Whether the tray is enabled for this user.</param>
        /// <param name="startAtLogin">Whether to launch it at this user's next sign-in.</param>
        void Apply(bool enabled, bool startAtLogin);
    }
}
