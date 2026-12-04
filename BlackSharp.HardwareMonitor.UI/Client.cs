// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.UI.Avalonia.Global;

namespace BlackSharp.HardwareMonitor.UI
{
    /// <summary>
    /// Provides the client implementation used by the hardware monitoring system.
    /// </summary>
    public static class Client
    {
        #region Fields

        /// <summary>
        /// Defines the name of the tray log file in the current user's log directory.
        /// </summary>
        internal const string TrayLogFileName = "tray.log";

        /// <summary>
        /// Stores the startup options published to the Avalonia application.
        /// </summary>
        private static readonly HardwareMonitorClientStartup s_startup = new();

        #endregion

        #region Properties

        /// <summary>
        /// Gets the launch options prepared before Avalonia creates the application instance.
        /// </summary>
        internal static HardwareMonitorLaunchOptions LaunchOptions => s_startup.LaunchOptions;

        /// <summary>
        /// Gets the service location when the separate tray executable owns this application instance.
        /// </summary>
        internal static HardwareMonitorTrayLaunchOptions TrayLaunchOptions => s_startup.TrayLaunchOptions;

        /// <summary>
        /// Gets the error from a full-reset attempt made before Avalonia started.
        /// </summary>
        internal static string FullResetError => s_startup.FullResetError;

        #endregion

        #region Public

        /// <summary>
        /// Starts the desktop hardware monitor.
        /// </summary>
        /// <param name="args">The application command-line arguments.</param>
        public static void Start(string[] args)
        {
            if (!s_startup.TryStartApplication(args))
            {
                Environment.ExitCode = 1;
            }
        }

        /// <summary>
        /// Starts the standalone service tray companion in the current desktop session.
        /// </summary>
        /// <param name="args">The non-secret service location arguments.</param>
        public static void StartTray(string[] args)
        {
            if (!s_startup.TryStartTray(args))
            {
                Environment.ExitCode = 1;
            }
        }

        /// <summary>
        /// Configures the Avalonia application.
        /// </summary>
        /// <returns>The desktop application's builder.</returns>
        public static AppBuilder BuildAvaloniaApp()
        {
            return AvaloniaApplicationBuilder.Create<App>();
        }

        #endregion
    }
}
