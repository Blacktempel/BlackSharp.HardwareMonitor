// SPDX-License-Identifier: MPL-2.0

using Avalonia;

namespace BlackSharp.HardwareMonitor
{
    /// <summary>
    /// Provides the program implementation used by the hardware monitoring system.
    /// </summary>
    internal static class Program
    {
        #region Public

        /// <summary>
        /// Processes main for the program component.
        /// </summary>
        /// <param name="args">The args used by the operation.</param>
        [STAThread]
        public static void Main(string[] args)
        {
            UI.Client.Start(args);
        }

        /// <summary>
        /// Builds avalonia app.
        /// </summary>
        /// <returns>The constructed avalonia app value.</returns>
        public static AppBuilder BuildAvaloniaApp()
        {
            return UI.Client.BuildAvaloniaApp();
        }

        #endregion
    }
}
