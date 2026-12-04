// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Hosting;

namespace BlackSharp.HardwareMonitor.Service.Hosting
{
    /// <summary>
    /// Provides startup registrations and server sessions for a service host.
    /// </summary>
    internal interface IHardwareMonitorServiceRuntime
    {
        #region Properties

        /// <summary>
        /// Gets the operating-system startup registration.
        /// </summary>
        IHardwareMonitorServiceStartupPriorityRegistration StartupRegistration { get; }

        #endregion

        #region Public

        /// <summary>
        /// Registers the tray companion for the configured endpoint.
        /// </summary>
        /// <param name="options">The current service options.</param>
        void StartTray(HardwareMonitorServiceOptions options);

        /// <summary>
        /// Removes the tray launch registration.
        /// </summary>
        void StopTray();

        /// <summary>
        /// Runs a server session with the supplied configuration.
        /// </summary>
        /// <param name="options">The configuration applied to this session.</param>
        /// <param name="cancellationToken">Cancels the server session.</param>
        /// <returns>Whether the server requested a restart.</returns>
        Task<bool> RunServerAsync(HardwareMonitorServiceOptions options, CancellationToken cancellationToken);

        #endregion
    }
}
