// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Net;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies the behavior of hardware monitor settings file store.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorSettingsFileStoreTests
    {
        #region Public

        /// <summary>
        /// Verifies that favorite identities and labels survive settings serialization.
        /// </summary>
        [TestMethod]
        public void FavoriteSensorsRoundTrip()
        {
            // Arrange
            var reference = new FavoriteSensorReference
            {
                ConnectionID   = "remote",
                HardwareID     = "device",
                SensorID       = "sensor",
                ConnectionName = "Server",
                HardwareName   = "Device",
                HardwareKind   = HardwareKind.Storage,
                SensorName     = "Temperature",
                Alias          = "Disk temperature",
            };

            var settings = new HardwareMonitorSettings { FavoriteSensors = [reference] };

            // Act
            var loaded = JsonSerializer.Deserialize<HardwareMonitorSettings>(JsonSerializer.Serialize(settings));

            // Assert
            Assert.HasCount(1, loaded.FavoriteSensors);

            Assert.AreEqual(reference.ConnectionID  , loaded.FavoriteSensors[0].ConnectionID  );
            Assert.AreEqual(reference.HardwareID    , loaded.FavoriteSensors[0].HardwareID    );
            Assert.AreEqual(reference.SensorID      , loaded.FavoriteSensors[0].SensorID      );
            Assert.AreEqual(reference.ConnectionName, loaded.FavoriteSensors[0].ConnectionName);
            Assert.AreEqual(reference.HardwareName  , loaded.FavoriteSensors[0].HardwareName  );
            Assert.AreEqual(reference.HardwareKind  , loaded.FavoriteSensors[0].HardwareKind  );
            Assert.AreEqual(reference.SensorName    , loaded.FavoriteSensors[0].SensorName    );
            Assert.AreEqual(reference.Alias         , loaded.FavoriteSensors[0].Alias         );
        }

        /// <summary>
        /// Verifies the tray defaults and the persistence of all tray preferences.
        /// </summary>
        [TestMethod]
        public void TrayPreferencesRoundTrip()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));
            var path      = Path.Combine(directory, "settings.json");
            var store     = new HardwareMonitorSettingsFileStore(path);
            var settings  = new HardwareMonitorSettings();

            Assert.IsTrue(settings.EnableTrayIcon);
            Assert.IsTrue(settings.CloseTrayOnServiceShutdown);
            Assert.IsFalse(settings.StartTrayAtLogin);
            Assert.IsTrue(JsonSerializer.Deserialize<HardwareMonitorSettings>("{}").CloseTrayOnServiceShutdown);

            // Act and assert
            try
            {
                settings.EnableTrayIcon             = false;
                settings.CloseTrayOnServiceShutdown = false;
                settings.StartTrayAtLogin           = true;

                store.Save(settings);

                var loaded = store.LoadOrCreate();

                Assert.IsFalse(loaded.EnableTrayIcon);
                Assert.IsFalse(loaded.CloseTrayOnServiceShutdown);
                Assert.IsTrue(loaded.StartTrayAtLogin);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that connection subscriptions are stored per profile.
        /// </summary>
        [TestMethod]
        public void ConnectionSubscriptionsAreStoredPerProfile()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));

            // Act
            var path = Path.Combine(directory, "settings.json");

            // Assert
            try
            {
                var settings = new HardwareMonitorSettings
                {
                    ConnectionProfiles =
                    [
                        new HardwareMonitorConnectionProfile
                        {
                            Name = "First",
                            SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                            {
                                UpdateInterval       = TimeSpan.FromMilliseconds(500),
                                IncludeHiddenSensors = true,
                            },
                        },
                        new HardwareMonitorConnectionProfile
                        {
                            Name = "Second",
                            SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                            {
                                UpdateInterval       = TimeSpan.FromSeconds(2),
                                RediscoveryInterval  = TimeSpan.FromSeconds(8),
                                IncludeHiddenSensors = false,
                            },
                        },
                    ],
                };

                settings.SelectedConnectionProfileID = settings.ConnectionProfiles[0].ID;

                var store = new HardwareMonitorSettingsFileStore(path);

                store.Save(settings);

                var loaded = store.LoadOrCreate();

                Assert.AreEqual(
                    TimeSpan.FromMilliseconds(500),
                    loaded.ConnectionProfiles[0].SubscriptionOptions.UpdateInterval);

                Assert.IsTrue(loaded.ConnectionProfiles[0].SubscriptionOptions.IncludeHiddenSensors);

                Assert.AreEqual(
                    TimeSpan.FromSeconds(8),
                    loaded.ConnectionProfiles[1].SubscriptionOptions.RediscoveryInterval);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that the selected temperature unit is persisted by name.
        /// </summary>
        [TestMethod]
        public void TemperatureUnitIsPersisted()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));
            var path      = Path.Combine(directory, "settings.json");
            var store     = new HardwareMonitorSettingsFileStore(path);
            var settings  = new HardwareMonitorSettings
            {
                TemperatureUnit = TemperatureUnit.Fahrenheit,
            };

            // Act
            try
            {
                store.Save(settings);

                using var document = JsonDocument.Parse(File.ReadAllText(path));

                var loaded = store.LoadOrCreate();

                // Assert
                Assert.AreEqual("Fahrenheit"              , document.RootElement.GetProperty(nameof(HardwareMonitorSettings.TemperatureUnit)).GetString());
                Assert.AreEqual(TemperatureUnit.Fahrenheit, loaded.TemperatureUnit                                                                       );
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that the local display order is saved by category name and repaired on load.
        /// </summary>
        [TestMethod]
        public void HardwareDisplayOrderIsPersistedAndNormalized()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));
            var path = Path.Combine(directory, "settings.json");

            var store = new HardwareMonitorSettingsFileStore(path);

            var settings = new HardwareMonitorSettings
            {
                HardwareDisplayOrder =
                [
                    HardwareKind.Storage,
                    HardwareKind.Unknown,
                    HardwareKind.Storage,
                    HardwareKind.CPU,
                ],
            };

            try
            {
                // Act
                store.Save(settings);

                using var document = JsonDocument.Parse(File.ReadAllText(path));
                var loaded = store.LoadOrCreate();

                // Assert
                Assert.AreEqual(
                    "Storage",
                    document.RootElement.GetProperty(nameof(HardwareMonitorSettings.HardwareDisplayOrder))[0].GetString());
                Assert.AreEqual(HardwareKind.Storage, loaded.HardwareDisplayOrder[0]);
                Assert.AreEqual(HardwareKind.CPU, loaded.HardwareDisplayOrder[1]);

                Assert.HasCount(HardwareKindDisplayOrder.Default.Count, loaded.HardwareDisplayOrder);

                CollectionAssert.AreEquivalent(HardwareKindDisplayOrder.Default.ToArray(), loaded.HardwareDisplayOrder);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies preservation of an intentionally empty connection list.
        /// </summary>
        [TestMethod]
        public void EmptyConnectionListIsPersisted()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));
            var path      = Path.Combine(directory, "settings.json");
            var store     = new HardwareMonitorSettingsFileStore(path);
            var settings  = new HardwareMonitorSettings
            {
                InitialSetupCompleted = true,
            };

            // Act
            try
            {
                store.Save(settings);

                var loaded = store.LoadOrCreate();

                // Assert
                Assert.IsEmpty(loaded.ConnectionProfiles);

                Assert.AreEqual(string.Empty, loaded.SelectedConnectionProfileID);

                Assert.IsTrue(loaded.InitialSetupCompleted);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies missing and malformed settings files are replaced with valid defaults.
        /// </summary>
        [TestMethod]
        public void MissingAndMalformedFilesAreRecreated()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));
            var path      = Path.Combine(directory, "settings.json");
            var store     = new HardwareMonitorSettingsFileStore(path);

            // Act and assert
            try
            {
                var created = store.LoadOrCreate();

                Assert.IsNotNull(created);

                Assert.IsTrue(File.Exists(path));

                File.WriteAllText(path, "not valid JSON");

                var repaired = store.LoadOrCreate();

                Assert.IsNotNull(repaired);

                using var document = JsonDocument.Parse(File.ReadAllText(path));

                Assert.AreEqual(JsonValueKind.Object, document.RootElement.ValueKind);

                store.Save(null);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies invalid persisted values and connection profiles are normalized in one pass.
        /// </summary>
        [TestMethod]
        public void InvalidPersistedSettingsAreNormalized()
        {
            // Arrange
            var directory   = Path.Combine(Path.GetTempPath(), "hardware-monitor-settings-tests", Guid.NewGuid().ToString("N"));
            var path        = Path.Combine(directory, "settings.json");
            var store       = new HardwareMonitorSettingsFileStore(path);
            var duplicateID = "duplicate";
            var settings = new HardwareMonitorSettings
            {
                ConnectionProfiles = new List<HardwareMonitorConnectionProfile>
                {
                    null,
                    new()
                    {
                        ID   = duplicateID,
                        Name = string.Empty,
                        ConnectionOptions = new HardwareMonitorConnectionOptions
                        {
                            Host = IPAddress.Loopback.ToString(),
                        },
                    },
                    new()
                    {
                        ID   = duplicateID,
                        Name = string.Empty,
                        ConnectionOptions = new HardwareMonitorConnectionOptions
                        {
                            Host = "remote.example",
                        },
                    },
                },
                SelectedConnectionProfileID         = "missing",
                InactiveTabUpdateIntervalMultiplier = 0,
                PingCycleInterval                   = 0,
                TemperatureUnit                     = (TemperatureUnit)999,
            };

            // Act and assert
            try
            {
                store.Save(settings);

                var loaded = store.LoadOrCreate();

                Assert.HasCount(2, loaded.ConnectionProfiles);

                Assert.AreNotEqual(loaded.ConnectionProfiles[0].ID, loaded.ConnectionProfiles[1].ID);

                Assert.IsFalse(string.IsNullOrWhiteSpace(loaded.ConnectionProfiles[0].Name));

                Assert.AreEqual("remote.example"               , loaded.ConnectionProfiles[1].Name );
                Assert.AreEqual(loaded.ConnectionProfiles[0].ID, loaded.SelectedConnectionProfileID);
                Assert.AreEqual(
                    HardwareMonitorSettings.DefaultInactiveTabUpdateIntervalMultiplier,
                    loaded.InactiveTabUpdateIntervalMultiplier);
                Assert.AreEqual(HardwareMonitorSettings.DefaultPingCycleInterval, loaded.PingCycleInterval);
                Assert.AreEqual(TemperatureUnit.Celsius                         , loaded.TemperatureUnit  );

                loaded.InactiveTabUpdateIntervalMultiplier = 1_000;
                loaded.PingCycleInterval                   = HardwareMonitorSettings.MaximumPingCycleInterval + 1;
                store.Save(loaded);

                var clamped = store.LoadOrCreate();

                Assert.AreEqual(
                    HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier,
                    clamped.InactiveTabUpdateIntervalMultiplier);
                Assert.AreEqual(HardwareMonitorSettings.DefaultPingCycleInterval, clamped.PingCycleInterval);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies an invalid constructor path is rejected.
        /// </summary>
        [TestMethod]
        public void Constructor_RejectsBlankPath()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => new HardwareMonitorSettingsFileStore(" "));
        }

        #endregion
    }
}
