// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Presents a provider's latest detection result in the connection status list.
    /// </summary>
    public sealed class ProviderDetectionStatusViewModel
    {
        #region Constructor

        /// <summary>
        /// Initializes a display row from a service provider result.
        /// </summary>
        /// <param name="diagnostic">The latest service result for the provider.</param>
        public ProviderDetectionStatusViewModel(ProviderDiscoveryStatusModel diagnostic)
        {
            ArgumentNullException.ThrowIfNull(diagnostic);

            Name      = GetDisplayName(diagnostic.Name);
            IsWarning = !diagnostic.IsDisabled && (diagnostic.WasSkipped
                || diagnostic.InitializationSucceeded == false
                || diagnostic.DiscoverySucceeded      == false);

            IsDetected = !IsWarning && diagnostic.DiscoverySucceeded == true && diagnostic.HardwareCount > 0;
            IsNeutral  = !IsWarning && !IsDetected;

            Status = GetStatus(diagnostic);

            Detail = !string.IsNullOrWhiteSpace(diagnostic.Error)
                ? diagnostic.Error
                : diagnostic.LastAttemptUtc?.ToLocalTime().ToString("g", Culture.GetCurrent()) ?? string.Empty;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the localized provider name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the localized result text.
        /// </summary>
        public string Status { get; }

        /// <summary>
        /// Gets the latest error or the time of the last attempt.
        /// </summary>
        public string Detail { get; }

        /// <summary>
        /// Gets whether the provider reported an initialization or discovery problem.
        /// </summary>
        public bool IsWarning { get; }

        /// <summary>
        /// Gets whether discovery found at least one hardware entry.
        /// </summary>
        public bool IsDetected { get; }

        /// <summary>
        /// Gets whether the provider has no warning and no detected hardware entry.
        /// </summary>
        public bool IsNeutral { get; }

        #endregion

        #region Private

        /// <summary>
        /// Resolves known provider identifiers to localized hardware names.
        /// </summary>
        /// <param name="name">The registered provider name.</param>
        /// <returns>The name shown in the status list.</returns>
        private static string GetDisplayName(string name)
        {
            return name switch
            {
                "AuxiliaryControllers" => LanguageResources.HardwareSelectionAuxiliaryControllersHeader,
                "Battery"              => LanguageResources.HardwareSelectionBatteryHeader,
                "Chipset"              => LanguageResources.HardwareSelectionChipsetHeader,
                "Cooler"               => LanguageResources.HardwareSelectionCoolerHeader,
                "CPU"                  => LanguageResources.HardwareSelectionCPUHeader,
                "Display"              => LanguageResources.HardwareSelectionDisplayHeader,
                "EmbeddedController"   => LanguageResources.HardwareSelectionEmbeddedControllerHeader,
                "GPU"                  => LanguageResources.HardwareSelectionGPUHeader,
                "Mainboard"            => LanguageResources.DetectionMainboardHeader,
                "Memory"               => LanguageResources.HardwareSelectionMemoryHeader,
                "MemoryController"     => LanguageResources.DetectionMemoryControllerHeader,
                "Network"              => LanguageResources.HardwareSelectionNetworkHeader,
                "NetworkThermal"       => LanguageResources.DetectionNetworkThermalHeader,
                "Other"                => LanguageResources.HardwareSelectionOtherHeader,
                "PowerMonitor"         => LanguageResources.HardwareSelectionPowerMonitorHeader,
                "PSU"                  => LanguageResources.HardwareSelectionPSUHeader,
                "SMBIOS"               => LanguageResources.HardwareSelectionSMBIOSHeader,
                "Storage"              => LanguageResources.HardwareSelectionStorageHeader,
                "SuperIO"              => LanguageResources.HardwareSelectionSuperIOHeader,
                "SystemMemory"         => LanguageResources.DetectionSystemMemoryHeader,
                "UPS"                  => LanguageResources.HardwareSelectionUPSHeader,
                _                      => name ?? string.Empty,
            };
        }

        /// <summary>
        /// Returns the localized status for a provider detection result.
        /// </summary>
        /// <param name="diagnostic">The provider detection result.</param>
        /// <returns>The localized status text.</returns>
        private static string GetStatus(ProviderDiscoveryStatusModel diagnostic)
        {
            if (diagnostic.IsDisabled)
            {
                return LanguageResources.LogLevelDisabled;
            }
            else if (diagnostic.WasSkipped)
            {
                return LanguageResources.DetectionSkipped;
            }
            else if (diagnostic.InitializationSucceeded == false || diagnostic.DiscoverySucceeded == false)
            {
                return LanguageResources.DetectionFailed;
            }
            else if (diagnostic.DiscoverySucceeded == true && diagnostic.HardwareCount > 0)
            {
                return string.Format(Culture.GetCurrent(), LanguageResources.DetectionFoundCount, diagnostic.HardwareCount);
            }
            else if (diagnostic.DiscoverySucceeded == true)
            {
                return LanguageResources.DetectionNoDevices;
            }
            else
            {
                return LanguageResources.DetectionPending;
            }
        }

        #endregion
    }
}
