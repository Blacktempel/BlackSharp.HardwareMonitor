// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Supplies unknown PCI SMBus identities and minimal system context for a user notification.
    /// </summary>
    public sealed class UnknownSMBusCandidatesEventArgs : EventArgs
    {
        #region Constructor

        /// <summary>
        /// Initializes the notification data.
        /// </summary>
        /// <param name="candidates">The unverified PCI SMBus functions.</param>
        /// <param name="cpuModel">The CPU model reported by the remote service.</param>
        /// <param name="operatingSystem">The remote operating system description.</param>
        /// <param name="driverAssemblyVersion">The BlackSharp.Driver assembly version reported by the remote service.</param>
        /// <param name="driverHash">The driver hash reported by the remote service.</param>
        public UnknownSMBusCandidatesEventArgs(
            IReadOnlyList<SMBusCandidateModel> candidates,
            string cpuModel,
            string operatingSystem,
            string driverAssemblyVersion,
            string driverHash)
        {
            Candidates            = candidates ?? Array.Empty<SMBusCandidateModel>();
            CPUModel              = cpuModel ?? string.Empty;
            OperatingSystem       = operatingSystem ?? string.Empty;
            DriverAssemblyVersion = driverAssemblyVersion ?? string.Empty;
            DriverHash            = driverHash ?? string.Empty;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the unverified PCI SMBus functions.
        /// </summary>
        public IReadOnlyList<SMBusCandidateModel> Candidates { get; }

        /// <summary>
        /// Gets the remote CPU model.
        /// </summary>
        public string CPUModel { get; }

        /// <summary>
        /// Gets the remote operating system description.
        /// </summary>
        public string OperatingSystem { get; }

        /// <summary>
        /// Gets the BlackSharp.Driver assembly version reported by the remote service.
        /// </summary>
        public string DriverAssemblyVersion { get; }

        /// <summary>
        /// Gets the driver hash reported by the remote service.
        /// </summary>
        public string DriverHash { get; }

        #endregion
    }
}
