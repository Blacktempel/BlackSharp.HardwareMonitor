// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.Localization.Tests
{
    /// <summary>
    /// Verifies the application translation facade independently of individual resource wording.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorTranslationTests
    {
        #region Public

        /// <summary>
        /// Verifies every formatted translation produces a usable result for its supported argument variants.
        /// </summary>
        [TestMethod]
        public void FormattedTranslationsProduceTextForSupportedArguments()
        {
            // Act
            var translations = new[]
            {
                HardwareMonitorTranslation.AutomaticControlFailed("Details"),
                HardwareMonitorTranslation.CloseConnectionConfirmation("System"),
                HardwareMonitorTranslation.ConnectionAttemptFailed(1, 3, "Details"),
                HardwareMonitorTranslation.ConnectionAttemptsExhausted(3, "Details"),
                HardwareMonitorTranslation.ConnectionAttemptStatus(1, 3),
                HardwareMonitorTranslation.ConnectionTestFailed("Details"),
                HardwareMonitorTranslation.CurrentDuty(42.5),
                HardwareMonitorTranslation.DriverStatus("Details"),
                HardwareMonitorTranslation.HardwareDiscoveryFailed("Details"),
                HardwareMonitorTranslation.ImportedHardwareDataStatus(DateTime.UtcNow),
                HardwareMonitorTranslation.HardwareReportSaveFailed("Details"),
                HardwareMonitorTranslation.HardwareReportAndSensorScreenshotSaveFailed("Details"),
                HardwareMonitorTranslation.ManualControlFailed("Details"),
                HardwareMonitorTranslation.ManualTarget(42),
                HardwareMonitorTranslation.RemoteUpdateCountdown(10),
                HardwareMonitorTranslation.Mode("Automatic"),
                HardwareMonitorTranslation.SensorScreenshotSaveFailed("Details"),
                HardwareMonitorTranslation.SensorScreenshotSubtitle(3, false, DateTime.UtcNow),
                HardwareMonitorTranslation.SensorScreenshotSubtitle(3, true, DateTime.UtcNow),
                HardwareMonitorTranslation.SensorUpdateFailed("Details"),
                HardwareMonitorTranslation.Status(2, 4, "12:00", null, null),
                HardwareMonitorTranslation.Status(2, 4, "12:00", 5, 6),
                HardwareMonitorTranslation.UpdateCheckFailed("Details"),
                HardwareMonitorTranslation.UpdaterFailed("Details"),
                HardwareMonitorTranslation.UpdaterManualStartWarning("C:\\Update"),
            };

            // Assert
            Assert.IsTrue(translations.All(value => !string.IsNullOrWhiteSpace(value)));
        }

        /// <summary>
        /// Verifies that every protocol enumeration value has a translation mapping.
        /// </summary>
        [TestMethod]
        public void ProtocolValuesResolveToLocalizedDisplayText()
        {
            // Act and assert
            foreach (var mode in (FanControlMode[])Enum.GetValues(typeof(FanControlMode)))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(HardwareMonitorTranslation.FormatFanControlMode(mode)));
            }

            foreach (var kind in (SensorKind[])Enum.GetValues(typeof(SensorKind)))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(HardwareMonitorTranslation.GetSensorGroupName(kind)));
            }

            foreach (var kind in (HardwareKind[])Enum.GetValues(typeof(HardwareKind)))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(HardwareMonitorTranslation.GetHardwareKindName(kind)));
            }

            foreach (var role in (HardwareMonitorAccessRole[])Enum.GetValues(typeof(HardwareMonitorAccessRole)))
            {
                var value = HardwareMonitorTranslation.GetAccessRoleName(role);

                if (role == HardwareMonitorAccessRole.None)
                {
                    Assert.AreEqual(string.Empty, value);
                }
                else
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value));
                }
            }

            Assert.IsFalse(string.IsNullOrWhiteSpace(HardwareMonitorTranslation.GetInformationGroupName(null)));

            Assert.AreEqual("Custom", HardwareMonitorTranslation.GetInformationGroupName("Custom"));
        }

        /// <summary>
        /// Verifies all remote-update states, repair selection, failure fallback, and null handling.
        /// </summary>
        [TestMethod]
        public void RemoteUpdateStatesResolveToLocalizedStatusText()
        {
            // Act and assert
            Assert.AreEqual(string.Empty, HardwareMonitorTranslation.RemoteUpdateStatus(null));

            foreach (var state in (RemoteUpdateJobState[])Enum.GetValues(typeof(RemoteUpdateJobState)))
            {
                var text = HardwareMonitorTranslation.RemoteUpdateStatus(
                    new RemoteUpdateStatus
                    {
                        State   = state,
                        Message = "Details",
                    });

                Assert.IsFalse(string.IsNullOrWhiteSpace(text));
            }

            Assert.IsFalse(
                string.IsNullOrWhiteSpace(
                    HardwareMonitorTranslation.RemoteUpdateStatus(
                        new RemoteUpdateStatus
                        {
                            State  = RemoteUpdateJobState.UpdateAvailable,
                            Repair = true,
                        })));
            Assert.IsFalse(
                string.IsNullOrWhiteSpace(
                    HardwareMonitorTranslation.RemoteUpdateStatus(
                        new RemoteUpdateStatus
                        {
                            State = RemoteUpdateJobState.Failed,
                        })));

            Assert.AreEqual(
                string.Empty,
                HardwareMonitorTranslation.RemoteUpdateStatus(
                    new RemoteUpdateStatus
                    {
                        State = (RemoteUpdateJobState)int.MaxValue,
                    }));
        }

        #endregion
    }
}
