// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the history source, range, and lifecycle state exposed to the window.
    /// </summary>
    [TestClass]
    public sealed class SensorHistoryWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that an imported SQLite database supplies the selected sensor histories when the view model starts.
        /// </summary>
        [TestMethod]
        public async Task SQLiteImportExposesMultipleRecordedSensorHistories()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-HistoryView-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            var path = Path.Combine(directory, "history.db");
            var timestamp = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

            var hardware = new HardwareModel
            {
                HardwareID   = "device",
                Name         = "Device",
                HardwareKind = HardwareKind.CPU,
                Sensors      =
                [
                    new SensorModel { SensorID = "temperature", Name = "Temperature" },
                    new SensorModel { SensorID = "power"      , Name = "Power"       },
                ],
            };

            try
            {
                await SensorHistoryDatabase.ExportAsync(
                    path,
                    new SensorHistoryDatabaseMetadata
                    {
                        SourceDisplayName = "Recorded system",
                        Snapshot          = new HardwareMonitorSnapshot
                        {
                            TimestampUtc = timestamp,
                            Hardware     = [hardware],
                        },
                    },
                    [
                        new SensorHistorySeries
                        {
                            HardwareID = "device",
                            SensorID   = "temperature",
                            Samples    = [new SensorHistoryPoint { TimestampUtc = timestamp, Value = 42.5 }],
                        },
                        new SensorHistorySeries
                        {
                            HardwareID = "device",
                            SensorID   = "power",
                            Samples    = [new SensorHistoryPoint { TimestampUtc = timestamp, Value = 75.0 }],
                        },
                    ],
                    CancellationToken.None);

                var database = SensorHistoryDatabase.Open(path);

                using var client = new ImportedHardwareMonitorClient(database.Metadata.Snapshot, "Test OS", database);

                using var session = new HardwareMonitorSessionViewModel(
                    new HardwareMonitorConnectionProfile(),
                    client,
                    new HardwareMonitorSettings(),
                    HardwareMonitorSessionKind.Imported,
                    new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                    new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

                // Act
                await session.StartAsync();

                var root = HardwareTreeNodeViewModel.CreateHardwareNode(database.Metadata.Snapshot.Hardware[0], client, TemperatureUnit.Celsius);
                var sensor = root.Children.SelectMany(group => group.Children).Single(node => node.SensorID == "temperature");

                session.Hardware.Add(root);

                using var viewModel = new SensorHistoryWindowViewModel(session, sensor);

                var points = await session.GetRecordedSensorHistoryAsync(
                    "device", "temperature", timestamp.AddMinutes(-1), timestamp.AddMinutes(1), 16, CancellationToken.None);

                bool statusChangedBeforeStart = false;

                PropertyChangedEventHandler trackStatus = (_, args) =>
                {
                    if (args.PropertyName == nameof(SensorHistoryWindowViewModel.StatusText))
                    {
                        statusChangedBeforeStart = true;
                    }
                };

                viewModel.PropertyChanged += trackStatus;

                var powerSeries = viewModel.AvailableSensors.Single(series => series.Sensor.SensorID == "power");
                powerSeries.IsSelected = true;

                viewModel.PropertyChanged -= trackStatus;

                viewModel.SensorFilter = "Power";

                var directMatches = viewModel.DirectSensorMatches.ToArray();
                var similarMatches = viewModel.SimilarSensorMatches.ToArray();

                viewModel.SensorFilter = "Powar";

                var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                viewModel.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(SensorHistoryWindowViewModel.SelectedSensors)
                     && viewModel.SelectedSensors.All(series => series.RecordedSamples.Count > 0))
                    {
                        loaded.TrySetResult(true);
                    }
                };

                viewModel.Start();
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(2));

                // Assert
                Assert.IsFalse(statusChangedBeforeStart);
                Assert.IsTrue(session.CanReadRecordedHistory);
                Assert.IsTrue(sensor.CanShowSensorHistory);
                Assert.IsTrue(viewModel.IsRecordedHistorySelected);

                Assert.HasCount(2, viewModel.AvailableSensors);
                Assert.HasCount(2, viewModel.SelectedSensors);
                Assert.HasCount(1, directMatches);

                Assert.AreSame(powerSeries, directMatches[0]);

                Assert.IsEmpty(similarMatches);
                Assert.IsEmpty(viewModel.DirectSensorMatches);

                Assert.HasCount(1, viewModel.SimilarSensorMatches);

                Assert.AreSame(powerSeries, viewModel.SimilarSensorMatches[0]);

                Assert.IsTrue(powerSeries.IsSimilarMatch);
                Assert.IsFalse(viewModel.HasNoSensorMatches);

                Assert.AreEqual(42.5, viewModel.SelectedSensors.Single(series => series.Sensor.SensorID == "temperature").RecordedSamples.Single().Value);
                Assert.AreEqual(75.0, powerSeries.RecordedSamples.Single().Value);

                Assert.AreEqual(timestamp, session.RecordedHistoryEndUtc);
                Assert.AreEqual(42.5, database.Metadata.Snapshot.Hardware[0].Sensors[0].Value);
                Assert.AreEqual(42.5, points.Single().Value);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that a history view keeps its initial selection when a deferred live tree becomes available.
        /// </summary>
        [TestMethod]
        public async Task HistorySelectionFollowsDeferredHardwareTree()
        {
            // Arrange
            var hardware = new HardwareModel
            {
                HardwareID   = "cpu",
                HardwareKind = HardwareKind.CPU,
                Name         = "Test CPU",
                Sensors      =
                [
                    new SensorModel { SensorID = "temperature", Name = "Temperature", SensorKind = SensorKind.Temperature, Value = 40 },
                    new SensorModel { SensorID = "power", Name = "Power", SensorKind = SensorKind.Power, Value = 90 },
                ],
            };

            var client = new TestHardwareMonitorClient
            {
                CurrentSnapshot = new HardwareMonitorSnapshot { Hardware = [hardware] },
            };

            var profile = new HardwareMonitorConnectionProfile
            {
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = TimeSpan.FromMinutes(1) },
            };

            using var session = new HardwareMonitorSessionViewModel(
                profile,
                client,
                new HardwareMonitorSettings { InactiveTabUpdateIntervalMultiplier = 5 },
                HardwareMonitorSessionKind.Live,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));
            await session.StartAsync();

            var unrelatedTree = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, client, TemperatureUnit.Celsius);
            var initialNode = unrelatedTree.Children.SelectMany(group => group.Children).Single(node => node.SensorID == "temperature");
            using var viewModel = new SensorHistoryWindowViewModel(session, initialNode);

            // Act
            var initialSeries = viewModel.SelectedSensors.Single();
            var inactiveInterval = client.UpdateInterval;

            viewModel.Start();
            var viewingInterval = client.UpdateInterval;

            session.ApplyPendingHardwareTree();
            viewModel.Refresh();

            var selected = viewModel.SelectedSensors.Single();
            var displayedSensors = viewModel.AvailableSensors.ToArray();

            viewModel.Dispose();
            var intervalAfterClosing = client.UpdateInterval;

            // Assert
            Assert.AreSame(initialNode, initialSeries.Sensor);
            Assert.AreNotSame(initialNode, selected.Sensor);
            Assert.AreEqual(initialNode.SensorID, selected.Sensor.SensorID);
            StringAssert.StartsWith(selected.DisplayName, "Test CPU /");
            Assert.HasCount(2, displayedSensors);
            Assert.IsFalse(viewModel.IsRecordedHistorySelected);
            Assert.AreEqual(TimeSpan.FromMinutes(5), inactiveInterval);
            Assert.AreEqual(TimeSpan.FromMinutes(1), viewingInterval);
            Assert.AreEqual(inactiveInterval, intervalAfterClosing);
        }

        /// <summary>
        /// Verifies that constructor arguments are required.
        /// </summary>
        [TestMethod]
        public void ConstructorRequiresSessionAndSensor()
        {
            // Arrange
            HardwareMonitorSessionViewModel session = null;
            HardwareTreeNodeViewModel       sensor  = null;

            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() => new SensorHistoryWindowViewModel(session, sensor));
        }

        #endregion
    }
}
