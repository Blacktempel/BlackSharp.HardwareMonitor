// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies hardware-tree projection, synchronization and fan-control behavior.
    /// </summary>
    [TestClass]
    public sealed class HardwareTreeNodeViewModelTests
    {
        #region Public

        /// <summary>
        /// Checks that the fan editor initializes from the manual target and retains a user edit when telemetry changes.
        /// </summary>
        /// <param name="targetPercent">The configured manual target.</param>
        /// <param name="measuredDuty">The independent measured duty, or null.</param>
        [TestMethod]
        [DataRow(33D, null)]
        [DataRow(33D, 70D)]
        [DataRow(0D, 99D)]
        public void FanEditorUsesManualTargetAndPreservesUserEdits(double targetPercent, double? measuredDuty)
        {
            // Arrange
            var hardware = new HardwareModel
            {
                HardwareID = "device",
                Controls   = new[]
                {
                    new ControlModel
                    {
                        ControlID          = "fan",
                        Name               = "Example fan",
                        IsFanControl       = true,
                        CurrentMode        = FanControlMode.ManualDuty,
                        ManualDutyPercent  = targetPercent,
                        CurrentDutyPercent = measuredDuty,
                        CanSetManualDuty   = true,
                    },
                },
            };

            // Act
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

            var control = FindNode(root, "Example fan");
            var initial = control.ManualDutyPercent;

            control.ManualDutyPercent = 64;
            control.Refresh();

            // Assert
            Assert.AreEqual((decimal)targetPercent, initial);
            Assert.AreEqual(64m, control.ManualDutyPercent);
        }

        /// <summary>
        /// Checks that live fan telemetry replaces the previous command message without overwriting the manual value in the editor.
        /// </summary>
        /// <param name="mode">The mode reported by the replacement telemetry.</param>
        /// <param name="targetPercent">The replacement manual target, or null for automatic mode.</param>
        [TestMethod]
        [DataRow(FanControlMode.ManualDuty, 64D)]
        [DataRow(FanControlMode.Automatic, null)]
        public async Task FanTelemetryReplacesPreviousTargetMessage(FanControlMode mode, double? targetPercent)
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var hardware = CreateCompleteHardware();

            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

            var control = FindNode(root, "Case fan");

            control.ManualDutyPercent = 33;

            await control.ApplyManualFanDutyCommand.ExecuteAsync(null);

            var replacement = CopyHardware(hardware, controls: new[]
            {
                new ControlModel
                {
                    ControlID           = "fan-1",
                    Name                = "Case fan",
                    IsFanControl        = true,
                    CurrentMode         = mode,
                    ManualDutyPercent   = targetPercent,
                    CanSetManualDuty    = true,
                    CanSetAutomaticMode = true,
                },
            });

            // Act
            root.UpdateHardware(replacement);
            root.Refresh();

            // Assert
            Assert.AreSame(control, FindNode(root, "Case fan"));

            Assert.AreEqual(33m, control.ManualDutyPercent);

            Assert.IsFalse(control.Detail.Contains(HardwareMonitorTranslation.ManualTarget(33), StringComparison.Ordinal));

            if (targetPercent.HasValue)
            {
                Assert.IsTrue(control.Detail.Contains(
                    HardwareMonitorTranslation.ManualTarget((int)targetPercent.Value), StringComparison.Ordinal));
            }
        }

        /// <summary>
        /// Verifies charge-status flags and formatted text for the supplied percentages.
        /// </summary>
        /// <param name="kind">The hardware category that owns the charge sensor.</param>
        /// <param name="charge">The current charge percentage.</param>
        /// <param name="good">The expected normal charge indication.</param>
        /// <param name="warning">The expected low charge indication.</param>
        /// <param name="bad">The expected critical charge indication.</param>
        [TestMethod]
        [DataRow(HardwareKind.Battery,   0.0 , false, false, true )]
        [DataRow(HardwareKind.Battery,  10.0 , false, false, true )]
        [DataRow(HardwareKind.Battery,  10.01, false, true , false)]
        [DataRow(HardwareKind.Battery,  11.0 , false, true , false)]
        [DataRow(HardwareKind.Battery,  20.0 , false, true , false)]
        [DataRow(HardwareKind.Battery,  20.01, true , false, false)]
        [DataRow(HardwareKind.Battery,  21.0 , true , false, false)]
        [DataRow(HardwareKind.Battery, 100.0 , true , false, false)]
        [DataRow(HardwareKind.UPS    ,   0.0 , false, false, true )]
        [DataRow(HardwareKind.UPS    ,  10.0 , false, false, true )]
        [DataRow(HardwareKind.UPS    ,  10.01, false, true , false)]
        [DataRow(HardwareKind.UPS    ,  20.0 , false, true , false)]
        [DataRow(HardwareKind.UPS    ,  20.01, true , false, false)]
        [DataRow(HardwareKind.UPS    , 100.0 , true , false, false)]
        public void BatteryChargeBadgeUsesPercentageThresholds(HardwareKind kind, double charge, bool good, bool warning, bool bad)
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");
            var hardware = CreateChargeHardware(kind, charge);

            // Act
            var node = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

            // Assert
            Assert.IsTrue(node.HasBatteryChargeStatus);

            Assert.AreEqual(good   , node.IsBatteryChargeGood   );
            Assert.AreEqual(warning, node.IsBatteryChargeWarning);
            Assert.AreEqual(bad    , node.IsBatteryChargeBad    );
            Assert.AreEqual(charge.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture) + " %", node.BatteryChargeText);
            Assert.AreEqual("Charge: " + node.BatteryChargeText, node.BatteryChargeToolTip);
        }

        /// <summary>
        /// Verifies false charge-status flags and empty text for missing or invalid readings.
        /// </summary>
        /// <param name="charge">The unavailable or invalid current reading.</param>
        [TestMethod]
        [DataRow(null)]
        [DataRow(-1.0)]
        [DataRow(100.01)]
        [DataRow(double.NaN)]
        [DataRow(double.PositiveInfinity)]
        [DataRow(double.NegativeInfinity)]
        public void BatteryChargeBadgeHidesUnavailablePercentage(double? charge)
        {
            // Arrange
            var hardware = CreateChargeHardware(HardwareKind.Battery, charge);

            // Act
            var node = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

            // Assert
            Assert.IsFalse(node.HasBatteryChargeStatus);
            Assert.IsFalse(node.IsBatteryChargeGood);
            Assert.IsFalse(node.IsBatteryChargeWarning);
            Assert.IsFalse(node.IsBatteryChargeBad);

            Assert.AreEqual(string.Empty, node.BatteryChargeText);
            Assert.AreEqual(string.Empty, node.BatteryChargeToolTip);
        }

        /// <summary>
        /// Verifies an unavailable charge status for stale readings and mismatched sensor metadata or hardware kinds.
        /// </summary>
        [TestMethod]
        public void BatteryChargeBadgeRequiresCurrentChargeSensor()
        {
            // Arrange
            var models = new[]
            {
                CreateChargeHardware(HardwareKind.Battery, 70.0, stale: true),
                CreateChargeHardware(HardwareKind.Battery, 70.0, unit: "V"),
                CreateChargeHardware(HardwareKind.Battery, 70.0, sensorKind: SensorKind.Load),
                CreateChargeHardware(HardwareKind.Battery, 70.0, chargeSuffix: "/Sensor/UnrelatedLevel"),
                CreateChargeHardware(HardwareKind.UPS, 70.0, chargeSuffix: "/Sensor/ChargeLevel"),
                CreateChargeHardware(HardwareKind.GPU, 70.0),
            };

            // Create a node for each supplied model and assert that its charge status is unavailable.
            foreach (var hardware in models)
            {
                // Act
                var node = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

                // Assert
                Assert.IsFalse(node.HasBatteryChargeStatus);
            }
        }

        /// <summary>
        /// Verifies charge-status changes, property notifications and an unchanged sensor-node reference.
        /// </summary>
        [TestMethod]
        public void BatteryChargeBadgeRefreshesAlongValueOnlyFastPath()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var node = HardwareTreeNodeViewModel.CreateHardwareNode(
                CreateChargeHardware(HardwareKind.Battery, 64.0),
                new TestHardwareMonitorClient(),
                TemperatureUnit.Celsius);

            var sensor = FindNode(node, "Charge");

            var notices = new List<string>();
            int collectionChanges = 0;

            node.PropertyChanged += (_, args) => notices.Add(args.PropertyName);
            node.Children.CollectionChanged += (_, _) => ++collectionChanges;

            // Act
            node.UpdateHardware(CreateChargeHardware(HardwareKind.Battery, 20.0));
            var changed = node.RefreshTree();

            // Assert
            Assert.IsFalse(changed);

            Assert.AreEqual(0, collectionChanges);

            Assert.AreSame(sensor, FindNode(node, "Charge"));

            Assert.IsTrue(node.IsBatteryChargeWarning);

            Assert.AreEqual("20.00 %", node.BatteryChargeText);

            CollectionAssert.Contains(notices, nameof(HardwareTreeNodeViewModel.IsBatteryChargeWarning));
            CollectionAssert.Contains(notices, nameof(HardwareTreeNodeViewModel.BatteryChargeText));
            CollectionAssert.Contains(notices, nameof(HardwareTreeNodeViewModel.BatteryChargeToolTip));

            // Act
            node.UpdateHardware(CreateChargeHardware(HardwareKind.Battery, 10.0));
            node.RefreshTree();

            // Assert
            Assert.IsTrue(node.IsBatteryChargeBad);
            Assert.IsFalse(node.IsBatteryChargeWarning);

            // Act
            node.UpdateHardware(CreateChargeHardware(HardwareKind.Battery, null));
            node.RefreshTree();

            // Assert
            Assert.IsFalse(node.HasBatteryChargeStatus);
        }

        /// <summary>
        /// Verifies that the charge badge uses the selected language's number format.
        /// Checks that the badge disappears when the node changes to a different hardware kind.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public void BatteryChargeBadgeFormatsSelectedCultureAndTracksHardwareKind()
        {
            var originalCulture = Culture.GetCurrent();

            try
            {
                // Arrange
                Culture.SetCurrent("de-DE");
                using var callbackCulture = new TemporaryCulture("en-US");

                var original = CreateChargeHardware(HardwareKind.Battery, 39.5);

                // Act
                var node = HardwareTreeNodeViewModel.CreateHardwareNode(original, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

                // Assert
                Assert.AreEqual("39,50 %", node.BatteryChargeText);

                // Act
                node.UpdateHardware(CopyHardware(original, hardwareKind: HardwareKind.GPU));
                node.RefreshTree();

                // Assert
                Assert.IsFalse(node.HasBatteryChargeStatus);
            }
            finally
            {
                Culture.SetCurrent(originalCulture.Name);
            }
        }

        /// <summary>
        /// Checks that a drive usage discrepancy appears independently of the SMART health indicator.
        /// </summary>
        [TestMethod]
        public void DriveUsageDiscrepancyIsIndependentOfSmartHealth()
        {
            // Arrange
            var client = new TestHardwareMonitorClient();

            var usage = new HardwareStateModel
            {
                StateID   = "storage/a/State/UsageValidation",
                StateKind = HardwareStateKind.Enumeration,
                Value     = "FARM reports 18000 h; SMART reports 12 h.",
                RawValue  = "UsageValidationDiscrepancy",
            };

            var model = CreateDriveModel("storage/a", "Bad", "SMART detected a failure.", usage);

            // Act
            var drive = HardwareTreeNodeViewModel.CreateHardwareNode(model, client, TemperatureUnit.Celsius);

            // Assert
            Assert.IsTrue(drive.IsDriveHealthBad);
            Assert.IsTrue(drive.HasDriveUsageDiscrepancy);

            Assert.AreEqual(usage.Value, drive.DriveUsageToolTip);
            Assert.AreEqual(usage.Value, drive.Children.Single(child => child.IsDriveUsageBanner).DriveBannerText);
            Assert.AreEqual("SMART detected a failure.", drive.Children.Single(child => child.DriveBannerKind == "Health").DriveBannerText);

            // Act
            drive.UpdateHardware(CreateDriveModel("storage/a", "Good"));
            drive.RefreshTree();

            // Assert
            Assert.IsTrue(drive.IsDriveHealthGood);
            Assert.IsFalse(drive.HasDriveUsageDiscrepancy);
            Assert.IsFalse(drive.Children.Any(child => child.IsDriveUsageBanner));
        }

        /// <summary>
        /// Verifies that an authenticity warning appears aside from the SMART and usage warnings.
        /// </summary>
        /// <param name="status">The authenticity warning to include in the snapshot.</param>
        [TestMethod]
        [DataRow(StorageAuthenticityStatus.KnownFirmware)]
        [DataRow(StorageAuthenticityStatus.ControllerMismatch)]
        [DataRow(StorageAuthenticityStatus.IdentityMismatch)]
        public void DriveAuthenticityWarningHasIndependentBanner(StorageAuthenticityStatus status)
        {
            // Arrange
            var client = new TestHardwareMonitorClient();

            var authenticity = new HardwareStateModel
            {
                StateID   = "storage/a" + StorageAuthenticityStatusExtensions.StateIDSuffix,
                StateKind = HardwareStateKind.Enumeration,
                RawValue  = status.ToRawValue(),
                Value     = "The drive reports conflicting identity data.",
            };

            var usage = new HardwareStateModel
            {
                StateID   = "storage/a/State/UsageValidation",
                StateKind = HardwareStateKind.Enumeration,
                RawValue  = "UsageValidationDiscrepancy",
                Value     = "The operating-hour counters disagree.",
            };

            var model = CreateDriveModel("storage/a", "Bad", "SMART detected a failure.", usage, authenticity);

            // Act
            var drive = HardwareTreeNodeViewModel.CreateHardwareNode(model, client, TemperatureUnit.Celsius);

            // Assert
            Assert.IsTrue(drive.IsDriveHealthBad);
            Assert.IsTrue(drive.HasDriveUsageDiscrepancy);
            Assert.IsTrue(drive.HasDriveAuthenticityWarning);

            Assert.AreEqual(authenticity.Value, drive.DriveAuthenticityToolTip);
            Assert.AreEqual(authenticity.Value, drive.Children.Single(child => child.DriveBannerKind == "Authenticity").DriveBannerText);
            Assert.AreEqual(usage.Value, drive.Children.Single(child => child.IsDriveUsageBanner).DriveBannerText);

            // Act
            drive.UpdateHardware(CreateDriveModel("storage/a", "Good"));
            drive.RefreshTree();

            // Assert
            Assert.IsFalse(drive.HasDriveAuthenticityWarning);
            Assert.IsFalse(drive.Children.Any(child => child.IsDriveAuthenticityBanner));
        }

        /// <summary>
        /// Verifies that an unavailable or unremarkable authenticity assessment does not show a warning.
        /// </summary>
        /// <param name="status">The non-warning authenticity status.</param>
        [TestMethod]
        [DataRow(StorageAuthenticityStatus.Unavailable)]
        [DataRow(StorageAuthenticityStatus.NoDiscrepancy)]
        public void DriveAuthenticityNonWarningStatusDoesNotShowBanner(StorageAuthenticityStatus status)
        {
            // Arrange
            var client = new TestHardwareMonitorClient();

            var model  = CreateDriveModel("storage/a", "Good", authenticity: new HardwareStateModel
            {
                StateID   = "storage/a" + StorageAuthenticityStatusExtensions.StateIDSuffix,
                StateKind = HardwareStateKind.Enumeration,
                RawValue  = status.ToRawValue(),
            });

            // Act
            var drive = HardwareTreeNodeViewModel.CreateHardwareNode(model, client, TemperatureUnit.Celsius);

            // Assert
            Assert.IsFalse(drive.HasDriveAuthenticityWarning);
            Assert.IsFalse(drive.Children.Any(child => child.IsDriveAuthenticityBanner));
        }

        /// <summary>
        /// Verifies that unknown and malformed authenticity telemetry does not show a warning.
        /// </summary>
        /// <param name="rawValue">The unsupported wire value.</param>
        [TestMethod]
        [DataRow("")]
        [DataRow("99")]
        [DataRow("04")]
        [DataRow(" 4")]
        [DataRow("2,3")]
        [DataRow(nameof(StorageAuthenticityStatus.KnownFirmware))]
        public void DriveAuthenticityUnsupportedRawValueDoesNotShowBanner(string rawValue)
        {
            // Arrange
            var client = new TestHardwareMonitorClient();

            var model  = CreateDriveModel("storage/a", "Good", authenticity: new HardwareStateModel
            {
                StateID   = "storage/a" + StorageAuthenticityStatusExtensions.StateIDSuffix,
                StateKind = HardwareStateKind.Enumeration,
                RawValue  = rawValue,
            });

            // Act
            var drive = HardwareTreeNodeViewModel.CreateHardwareNode(model, client, TemperatureUnit.Celsius);

            // Assert
            Assert.IsFalse(drive.HasDriveAuthenticityWarning);
            Assert.IsFalse(drive.Children.Any(child => child.IsDriveAuthenticityBanner));
        }

        /// <summary>
        /// Checks that refreshing a drive updates its SMART severity and explanation without replacing its existing sensor node.
        /// </summary>
        [TestMethod]
        public void DriveHealthRefreshUpdatesSeverityAndDetails()
        {
            // Arrange
            var client = new TestHardwareMonitorClient();

            // Act
            var drive   = HardwareTreeNodeViewModel.CreateHardwareNode(CreateDriveModel("storage/a", "Good"      ), client, TemperatureUnit.Celsius);
            var unknown = HardwareTreeNodeViewModel.CreateHardwareNode(CreateDriveModel("storage/b", string.Empty), client, TemperatureUnit.Celsius);

            // Assert
            Assert.IsTrue(drive.IsDriveHealthGood);
            Assert.IsTrue(unknown.HasDriveHealthStatus);
            Assert.IsFalse(unknown.IsDriveHealthGood);

            Assert.AreEqual(LanguageResources.DriveHealthUnavailable, unknown.DriveHealthText);

            var sensor = drive.FindSensorNode("storage/a", "temperature");
            Assert.IsNotNull(sensor);

            // Act
            drive.IsExpanded = true;
            drive.UpdateHardware(CreateDriveModel("storage/a", "Warning", "The spare capacity has fallen."));
            drive.RefreshTree();

            // Assert
            Assert.AreSame(sensor, drive.FindSensorNode("storage/a", "temperature"));

            Assert.IsTrue(drive.IsExpanded);
            Assert.IsTrue(drive.IsDriveHealthWarning);

            Assert.AreEqual(LanguageResources.DriveHealthUnavailable, unknown.DriveHealthText);
            Assert.AreEqual("The spare capacity has fallen.", drive.DriveHealthToolTip);
            Assert.AreEqual(drive.DriveHealthToolTip, drive.Children[0].DriveHealthDetailsText);

            // Act
            drive.UpdateHardware(CreateDriveModel("storage/a", "Bad", "The drive reports read-only mode."));
            drive.RefreshTree();

            // Assert
            Assert.IsTrue(drive.IsDriveHealthBad);

            Assert.AreEqual("The drive reports read-only mode.", drive.Children[0].Detail);

            // Act
            drive.UpdateHardware(CreateDriveModel("storage/a", "Good"));
            drive.RefreshTree();

            // Assert
            Assert.IsTrue(drive.IsDriveHealthGood);
            Assert.IsFalse(drive.Children.Any(child => child.DriveHealthDetailsText != null));
        }

        /// <summary>
        /// Verifies that a complete hardware model is projected into stable, formatted tree nodes.
        /// </summary>
        [TestMethod]
        public void CreateHardwareNode_ProjectsCompleteHardwareTree()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var client   = new TestHardwareMonitorClient();
            var hardware = CreateCompleteHardware();

            // Act and assert
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, client, TemperatureUnit.Celsius);

            Assert.AreEqual("Mainboard"         , root.Name        );
            Assert.AreEqual(HardwareKind.SuperIO, root.HardwareKind);

            Assert.IsTrue(root.Detail.Contains("Vendor Model", StringComparison.Ordinal));
            Assert.IsTrue(root.IsSMBIOSHardware);

            Assert.IsFalse(root.IsFanControl);

            Assert.IsTrue(root.IsValueTextVisible);
            Assert.IsTrue(root.TreeStateKeySegment.Contains("SMBIOS/main", StringComparison.Ordinal));

            Assert.HasCount(11, root.Children);

            var subHardware = FindNode(root, "Child device");

            Assert.AreEqual(HardwareKind.Storage, subHardware.HardwareKind);

            Assert.IsFalse(subHardware.IsSMBIOSHardware);

            var identity = FindNode(root, "Product");

            Assert.AreEqual("Visible value", identity.ValueText);

            Assert.HasCount(2, identity.Children);

            Assert.AreEqual("Raw child", FindNode(identity, "Raw property").ValueText);

            Assert.IsFalse(string.IsNullOrWhiteSpace(FindNode(identity, "Missing property").ValueText));

            var state = FindNode(root, "Ready");

            Assert.AreEqual("True", state.ValueText);

            Assert.HasCount(2, state.Children);

            Assert.AreEqual("Raw state", FindNode(state, "Raw state property").ValueText);

            Assert.IsFalse(string.IsNullOrWhiteSpace(FindNode(state, "Missing state property").ValueText));

            Assert.AreEqual("1.235 V"  , FindNode(root, "Voltage").ValueText                 );

            Assert.IsTrue(FindNode(root, "Voltage").CanShowSensorHistory);
            Assert.IsTrue(FindNode(root, "Voltage").HasSensorActions);
            Assert.IsFalse(root.HasSensorActions);

            Assert.AreEqual("42.25 °C" , FindNode(root, "Celsius").ValueText                 );
            Assert.AreEqual("42.00 °C" , FindNode(root, "Fahrenheit source").ValueText       );
            Assert.AreEqual("26.85 °C" , FindNode(root, "Kelvin source").ValueText           );
            Assert.AreEqual("10.00 xyz", FindNode(root, "Unknown temperature unit").ValueText);
            Assert.AreEqual("2.5 MHz"  , FindNode(root, "Clock").ValueText                   );
            Assert.AreEqual("999 B"    , FindNode(root, "Bytes").ValueText                   );
            Assert.AreEqual("1.5 kB"   , FindNode(root, "Kilobytes").ValueText               );
            Assert.AreEqual("2 MB"     , FindNode(root, "Megabytes").ValueText               );
            Assert.AreEqual("-3 GB"    , FindNode(root, "Gigabytes").ValueText               );
            Assert.AreEqual("4 TB"     , FindNode(root, "Terabytes").ValueText               );

            Assert.IsFalse(string.IsNullOrWhiteSpace(FindNode(root, "Unavailable").ValueText));

            var control = FindNode(root, "Case fan");

            Assert.IsTrue(control.IsFanControl);

            Assert.IsFalse(control.IsValueTextVisible);

            Assert.IsTrue(control.SupportsManualDuty);
            Assert.IsTrue(control.SupportsAutomaticMode);
            Assert.IsTrue(control.CanSetManualDuty);
            Assert.IsTrue(control.CanSetAutomaticMode);

            Assert.AreEqual(37m                   , control.ManualDutyPercent);
            Assert.AreEqual("Experimental control", control.ControlSafetyNote);

            Assert.IsTrue(control.TreeStateKeySegment.Contains("fan-1", StringComparison.Ordinal));

            root.Refresh();
            root.ApplyTemperatureUnit((TemperatureUnit)999);

            Assert.AreEqual("42.25 °C", FindNode(root, "Celsius").ValueText);
        }

        /// <summary>
        /// Checks the units used for current or last valid frequency and throughput readings.
        /// </summary>
        /// <param name="kind">The type of measurement.</param>
        /// <param name="unit">The unit supplied with the reading.</param>
        /// <param name="value">The current reading, or <see langword="null"/>.</param>
        /// <param name="lastValidValue">The last valid reading, or <see langword="null"/>.</param>
        /// <param name="expected">The formatted reading in US English.</param>
        [TestMethod]
        [DataRow(SensorKind.Clock     , "Hz"  ,                  2D,    null, "2 Hz")]
        [DataRow(SensorKind.Clock     , "Hz"  ,                999D,    null, "999 Hz")]
        [DataRow(SensorKind.Clock     , "Hz"  ,              1_000D,    null, "1 kHz")]
        [DataRow(SensorKind.Clock     , "Hz"  ,              2_500D,    null, "2.5 kHz")]
        [DataRow(SensorKind.Clock     , "Hz"  ,          1_000_000D,    null, "1 MHz")]
        [DataRow(SensorKind.Clock     , "Hz"  ,          2_500_000D,    null, "2.5 MHz")]
        [DataRow(SensorKind.Clock     , "MHz" ,              2_500D,    null, "2500 MHz")]
        [DataRow(SensorKind.Throughput, "B/s" ,                999D,    null, "999 B/s")]
        [DataRow(SensorKind.Throughput, "B/s" ,              1_000D,    null, "1 kB/s")]
        [DataRow(SensorKind.Throughput, "B/s" ,          2_500_000D,    null, "2.5 MB/s")]
        [DataRow(SensorKind.Throughput, "B/s" ,     -3_000_000_000D,    null, "-3 GB/s")]
        [DataRow(SensorKind.Throughput, "B/s" ,  4_000_000_000_000D,    null, "4 TB/s")]
        [DataRow(SensorKind.Throughput, "B/s" ,                null,  1_500D, "1.5 kB/s")]
        [DataRow(SensorKind.Throughput, "MB/s",               12.5D,    null, "12.5 MB/s")]
        public void FormatSensorValueFormatsFrequencyAndThroughput(
            SensorKind kind, string unit, double? value, double? lastValidValue, string expected)
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var sensor = new SensorModel
            {
                SensorKind     = kind,
                Unit           = unit,
                Value          = value,
                LastValidValue = lastValidValue,
            };

            // Act
            var formatted = HardwareTreeNodeViewModel.FormatSensorValue(sensor, TemperatureUnit.Celsius);

            // Assert
            Assert.AreEqual(expected, formatted);
        }

        /// <summary>
        /// Checks that hardware details combine the manufacturer with the model name without repeating a prefix.
        /// </summary>
        /// <param name="manufacturer">The manufacturer supplied by the hardware snapshot.</param>
        /// <param name="model">The model supplied by the hardware snapshot.</param>
        /// <param name="identity">The expected manufacturer and model portion of the detail text.</param>
        [TestMethod]
        [DataRow("AMD", "AMD Phenom II", "AMD Phenom II")]
        [DataRow("AMD", "amd Radeon HD 5450", "amd Radeon HD 5450")]
        [DataRow("AMD", "AMD(R) Processor", "AMD(R) Processor")]
        [DataRow("A", "AB123", "A AB123")]
        [DataRow("Vendor", "Model", "Vendor Model")]
        [DataRow("Vendor", "vendor", "vendor")]
        [DataRow(" Vendor ", " ", "Vendor")]
        [DataRow("", " Model ", "Model")]
        public void HardwareDetailFormatsManufacturerAndModel(string manufacturer, string model, string identity)
        {
            // Arrange
            var hardware = new HardwareModel
            {
                HardwareID   = "CPU/0",
                HardwareKind = HardwareKind.CPU,
                Manufacturer = manufacturer,
                Model        = model,
            };

            var hardwareKind = HardwareMonitorTranslation.GetHardwareKindName(HardwareKind.CPU);

            // Act
            var node = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

            // Assert
            Assert.AreEqual($"{hardwareKind} - {identity}", node.Detail);
        }

        /// <summary>
        /// Verifies that a changed hardware display name does not change its expansion-state identity.
        /// </summary>
        [TestMethod]
        public void TreeStateKeyUsesHardwareIDInsteadOfDisplayName()
        {
            // Arrange
            var client = new TestHardwareMonitorClient();

            var initial = new HardwareModel
            {
                HardwareID   = "SuperIO/64",
                HardwareKind = HardwareKind.SuperIO,
                Name         = "Initial name",
            };

            var renamed = new HardwareModel
            {
                HardwareID   = "SuperIO/64",
                HardwareKind = HardwareKind.SuperIO,
                Name         = "Resolved mainboard name",
            };

            // Act
            var initialNode = HardwareTreeNodeViewModel.CreateHardwareNode(initial, client, TemperatureUnit.Celsius);
            var renamedNode = HardwareTreeNodeViewModel.CreateHardwareNode(renamed, client, TemperatureUnit.Celsius);

            // Assert
            Assert.AreEqual(initialNode.TreeStateKeySegment, renamedNode.TreeStateKeySegment);

            Assert.IsFalse(initialNode.TreeStateKeySegment.Contains(initial.Name, StringComparison.Ordinal));
        }

        /// <summary>
        /// Verifies graph-action availability for an imported capture with empty history.
        /// </summary>
        [TestMethod]
        public void ImportedHardwareDoesNotOfferSensorHistory()
        {
            // Arrange
            using var client = new ImportedHardwareMonitorClient(HardwareMonitorSnapshot.Empty, null);

            // Act
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                CreateCompleteHardware(),
                client,
                TemperatureUnit.Celsius);

            // Assert
            Assert.IsFalse(FindNode(root, "Voltage").CanShowSensorHistory);
            Assert.IsFalse(FindNode(root, "Voltage").HasSensorActions);
        }

        /// <summary>
        /// Verifies that a stale sensor retains its last valid value and exposes a localized indicator.
        /// </summary>
        [TestMethod]
        public void StaleSensorRetainsValueWithIndicator()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var hardware = new HardwareModel
            {
                HardwareID = "hardware/0",
                Name       = "Hardware",
                Sensors    =
                [
                    new SensorModel
                    {
                        SensorID                = "sensor/0",
                        Name                    = "Sensor",
                        Value                   = null,
                        LastValidValue          = 42.0,
                        IsStale                 = true,
                        StaleAfterMissingValues = 25,
                    },
                    new SensorModel { SensorID = "sensor/1", Name = "Never reported", Value = null },
                    new SensorModel { SensorID = "sensor/2", Name = "Retained"      , Value = null, LastValidValue = 21.0 },
                ],
            };

            // Act
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                hardware,
                new TestHardwareMonitorClient(),
                TemperatureUnit.Celsius);

            // Assert
            var stale = FindNode(root, "Sensor");

            Assert.AreEqual("42", stale.ValueText);

            Assert.IsTrue(stale.IsSensorStale);
            Assert.IsTrue(stale.StaleSensorToolTip.Contains("25", StringComparison.Ordinal));

            Assert.AreEqual("-", FindNode(root, "Never reported").ValueText);

            Assert.IsFalse(FindNode(root, "Never reported").IsSensorStale);

            Assert.AreEqual("21", FindNode(root, "Retained").ValueText);

            Assert.IsFalse(FindNode(root, "Retained").IsSensorStale);
        }

        /// <summary>
        /// Verifies that JSON-only imported hardware has no history graph.
        /// </summary>
        [TestMethod]
        public void ImportedHardwareWithoutDatabaseHasNoHistoryGraph()
        {
            // Arrange
            using var client = new ImportedHardwareMonitorClient(HardwareMonitorSnapshot.Empty, null);

            // Act
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                CreateCompleteHardware(),
                client,
                TemperatureUnit.Celsius);

            // Assert
            Assert.IsFalse(FindNode(root, "Voltage").CanShowSensorHistory);

            Assert.AreEqual("voltage", FindNode(root, "Voltage").SensorID);
        }

        /// <summary>
        /// Verifies temperature conversions and every byte display threshold.
        /// </summary>
        [TestMethod]
        public void ApplyTemperatureUnit_ConvertsAllSupportedSourceUnits()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                CreateCompleteHardware(),
                new TestHardwareMonitorClient(),
                TemperatureUnit.Fahrenheit);

            // Act and assert
            Assert.AreEqual("108.05 °F", FindNode(root, "Celsius").ValueText          );
            Assert.AreEqual("107.60 °F", FindNode(root, "Fahrenheit source").ValueText);
            Assert.AreEqual("80.33 °F" , FindNode(root, "Kelvin source").ValueText    );

            root.ApplyTemperatureUnit(TemperatureUnit.Kelvin);

            Assert.AreEqual("315.40 K", FindNode(root, "Celsius").ValueText          );
            Assert.AreEqual("315.15 K", FindNode(root, "Fahrenheit source").ValueText);
            Assert.AreEqual("300.00 K", FindNode(root, "Kelvin source").ValueText    );
        }

        /// <summary>
        /// Checks that refreshing hardware reuses nodes with stable IDs and drops nodes missing from the new snapshot.
        /// </summary>
        [TestMethod]
        public void UpdateHardware_SynchronizesChangedAndUnchangedTopology()
        {
            // Arrange
            var client          = new TestHardwareMonitorClient();
            var original        = CreateCompleteHardware();
            var root            = HardwareTreeNodeViewModel.CreateHardwareNode(original, client, TemperatureUnit.Celsius);
            var originalVoltage = FindNode(root, "Voltage");
            var originalChild   = FindNode(root, "Child device");

            // Act and assert
            Assert.IsFalse(root.UpdateHardware(original));

            Assert.ThrowsExactly<ArgumentNullException>(() => root.UpdateHardware(null));

            var sameTopology = CopyHardware(
                original,
                hardwareKind: HardwareKind.CPU,
                sensors: original.Sensors
                    .Select(sensor => sensor.SensorID == "voltage"
                        ? CopySensor(sensor, "Updated voltage", 2.5)
                        : sensor)
                    .ToArray(),
                subHardware: new[] { CopyHardware(original.SubHardware[0], "Updated child") });

            Assert.IsTrue(root.UpdateHardware(sameTopology));

            root.Refresh();

            Assert.AreEqual(HardwareKind.CPU, root.HardwareKind);

            Assert.AreSame(originalVoltage, FindNode(root, "Updated voltage"));
            Assert.AreSame(originalChild, FindNode(root, "Updated child"));

            Assert.AreEqual("2.500 V", originalVoltage.ValueText);

            var reduced = CopyHardware(
                sameTopology,
                information: Array.Empty<InformationModel>(),
                state: Array.Empty<HardwareStateModel>(),
                sensors: new[]
                {
                    new SensorModel
                    {
                        SensorID   = "new",
                        Name       = "Replacement sensor",
                        SensorKind = SensorKind.Load,
                        Value      = 75,
                        Unit       = "%",
                    },
                },
                controls: Array.Empty<ControlModel>(),
                subHardware: Array.Empty<HardwareModel>());

            root.UpdateHardware(reduced);
            root.Refresh();

            Assert.HasCount(1, root.Children);

            Assert.AreEqual("75 %", FindNode(root, "Replacement sensor").ValueText);

            var empty = CopyHardware(reduced, sensors: Array.Empty<SensorModel>());
            root.UpdateHardware(empty);
            root.Refresh();

            Assert.IsEmpty(root.Children);
        }

        /// <summary>
        /// Checks that a value-only update notifies the sensor value binding without changing the tree structure or metadata bindings.
        /// </summary>
        [TestMethod]
        public void UpdateHardware_ValueOnlyRefreshPreservesTreeAndMetadata()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var original = CreateCompleteHardware();
            var root     = HardwareTreeNodeViewModel.CreateHardwareNode(original, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);
            var sensor   = FindNode(root, "Voltage");
            var group    = root.Children.Single(node => node.Children.Contains(sensor));
            var notices  = new List<string>();
            int changes  = 0;

            group.IsExpanded = true;

            group.Children.CollectionChanged += (_, _) => ++changes;
            root .Children.CollectionChanged += (_, _) => ++changes;

            sensor.PropertyChanged           += (_, args) => notices.Add(args.PropertyName);

            var updated = CopyHardware(original, sensors: original.Sensors
                .Select(value => value.SensorID == sensor.SensorID ? CopySensor(value, value.Name, 2.5) : value)
                .ToArray());

            // Act
            root.UpdateHardware(updated);
            var structureChanged = root.RefreshTree();

            // Assert
            Assert.IsFalse(structureChanged);

            Assert.AreEqual(0, changes);

            Assert.IsTrue(group.IsExpanded);

            Assert.AreSame(sensor, FindNode(root, "Voltage"));

            Assert.AreEqual("2.500 V", sensor.ValueText);

            CollectionAssert.AreEqual(new[] { nameof(HardwareTreeNodeViewModel.ValueText) }, notices);
        }

        /// <summary>
        /// Verifies successful, rejected and exceptional fan-control command results.
        /// </summary>
        [TestMethod]
        public async Task FanControlCommandsHandleResultsFailuresAndPermissions()
        {
            // Arrange
            var client = new TestHardwareMonitorClient();
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                CreateCompleteHardware(),
                client,
                TemperatureUnit.Celsius);
            var control = FindNode(root, "Case fan");

            // Act and assert
            control.ManualDutyPercent = 150m;

            Assert.AreEqual(100m, control.ManualDutyPercent);

            await control.ApplyManualFanDutyCommand.ExecuteAsync(null);

            Assert.AreEqual(100, client.LastManualDutyPercent);

            Assert.IsTrue(control.Detail.Contains("100", StringComparison.Ordinal));

            client.ManualFanControl   = (_, _, _) => HardwareMonitorCommandResult.Failed("rejected");
            control.ManualDutyPercent = -1m;
            await control.ApplyManualFanDutyCommand.ExecuteAsync(null);

            Assert.AreEqual(0, client.LastManualDutyPercent);

            Assert.IsFalse(string.IsNullOrWhiteSpace(control.Detail));

            client.ManualFanControl   = (_, _, _) => throw new IOException("manual failed");
            control.ManualDutyPercent = 44.6m;
            await control.ApplyManualFanDutyCommand.ExecuteAsync(null);

            Assert.AreEqual(45, client.LastManualDutyPercent);

            Assert.IsTrue(control.Detail.Contains("manual failed", StringComparison.Ordinal));

            await control.RestoreAutomaticFanControlCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(control.Detail));

            client.AutomaticFanControl = (_, _) => HardwareMonitorCommandResult.Failed("rejected");
            await control.RestoreAutomaticFanControlCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(control.Detail));

            client.AutomaticFanControl = (_, _) => throw new IOException("automatic failed");
            await control.RestoreAutomaticFanControlCommand.ExecuteAsync(null);

            Assert.IsTrue(control.Detail.Contains("automatic failed", StringComparison.Ordinal));

            control.ManualDutyPercent = null;
            await control.ApplyManualFanDutyCommand.ExecuteAsync(null);

            var unauthorizedClient = new TestHardwareMonitorClient
            {
                Permissions = HardwareMonitorPermissions.ReadMonitoringData,
            };
            var unauthorizedRoot = HardwareTreeNodeViewModel.CreateHardwareNode(
                CreateCompleteHardware(),
                unauthorizedClient,
                TemperatureUnit.Celsius);
            var unauthorizedControl = FindNode(unauthorizedRoot, "Case fan");

            Assert.IsFalse(unauthorizedControl.SupportsManualDuty);
            Assert.IsFalse(unauthorizedControl.SupportsAutomaticMode);

            await unauthorizedControl.ApplyManualFanDutyCommand.ExecuteAsync(null);
            await unauthorizedControl.RestoreAutomaticFanControlCommand.ExecuteAsync(null);

            Assert.IsNull(unauthorizedClient.LastManualDutyPercent);
        }

        /// <summary>
        /// Verifies required factory input validation.
        /// </summary>
        [TestMethod]
        public void CreateHardwareNode_ValidatesArguments()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                HardwareTreeNodeViewModel.CreateHardwareNode(
                    null,
                    new TestHardwareMonitorClient(),
                    TemperatureUnit.Celsius));
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                HardwareTreeNodeViewModel.CreateHardwareNode(
                    new HardwareModel(),
                    null,
                    TemperatureUnit.Celsius));
        }

        /// <summary>
        /// Verifies that active warning directions reach ancestor hardware nodes.
        /// </summary>
        [TestMethod]
        public void SensorWarningDirectionsPropagateToHardwareAncestors()
        {
            // Arrange
            var hardware = new HardwareModel
            {
                HardwareID  = "root",
                Name        = "Root",
                SubHardware = new[]
                {
                    new HardwareModel
                    {
                        HardwareID = "child",
                        Name       = "Child",
                        Sensors    = new[]
                        {
                            new SensorModel
                            {
                                SensorID   = "temperature",
                                Name       = "Temperature",
                                SensorKind = SensorKind.Temperature,
                                Value      = 42,
                            },
                        },
                    },
                },
            };

            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);

            var sensor = FindNode(root, "Temperature");

            var rule = new SensorWarningRule
            {
                ID         = "rule",
                HardwareID = "child",
                SensorID   = "temperature",
                Comparison = SensorWarningComparison.Above,
                Threshold  = 40,
            };

            // Act
            root.ApplySensorWarningState(new[] { rule }, new HashSet<string> { rule.ID });

            var aboveAtRoot   = root  .HasActiveAboveSensorWarning;
            var aboveAtSensor = sensor.HasActiveAboveSensorWarning;
            var activeToolTip = sensor.SensorActionsToolTip;

            rule.Comparison = SensorWarningComparison.Below;
            root.ApplySensorWarningState(new[] { rule }, new HashSet<string> { rule.ID });

            var belowAtRoot     = root.HasActiveBelowSensorWarning;
            var anyActiveAtRoot = root.HasActiveSensorWarning;

            rule.IsEnabled = false;
            root.ApplySensorWarningState(new[] { rule }, new HashSet<string>());

            var disabledRuleConfigured = sensor.HasConfiguredSensorWarningRule;
            var disabledRuleEnabled    = sensor.HasEnabledSensorWarningRule;
            var disabledRuleToolTip    = sensor.SensorActionsToolTip;

            root.ApplySensorWarningState(Array.Empty<SensorWarningRule>(), new HashSet<string>());

            // Assert
            Assert.IsTrue(aboveAtRoot);
            Assert.IsTrue(aboveAtSensor);
            Assert.IsTrue(belowAtRoot);
            Assert.IsTrue(anyActiveAtRoot);

            Assert.Contains(LanguageResources.SensorWarningAboveStatus, activeToolTip);

            Assert.IsTrue(disabledRuleConfigured);
            Assert.IsFalse(disabledRuleEnabled);

            Assert.Contains(LanguageResources.SensorStatusWarningConfigured, disabledRuleToolTip);

            Assert.IsFalse(root.HasActiveAboveSensorWarning);
            Assert.IsFalse(root.HasActiveBelowSensorWarning);
            Assert.IsFalse(root.HasActiveSensorWarning);
            Assert.IsFalse(sensor.HasConfiguredSensorWarningRule);

            Assert.AreEqual(LanguageResources.SensorActionsHeader, sensor.SensorActionsToolTip);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a hardware model containing charge, degradation and load sensors.
        /// </summary>
        /// <param name="kind">The owning hardware category.</param>
        /// <param name="charge">The charge sensor reading, or <see langword="null"/>.</param>
        /// <param name="stale">The stale flag assigned to the charge sensor.</param>
        /// <param name="unit">The unit assigned to the charge sensor.</param>
        /// <param name="sensorKind">The kind assigned to the charge sensor.</param>
        /// <param name="chargeSuffix">The charge sensor ID suffix, or <see langword="null"/> to select it from the hardware kind.</param>
        /// <returns>The test hardware snapshot.</returns>
        private static HardwareModel CreateChargeHardware(
            HardwareKind kind,
            double? charge,
            bool stale = false,
            string unit = "%",
            SensorKind sensorKind = SensorKind.Level,
            string chargeSuffix = null)
        {
            const string HardwareID = "device/power";
            var suffix = chargeSuffix;

            if (suffix == null)
            {
                suffix = kind == HardwareKind.UPS ? "/Sensor/Level/ChargeLevel" : "/Sensor/ChargeLevel";
            }

            return new HardwareModel
            {
                HardwareID   = HardwareID,
                HardwareKind = kind,
                Name         = "Power device",
                Sensors      = new[]
                {
                    new SensorModel
                    {
                        SensorID       = HardwareID + suffix,
                        SensorKind     = sensorKind,
                        Name           = "Charge",
                        Value          = charge,
                        LastValidValue = 70.0,
                        IsStale        = stale,
                        Unit           = unit,
                    },
                    Sensor(HardwareID + "/Sensor/DegradationLevel", "Degradation", SensorKind.Level, 5.0, "%"),
                    Sensor(HardwareID + "/Sensor/Load", "Load", SensorKind.Load, 50.0, "%"),
                },
            };
        }

        /// <summary>
        /// Creates a drive snapshot with an invariant SMART code and optional explanation.
        /// </summary>
        /// <param name="hardwareID">The drive ID.</param>
        /// <param name="code">The SMART health code.</param>
        /// <param name="details">The SMART explanation.</param>
        /// <param name="usage">The optional reliability comparison state.</param>
        /// <param name="authenticity">The optional authenticity assessment state.</param>
        /// <returns>A test drive model.</returns>
        private static HardwareModel CreateDriveModel(string hardwareID, string code, string details = null, HardwareStateModel usage = null, HardwareStateModel authenticity = null)
        {
            var state = new List<HardwareStateModel>
            {
                new()
                {
                    StateID   = hardwareID + "/State/HealthStatus",
                    StateKind = HardwareStateKind.Enumeration,
                    Value     = "Service-localized text",
                    RawValue  = code,
                },
            };

            if (details != null)
            {
                state.Add(new HardwareStateModel
                {
                    StateID   = hardwareID + "/State/HealthDetails",
                    StateKind = HardwareStateKind.Text,
                    Value     = details,
                });
            }

            if (usage != null)
            {
                state.Add(usage);
            }

            if (authenticity != null)
            {
                state.Add(authenticity);
            }

            return new HardwareModel
            {
                HardwareID   = hardwareID,
                HardwareKind = HardwareKind.Storage,
                State        = state,
                Sensors      = [new SensorModel { SensorID = "temperature", SensorKind = SensorKind.Temperature }],
            };
        }

        /// <summary>
        /// Finds a descendant using its display name.
        /// </summary>
        /// <param name="root">The root node to search.</param>
        /// <param name="name">The required display name.</param>
        /// <returns>The matching node.</returns>
        private static HardwareTreeNodeViewModel FindNode(HardwareTreeNodeViewModel root, string name)
        {
            if (string.Equals(root.Name, name, StringComparison.Ordinal))
            {
                return root;
            }

            foreach (var child in root.Children)
            {
                try
                {
                    return FindNode(child, name);
                }
                catch (AssertFailedException)
                {
                }
            }

            throw new AssertFailedException($"The hardware node '{name}' was not found.");
        }

        /// <summary>
        /// Creates a representative model containing every supported child category and display conversion.
        /// </summary>
        /// <returns>The populated hardware model.</returns>
        private static HardwareModel CreateCompleteHardware()
        {
            return new HardwareModel
            {
                HardwareID   = "SMBIOS/main",
                Name         = "Mainboard",
                HardwareKind = HardwareKind.SuperIO,
                Manufacturer = "Vendor",
                Model        = "Model",
                Information = new[]
                {
                    new InformationModel
                    {
                        InformationID   = "product",
                        Name            = "Product",
                        Category        = "Identity",
                        InformationKind = HardwareInformationKind.Text,
                        Value           = "Visible value",
                        RawValue        = "Ignored raw value",
                        Children        = new InformationModel[]
                        {
                            new()
                            {
                                InformationID   = "raw-property",
                                Name            = "Raw property",
                                InformationKind = HardwareInformationKind.Text,
                                RawValue        = "Raw child",
                            },
                            null,
                            new()
                            {
                                InformationID   = "missing-property",
                                Name            = "Missing property",
                                InformationKind = HardwareInformationKind.Text,
                            },
                        },
                    },
                    new InformationModel
                    {
                        InformationID   = "revision",
                        Name            = "Revision",
                        Category        = "Firmware",
                        InformationKind = HardwareInformationKind.Version,
                        Value           = "1.0",
                    },
                },
                State = new[]
                {
                    new HardwareStateModel
                    {
                        StateID   = "ready",
                        Name      = "Ready",
                        StateKind = HardwareStateKind.Boolean,
                        Value     = "True",
                        Children = new HardwareStateModel[]
                        {
                            new()
                            {
                                StateID   = "raw-state",
                                Name      = "Raw state property",
                                StateKind = HardwareStateKind.Text,
                                RawValue  = "Raw state",
                            },
                            null,
                            new()
                            {
                                StateID   = "missing-state",
                                Name      = "Missing state property",
                                StateKind = HardwareStateKind.Text,
                            },
                        },
                    },
                },
                Sensors = new[]
                {
                    Sensor("voltage", "Voltage", SensorKind.Voltage, 1.23456, "V"),
                    Sensor("temp-c", "Celsius", SensorKind.Temperature, 42.25, "°C"),
                    Sensor("temp-f", "Fahrenheit source", SensorKind.Temperature, 107.6, "°F"),
                    Sensor("temp-k", "Kelvin source", SensorKind.Temperature, 300, "K"),
                    Sensor("temp-x", "Unknown temperature unit", SensorKind.Temperature, 10, "xyz"),
                    Sensor("clock", "Clock", SensorKind.Clock, 2_500_000, "Hz"),
                    Sensor("bytes", "Bytes", SensorKind.Data, 999, "B"),
                    Sensor("kilobytes", "Kilobytes", SensorKind.Data, 1_500, "B"),
                    Sensor("megabytes", "Megabytes", SensorKind.Data, 2_000_000, "B"),
                    Sensor("gigabytes", "Gigabytes", SensorKind.Capacity, -3_000_000_000, "B"),
                    Sensor("terabytes", "Terabytes", SensorKind.Capacity, 4_000_000_000_000, "B"),
                    Sensor("unavailable", "Unavailable", SensorKind.Fan, null, "RPM"),
                },
                Controls = new[]
                {
                    new ControlModel
                    {
                        ControlID           = "fan-1",
                        Name                = "Case fan",
                        IsFanControl        = true,
                        CanSetManualDuty    = true,
                        CanSetAutomaticMode = true,
                        CurrentDutyPercent  = 37.4,
                        CurrentMode         = FanControlMode.ManualDuty,
                        WriteSafetyNote     = "Experimental control",
                    },
                    new ControlModel
                    {
                        ControlID    = "not-a-fan",
                        Name         = "Other control",
                        IsFanControl = false,
                    },
                },
                SubHardware = new[]
                {
                    new HardwareModel
                    {
                        HardwareID   = "storage/child",
                        Name         = "Child device",
                        HardwareKind = HardwareKind.Storage,
                    },
                },
            };
        }

        /// <summary>
        /// Creates a sensor with concise test data.
        /// </summary>
        private static SensorModel Sensor(string id, string name, SensorKind kind, double? value, string unit)
        {
            return new SensorModel
            {
                SensorID   = id,
                Name       = name,
                SensorKind = kind,
                Value      = value,
                Unit       = unit,
            };
        }

        /// <summary>
        /// Copies a sensor with replacement telemetry fields.
        /// </summary>
        private static SensorModel CopySensor(SensorModel source, string name, double? value)
        {
            return new SensorModel
            {
                SensorID   = source.SensorID,
                Name       = name,
                SensorKind = source.SensorKind,
                Value      = value,
                Unit       = source.Unit,
            };
        }

        /// <summary>
        /// Copies a hardware model and optionally replaces selected collections or identity fields.
        /// </summary>
        private static HardwareModel CopyHardware(
            HardwareModel source,
            string name = null,
            HardwareKind? hardwareKind = null,
            IReadOnlyList<InformationModel> information = null,
            IReadOnlyList<HardwareStateModel> state = null,
            IReadOnlyList<SensorModel> sensors = null,
            IReadOnlyList<ControlModel> controls = null,
            IReadOnlyList<HardwareModel> subHardware = null)
        {
            return new HardwareModel
            {
                HardwareID   = source.HardwareID,
                Name         = name ?? source.Name,
                HardwareKind = hardwareKind ?? source.HardwareKind,
                Manufacturer = source.Manufacturer,
                Model        = source.Model,
                SerialNumber = source.SerialNumber,
                Information  = information ?? source.Information,
                State        = state ?? source.State,
                Sensors      = sensors ?? source.Sensors,
                Controls     = controls ?? source.Controls,
                SubHardware  = subHardware ?? source.SubHardware,
            };
        }

        #endregion
    }
}
