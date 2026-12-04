// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI;

namespace BlackSharp.HardwareMonitor.Tray
{
    /// <summary>
    /// Starts the unprivileged desktop companion for a running monitoring service.
    /// </summary>
    internal static class Program
    {
        #region Public

        /// <summary>
        /// Starts the standalone tray companion.
        /// </summary>
        /// <param name="args">The service endpoint and configuration path.</param>
        [STAThread]
        public static void Main(string[] args)
        {
            Client.StartTray(args);
        }

        #endregion
    }
}
