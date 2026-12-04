// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitor.Updater.ViewModels;
using BlackSharp.UI.Avalonia.Global;

namespace BlackSharp.HardwareMonitor.Updater
{
    /// <summary>
    /// Provides the program implementation used by the hardware monitoring system.
    /// </summary>
    internal static class Program
    {
        #region Public

        /// <summary>
        /// Runs the updater with the desktop lifetime or unattended command mode.
        /// </summary>
        /// <param name="args">The updater command-line arguments.</param>
        /// <returns>The exit code of the selected update mode.</returns>
        [STAThread]
        public static int Main(string[] args)
        {
            args ??= Array.Empty<string>();

            var arguments = UpdaterArgumentParser.Parse(args);

            Culture.SetCurrent(arguments.Language);

            if (arguments.SkipUserOptOut)
            {
                return new UpdaterWindowViewModel(arguments, new UpdaterProcessManager()).StartAsync().GetAwaiter().GetResult() ?? 0;
            }

            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        /// <summary>
        /// Builds avalonia app.
        /// </summary>
        /// <returns>The constructed avalonia app value.</returns>
        public static AppBuilder BuildAvaloniaApp()
        {
            return AvaloniaApplicationBuilder.Create<App>();
        }

        #endregion
    }
}
