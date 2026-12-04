// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.Localization
{
    /// <summary>
    /// Provides the hardware monitor translation implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorTranslation
    {
        #region Public

        /// <summary>
        /// Processes automatic control failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by automatic control failed.</returns>
        public static string AutomaticControlFailed(string message)
        {
            return Format(LanguageResources.AutomaticControlFailedFormat, message);
        }

        /// <summary>
        /// Closes connection confirmation.
        /// </summary>
        /// <param name="connectionName">The connection name used by the operation.</param>
        /// <returns>The value produced by close connection confirmation.</returns>
        public static string CloseConnectionConfirmation(string connectionName)
        {
            return Format(LanguageResources.CloseConnectionConfirmationFormat, connectionName);
        }

        /// <summary>
        /// Processes connection attempt failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="attempt">The attempt used by the operation.</param>
        /// <param name="maximumAttempts">The maximum attempts used by the operation.</param>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by connection attempt failed.</returns>
        public static string ConnectionAttemptFailed(int attempt, int maximumAttempts, string message)
        {
            return Format(LanguageResources.ConnectionAttemptFailedFormat, attempt, maximumAttempts, message);
        }

        /// <summary>
        /// Processes connection attempts exhausted for the hardware monitor translation component.
        /// </summary>
        /// <param name="maximumAttempts">The maximum attempts used by the operation.</param>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by connection attempts exhausted.</returns>
        public static string ConnectionAttemptsExhausted(int maximumAttempts, string message)
        {
            return Format(LanguageResources.ConnectionAttemptsExhaustedFormat, maximumAttempts, message);
        }

        /// <summary>
        /// Processes connection attempt status for the hardware monitor translation component.
        /// </summary>
        /// <param name="attempt">The attempt used by the operation.</param>
        /// <param name="maximumAttempts">The maximum attempts used by the operation.</param>
        /// <returns>The value produced by connection attempt status.</returns>
        public static string ConnectionAttemptStatus(int attempt, int maximumAttempts)
        {
            return Format(LanguageResources.ConnectionAttemptStatusFormat, attempt, maximumAttempts);
        }

        /// <summary>
        /// Processes connection test failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by connection test failed.</returns>
        public static string ConnectionTestFailed(string message)
        {
            return Format(LanguageResources.ConnectionTestFailedFormat, message);
        }

        /// <summary>
        /// Processes current duty for the hardware monitor translation component.
        /// </summary>
        /// <param name="dutyPercent">The duty percent used by the operation.</param>
        /// <returns>The value produced by current duty.</returns>
        public static string CurrentDuty(double dutyPercent)
        {
            return Format(LanguageResources.CurrentDutyFormat, dutyPercent);
        }

        /// <summary>
        /// Processes driver status for the hardware monitor translation component.
        /// </summary>
        /// <param name="driverError">The driver error used by the operation.</param>
        /// <returns>The value produced by driver status.</returns>
        public static string DriverStatus(string driverError)
        {
            return Format(LanguageResources.DriverStatusFormat, driverError);
        }

        /// <summary>
        /// Formats the service restart confirmation for a connection.
        /// </summary>
        public static string RestartServiceConfirmation(string connectionName)
        {
            return Format(LanguageResources.RestartServiceConfirmationFormat, connectionName);
        }

        /// <summary>
        /// Describes the last valid reading and the refresh threshold for stale sensor values.
        /// </summary>
        /// <param name="missingRefreshes">The number of missed refreshes that triggers stale marking.</param>
        /// <returns>A localized explanation of the stale indicator.</returns>
        public static string StaleSensorToolTip(int missingRefreshes)
        {
            return Format(LanguageResources.StaleSensorToolTipFormat, missingRefreshes);
        }

        /// <summary>
        /// Formats the service shutdown confirmation for a connection.
        /// </summary>
        public static string ShutdownServiceConfirmation(string connectionName)
        {
            return Format(LanguageResources.ShutdownServiceConfirmationFormat, connectionName);
        }

        /// <summary>
        /// Formats a service-control failure.
        /// </summary>
        public static string ServiceControlFailed(string message)
        {
            return Format(LanguageResources.ServiceControlFailedFormat, message);
        }

        /// <summary>
        /// Formats fan control mode.
        /// </summary>
        /// <param name="mode">The mode used by the operation.</param>
        /// <returns>The formatted fan control mode text.</returns>
        public static string FormatFanControlMode(FanControlMode mode)
        {
            switch (mode)
            {
                case FanControlMode.Automatic:
                    return LanguageResources.FanControlModeAutomatic;
                case FanControlMode.Curve:
                    return LanguageResources.FanControlModeCurve;
                case FanControlMode.ManualDuty:
                    return LanguageResources.FanControlModeManual;
                case FanControlMode.Off:
                    return LanguageResources.FanControlModeOff;
                default:
                    return LanguageResources.FanControlModeUnknown;
            }
        }

        /// <summary>
        /// Retrieves sensor group name.
        /// </summary>
        /// <param name="sensorKind">The sensor kind used by the operation.</param>
        /// <returns>The requested sensor group name.</returns>
        public static string GetSensorGroupName(SensorKind sensorKind)
        {
            // Keep protocol sensor kinds mapped centrally so tree grouping and exported screenshots use identical labels.
            switch (sensorKind)
            {
                case SensorKind.Capacity:
                    return LanguageResources.SensorGroupCapacity;
                case SensorKind.Clock:
                    return LanguageResources.SensorGroupClocks;
                case SensorKind.Current:
                    return LanguageResources.SensorGroupCurrents;
                case SensorKind.Data:
                    return LanguageResources.SensorGroupData;
                case SensorKind.Energy:
                    return LanguageResources.SensorGroupEnergy;
                case SensorKind.Fan:
                    return LanguageResources.SensorGroupFans;
                case SensorKind.Flow:
                    return LanguageResources.SensorGroupFlow;
                case SensorKind.Humidity:
                    return LanguageResources.SensorGroupHumidity;
                case SensorKind.Level:
                    return LanguageResources.SensorGroupLevels;
                case SensorKind.Load:
                    return LanguageResources.SensorGroupLoad;
                case SensorKind.Noise:
                    return LanguageResources.SensorGroupNoise;
                case SensorKind.Power:
                    return LanguageResources.SensorGroupPower;
                case SensorKind.Pressure:
                    return LanguageResources.SensorGroupPressure;
                case SensorKind.Temperature:
                    return LanguageResources.SensorGroupTemperatures;
                case SensorKind.Throughput:
                    return LanguageResources.SensorGroupThroughput;
                case SensorKind.Time:
                    return LanguageResources.SensorGroupTime;
                case SensorKind.Voltage:
                    return LanguageResources.SensorGroupVoltages;
                default:
                    return LanguageResources.SensorGroupOther;
            }
        }

        /// <summary>
        /// Retrieves information group name.
        /// </summary>
        /// <param name="category">The category used by the operation.</param>
        /// <returns>The requested information group name.</returns>
        public static string GetInformationGroupName(string category)
        {
            return string.IsNullOrWhiteSpace(category)
                 ? LanguageResources.InformationGroupName
                 : category;
        }

        /// <summary>
        /// Retrieves the localized display name for a hardware kind.
        /// </summary>
        /// <param name="hardwareKind">The hardware kind to describe.</param>
        /// <returns>The localized hardware kind name.</returns>
        public static string GetHardwareKindName(HardwareKind hardwareKind)
        {
            return hardwareKind switch
            {
                HardwareKind.ACPI                => "ACPI",
                HardwareKind.AuxiliaryController => LanguageResources.HardwareSelectionAuxiliaryControllersHeader,
                HardwareKind.Battery             => LanguageResources.HardwareSelectionBatteryHeader,
                HardwareKind.Chipset             => LanguageResources.HardwareSelectionChipsetHeader,
                HardwareKind.Cooling             => LanguageResources.HardwareSelectionCoolerHeader,
                HardwareKind.CPU                 => LanguageResources.HardwareSelectionCPUHeader,
                HardwareKind.Display             => LanguageResources.HardwareSelectionDisplayHeader,
                HardwareKind.EmbeddedController  => LanguageResources.HardwareSelectionEmbeddedControllerHeader,
                HardwareKind.Firmware            => LanguageResources.HardwareSelectionFirmwareHeader,
                HardwareKind.GPU                 => LanguageResources.HardwareSelectionGPUHeader,
                HardwareKind.Memory              => LanguageResources.HardwareSelectionMemoryHeader,
                HardwareKind.Network             => LanguageResources.HardwareSelectionNetworkHeader,
                HardwareKind.PowerMonitor        => LanguageResources.HardwareSelectionPowerMonitorHeader,
                HardwareKind.PSU                 => LanguageResources.HardwareSelectionPSUHeader,
                HardwareKind.Storage             => LanguageResources.HardwareSelectionStorageHeader,
                HardwareKind.SuperIO             => LanguageResources.HardwareSelectionSuperIOHeader,
                HardwareKind.UPS                 => LanguageResources.HardwareSelectionUPSHeader,
                HardwareKind.Other               => LanguageResources.HardwareSelectionOtherHeader,
                _                                => LanguageResources.FanControlModeUnknown,
            };
        }

        /// <summary>
        /// Retrieves access role name.
        /// </summary>
        /// <param name="role">The role used by the operation.</param>
        /// <returns>The requested access role name.</returns>
        public static string GetAccessRoleName(HardwareMonitorAccessRole role)
        {
            switch (role)
            {
                case HardwareMonitorAccessRole.Local:
                    return LanguageResources.LocalRoleHeader;
                case HardwareMonitorAccessRole.Administrator:
                    return LanguageResources.AdministratorRoleHeader;
                case HardwareMonitorAccessRole.User:
                    return LanguageResources.UserRoleHeader;
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// Processes hardware discovery failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by hardware discovery failed.</returns>
        public static string HardwareDiscoveryFailed(string message)
        {
            return Format(LanguageResources.HardwareDiscoveryFailedFormat, message);
        }

        /// <summary>
        /// Formats the status shown for an immutable imported hardware snapshot.
        /// </summary>
        /// <param name="capturedUtc">The UTC timestamp stored with the imported snapshot.</param>
        /// <returns>The localized imported hardware data status.</returns>
        public static string ImportedHardwareDataStatus(DateTime capturedUtc)
        {
            return Format(LanguageResources.ImportedHardwareDataStatusFormat, capturedUtc.ToLocalTime());
        }

        /// <summary>
        /// Processes hardware report save failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by hardware report save failed.</returns>
        public static string HardwareReportSaveFailed(string message)
        {
            return Format(LanguageResources.HardwareReportSaveFailedFormat, message);
        }

        /// <summary>
        /// Processes hardware report and sensor screenshot save failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by hardware report and sensor screenshot save failed.</returns>
        public static string HardwareReportAndSensorScreenshotSaveFailed(string message)
        {
            return Format(LanguageResources.HardwareReportAndSensorScreenshotSaveFailedFormat, message);
        }

        /// <summary>
        /// Processes manual control failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by manual control failed.</returns>
        public static string ManualControlFailed(string message)
        {
            return Format(LanguageResources.ManualControlFailedFormat, message);
        }

        /// <summary>
        /// Processes manual target for the hardware monitor translation component.
        /// </summary>
        /// <param name="dutyPercent">The duty percent used by the operation.</param>
        /// <returns>The value produced by manual target.</returns>
        public static string ManualTarget(int dutyPercent)
        {
            return Format(LanguageResources.ManualTargetFormat, dutyPercent);
        }

        /// <summary>
        /// Formats a remote-update status for the current user-interface culture.
        /// </summary>
        /// <param name="status">The semantic remote-update status received from the service.</param>
        /// <returns>The localized status text.</returns>
        public static string RemoteUpdateStatus(RemoteUpdateStatus status)
        {
            if (status == null)
            {
                return string.Empty;
            }

            switch (status.State)
            {
                case RemoteUpdateJobState.Checking:
                    return LanguageResources.CheckingForUpdates;
                case RemoteUpdateJobState.UpdateAvailable:
                    return status.Repair
                        ? LanguageResources.RemoteRepairAvailable
                        : LanguageResources.RemoteUpdateAvailableStatus;
                case RemoteUpdateJobState.WaitingForUser:
                    return LanguageResources.RemoteUpdateWaitingForUser;
                case RemoteUpdateJobState.Downloading:
                    return LanguageResources.UpdaterDownloading;
                case RemoteUpdateJobState.Verifying:
                    return LanguageResources.UpdaterVerifying;
                case RemoteUpdateJobState.Applying:
                    return LanguageResources.UpdaterApplying;
                case RemoteUpdateJobState.Restarting:
                case RemoteUpdateJobState.Completed:
                    return LanguageResources.UpdaterCompleted;
                case RemoteUpdateJobState.NoUpdate:
                    return LanguageResources.NoUpdateAvailable;
                case RemoteUpdateJobState.Canceled:
                    return LanguageResources.RemoteUpdateCanceled;
                case RemoteUpdateJobState.Failed:
                    return string.IsNullOrWhiteSpace(status.Message)
                        ? LanguageResources.RemoteUpdateFailed
                        : status.Message;
                default:
                    return status.Message ?? string.Empty;
            }
        }

        /// <summary>
        /// Formats the local-user confirmation countdown for a remote update.
        /// </summary>
        /// <param name="remainingSeconds">The number of seconds remaining before the update starts.</param>
        /// <returns>The localized countdown text.</returns>
        public static string RemoteUpdateCountdown(int remainingSeconds)
        {
            return Format(LanguageResources.RemoteUpdateCountdownFormat, remainingSeconds);
        }

        /// <summary>
        /// Processes mode for the hardware monitor translation component.
        /// </summary>
        /// <param name="modeName">The mode name used by the operation.</param>
        /// <returns>The value produced by mode.</returns>
        public static string Mode(string modeName)
        {
            return Format(LanguageResources.ModeFormat, modeName);
        }

        /// <summary>
        /// Processes sensor screenshot save failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by sensor screenshot save failed.</returns>
        public static string SensorScreenshotSaveFailed(string message)
        {
            return Format(LanguageResources.SensorScreenshotSaveFailedFormat, message);
        }

        /// <summary>
        /// Processes sensor screenshot subtitle for the hardware monitor translation component.
        /// </summary>
        /// <param name="rowCount">The row count used by the operation.</param>
        /// <param name="includeSMBIOS">The include SMBIOS used by the operation.</param>
        /// <param name="timestamp">The timestamp used by the operation.</param>
        /// <returns>The value produced by sensor screenshot subtitle.</returns>
        public static string SensorScreenshotSubtitle(int rowCount, bool includeSMBIOS, DateTime timestamp)
        {
            var scope = includeSMBIOS
                ? LanguageResources.SensorScreenshotScopeAll
                : LanguageResources.SensorScreenshotScopeWithoutSMBIOS;

            return Format(LanguageResources.SensorScreenshotSubtitleFormat, scope, rowCount, timestamp);
        }

        /// <summary>
        /// Processes sensor update failed for the hardware monitor translation component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by sensor update failed.</returns>
        public static string SensorUpdateFailed(string message)
        {
            return Format(LanguageResources.SensorUpdateFailedFormat, message);
        }

        /// <summary>
        /// Processes status for the hardware monitor translation component.
        /// </summary>
        /// <param name="hardwareCount">The hardware count used by the operation.</param>
        /// <param name="sensorCount">The sensor count used by the operation.</param>
        /// <param name="updateTime">The update time used by the operation.</param>
        /// <param name="sensorUpdateDurationMilliseconds">The sensor update duration milliseconds used by the operation.</param>
        /// <param name="pingDurationMilliseconds">The ping duration milliseconds used by the operation.</param>
        /// <returns>The value produced by status.</returns>
        public static string Status(
            int hardwareCount,
            int sensorCount,
            string updateTime,
            long? sensorUpdateDurationMilliseconds,
            long? pingDurationMilliseconds)
        {
            var duration = string.Empty;

            // Optional timing fragments include their own leading separators in the localized resources.
            if (sensorUpdateDurationMilliseconds.HasValue)
            {
                duration = Format(LanguageResources.StatusDurationFormat, sensorUpdateDurationMilliseconds.Value);
            }

            var ping = string.Empty;

            if (pingDurationMilliseconds.HasValue)
            {
                ping = Format(LanguageResources.StatusPingFormat, pingDurationMilliseconds.Value);
            }

            return Format(LanguageResources.StatusFormat, hardwareCount, sensorCount, updateTime, duration + ping);
        }

        /// <summary>
        /// Updates check failed.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by update check failed.</returns>
        public static string UpdateCheckFailed(string message)
        {
            return Format(LanguageResources.UpdateCheckFailedFormat, message);
        }

        /// <summary>
        /// Updates r failed.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by updater failed.</returns>
        public static string UpdaterFailed(string message)
        {
            return Format(LanguageResources.UpdaterFailedFormat, message);
        }

        /// <summary>
        /// Updates r manual start warning.
        /// </summary>
        /// <param name="directory">The directory used by the operation.</param>
        /// <returns>The value produced by updater manual start warning.</returns>
        public static string UpdaterManualStartWarning(string directory)
        {
            return Format(LanguageResources.UpdaterManualStartWarningFormat, directory);
        }

        #endregion

        #region Private

        /// <summary>
        /// Processes format for the hardware monitor translation component.
        /// </summary>
        /// <param name="format">The format used by the operation.</param>
        /// <param name="arguments">The arguments used by the operation.</param>
        /// <returns>The value produced by format.</returns>
        private static string Format(string format, params object[] arguments)
        {
            return string.Format(Culture.GetCurrent(), format, arguments);
        }

        #endregion
    }
}
