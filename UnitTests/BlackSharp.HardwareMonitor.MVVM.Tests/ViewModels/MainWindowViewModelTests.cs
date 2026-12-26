// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.MVVM.Events;
using BlackSharp.MVVM.Theming;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the behavior of main window view model.
    /// </summary>
    [TestClass]
    public sealed class MainWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Checks that sensor recording continues for its source tab when another tab is selected.
        /// Only readings captured during the recording are saved. The source tab's status bar reports the saved location.
        /// </summary>
        [TestMethod]
        public async Task SensorRecordingContinuesOnItsSourceTab()
        {
            // Arrange
            var scheduler = new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;

            // Act and assert
            // Keep the test and the session's asynchronous updates on the same serial scheduler.
            await Task.Factory.StartNew(VerifyRecordingOnInactiveTabAsync, CancellationToken.None,
                TaskCreationOptions.None, scheduler).Unwrap();
        }

        /// <summary>
        /// Verifies that imported drives show their own SMART status on top-level rows.
        /// </summary>
        [TestMethod]
        public async Task ImportedSnapshotShowsSMARTStatusOnEachDriveRow()
        {
            // Arrange
            var services = new TestServices();
            var settings = new HardwareMonitorSettings { InitialSetupCompleted = true };

            var capture  = new HardwareMonitorDataFile
            {
                CaptureID   = Guid.NewGuid().ToString("D"),
                CapturedUtc = DateTime.UtcNow,
                ReportHash  = new string('A', HardwareMonitorDataFileSerializer.ReportHashHexLength),
                Snapshot    = new HardwareMonitorSnapshot
                {
                    Hardware =
                    [
                        new HardwareModel
                        {
                            HardwareID   = "Storage/Nvme/123",
                            HardwareKind = HardwareKind.Storage,
                            State        =
                            [
                                new HardwareStateModel
                                {
                                    StateID   = "Storage/Nvme/123/State/HealthStatus",
                                    StateKind = HardwareStateKind.Enumeration,
                                    RawValue  = "Caution",
                                },
                            ],
                        },
                        new HardwareModel
                        {
                            HardwareID   = "Storage/Nvme/789",
                            HardwareKind = HardwareKind.Storage,
                            State        =
                            [
                                new HardwareStateModel
                                {
                                    StateID   = "Storage/Nvme/789/State/HealthStatus",
                                    StateKind = HardwareStateKind.Enumeration,
                                    RawValue  = "Good",
                                },
                            ],
                        },
                        new HardwareModel
                        {
                            HardwareID   = "Storage/Pool/456",
                            HardwareKind = HardwareKind.Storage,
                        },
                    ],
                },
            };

            using var viewModel = new MainWindowViewModel(
                null, services, services, services, services, settings, services, services, services);

            // Act
            viewModel.AddImportedHardwareData(capture, "capture.json");
            await viewModel.StartAsync();

            // Assert
            var roots = viewModel.SelectedSession.Hardware;

            Assert.HasCount(3, roots);

            Assert.IsTrue (roots.Single(node => node.HardwareID == "Storage/Nvme/123").IsDriveHealthWarning);
            Assert.IsTrue (roots.Single(node => node.HardwareID == "Storage/Nvme/789").IsDriveHealthGood);
            Assert.IsFalse(roots.Single(node => node.HardwareID == "Storage/Pool/456").HasDriveHealthStatus);
        }

        /// <summary>
        /// Checks that a favorite opens its connection and selects its sensor below expanded ancestors.
        /// </summary>
        [TestMethod]
        public async Task NavigatingToFavoriteSelectsSensorInItsConnection()
        {
            // Arrange
            var settings = CreateFastSettings();

            var profile  = new HardwareMonitorConnectionProfile
            {
                Name                = "Second system",
                ConnectionOptions   = new HardwareMonitorConnectionOptions { Host = "remote.example" },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = TimeSpan.FromMinutes(1) },
            };

            settings.ConnectionProfiles.Add(profile);

            settings.FavoriteSensors.Add(new FavoriteSensorReference
            {
                ConnectionID = profile.ID,
                HardwareID   = "nested",
                SensorID     = "reading",
            });

            var first    = new RecoveringHardwareMonitorClient(false, false) { Hardware = CreateFavoriteSensorHardware(30) };
            var second   = new RecoveringHardwareMonitorClient(false, false) { Hardware = CreateFavoriteSensorHardware(45) };
            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                first, services, services, services, services, settings, services, services, services,
                new RecordingClientFactory(second));

            await viewModel.StartAsync();
            viewModel.Favorites.ShowFavoritesCommand.Execute(null);

            var source = viewModel.Sessions.Single(session => session.ID == profile.ID);
            var row    = viewModel.Favorites.Rows.Single();

            HardwareTreeNodeViewModel requested = null;
            viewModel.Search.NavigationRequested += (_, node) => requested = node;

            // Act
            viewModel.NavigateToFavoriteCommand.Execute(row);

            // Assert
            var root   = source.Hardware.Single();
            var nested = root.Children.Single();
            var group  = nested.Children.Single();
            var sensor = group.Children.Single();

            Assert.AreSame(source, viewModel.SelectedSession);

            Assert.IsFalse(viewModel.Favorites.IsVisible);
            Assert.IsTrue(root.IsExpanded);
            Assert.IsTrue(nested.IsExpanded);
            Assert.IsTrue(group.IsExpanded);

            Assert.AreSame(sensor, viewModel.Search.SelectedNode);
            Assert.AreSame(sensor, requested);
        }

        /// <summary>
        /// Verifies that favorite sensors retain their source, readings and marker across connection changes.
        /// </summary>
        [TestMethod]
        public async Task FavoritesCombineLiveConnectionsAndRetainDisconnectedRows()
        {
            // Arrange
            var settings      = CreateFastSettings();
            var localProfile  = settings.ConnectionProfiles[0];

            var remoteProfile = new HardwareMonitorConnectionProfile
            {
                Name                = "Remote",
                ConnectionOptions   = new HardwareMonitorConnectionOptions { Host = "remote.example" },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = TimeSpan.FromMinutes(1) },
            };

            localProfile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = TimeSpan.FromMinutes(1) };

            settings.ConnectionProfiles.Add(remoteProfile);
            settings.SelectedConnectionProfileID = localProfile.ID;
            settings.FavoriteSensors.Add(new FavoriteSensorReference
            {
                ConnectionID = remoteProfile.ID,
                HardwareID   = "nested",
                SensorID     = "reading",
            });

            var local = new RecoveringHardwareMonitorClient(false, false)
            {
                Hardware = CreateFavoriteSensorHardware(30),
            };

            var remote = new RecoveringHardwareMonitorClient(false, false)
            {
                Hardware = CreateFavoriteSensorHardware(45),
            };

            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                local, services, services, services, services, settings, services, services, services,
                clientFactory: new RecordingClientFactory(remote),
                sensorHistoryDialogService: services);

            await viewModel.StartAsync();

            var localSession     = viewModel.SelectedSession;
            var remoteSession    = viewModel.Sessions[1];
            var localNode        = localSession.Hardware[0].FindSensorNode("nested", "reading");
            var remoteInterval   = remote.UpdateInterval;
            var initialSaveCount = services.SettingsSaveCount;

            // Act
            // Toggle the same sensor an even number of times to restore the saved selection.
            for (int index = 0; index < 500; ++index)
            {
                viewModel.Favorites.ToggleSensorCommand.Execute(localNode);
            }

            viewModel.FlushFavoriteSettings();

            // Assert
            Assert.AreEqual(initialSaveCount, services.SettingsSaveCount);

            Assert.IsFalse(localNode.IsFavoriteSensor);

            // Act
            viewModel.Favorites.ToggleSensorCommand .Execute(localNode);
            viewModel.Favorites.ShowFavoritesCommand.Execute(null);

            var remoteRow = viewModel.Favorites.Rows[0];
            var localRow  = viewModel.Favorites.Rows[1];

            localRow.ResetAliasDraft();
            localRow.AliasDraft = " Discarded ";

            // Assert
            Assert.AreEqual("Temperature", localRow.DisplayName);
            Assert.AreEqual(string.Empty, settings.FavoriteSensors[1].Alias);
            Assert.AreEqual(initialSaveCount, services.SettingsSaveCount);

            // Act
            localRow.ResetAliasDraft();

            // Assert
            Assert.AreEqual(string.Empty, localRow.AliasDraft);

            // Act
            localRow.AliasDraft = " My sensor ";
            localRow.ConfirmAliasCommand.Execute(null);

            // Assert
            Assert.AreSame(localSession, viewModel.SelectedSession);

            Assert.IsTrue(viewModel.Favorites.IsVisible);

            Assert.HasCount(2, settings.FavoriteSensors);

            Assert.IsTrue(localNode.IsFavoriteSensor);

            Assert.IsEmpty(remoteSession.Hardware);

            Assert.AreEqual(remoteInterval, remote.UpdateInterval);
            Assert.AreEqual("Remote", remoteRow.ConnectionName);
            Assert.AreEqual("Nested device", remoteRow.HardwareName);
            Assert.AreEqual($"{45.0:0.00} {HardwareMonitorUnits.Celsius}", remoteRow.ValueText);

            Assert.IsNotEmpty(remoteRow.HistorySamples);

            Assert.AreEqual("My sensor", localRow.DisplayName);
            Assert.AreEqual("My sensor", settings.FavoriteSensors[1].Alias);
            Assert.AreEqual(initialSaveCount, services.SettingsSaveCount);

            // Act
            viewModel.FlushFavoriteSettings();
            viewModel.FlushFavoriteSettings();
            viewModel.Favorites.OpenHistoryCommand.Execute(remoteRow);

            // Assert
            Assert.AreEqual(initialSaveCount + 1, services.SettingsSaveCount);

            Assert.AreSame(localSession, viewModel.SelectedSession);
            Assert.AreSame(remoteSession, services.LastSensorHistorySession);
            Assert.AreSame(remoteSession.Hardware[0].FindSensorNode("nested", "reading"), services.LastSensorHistorySensor);

            // Act
            localRow.AliasDraft = "Renamed";
            localRow.ConfirmAliasCommand.Execute(null);

            viewModel.ApplyTemperatureUnit(TemperatureUnit.Fahrenheit);
            viewModel.FlushFavoriteSettings();

            // Assert
            Assert.AreEqual($"{113.0:0.00} {HardwareMonitorUnits.Fahrenheit}", remoteRow.ValueText);
            Assert.AreEqual(initialSaveCount + 2, services.SettingsSaveCount);

            // Act
            viewModel.SelectedSession = remoteSession;
            var remoteNode = remoteSession.Hardware[0].FindSensorNode("nested", "reading");
            viewModel.CloseSession(remoteSession);

            // Assert
            Assert.IsTrue(remoteNode.IsFavoriteSensor);

            Assert.AreSame(remoteRow, viewModel.Favorites.Rows[0]);

            Assert.AreEqual("Remote", remoteRow.ConnectionName);
            Assert.AreEqual(LanguageResources.FavoriteSensorDisconnected, remoteRow.StatusText);
            Assert.AreEqual(LanguageResources.NoSensorValue, remoteRow.ValueText);

            Assert.IsEmpty(remoteRow.HistorySamples);

            // Act
            viewModel.Favorites.RemoveFavoriteCommand.Execute(remoteRow);
            viewModel.Favorites.ShowHardwareCommand.Execute(null);
            viewModel.Favorites.ToggleSensorCommand.Execute(localNode);

            // Assert
            Assert.IsFalse(localNode.IsFavoriteSensor);
            Assert.IsFalse(viewModel.Favorites.IsVisible);
            Assert.IsTrue(viewModel.Favorites.IsEmpty);

            Assert.IsEmpty(settings.FavoriteSensors);

            // Act
            var saveCountBeforeClose = services.SettingsSaveCount;
            viewModel.Dispose();

            // Assert
            Assert.AreEqual(saveCountBeforeClose + 1, services.SettingsSaveCount);
        }

        /// <summary>
        /// Verifies that a stale favorite shows its last value and a missing sensor shows an availability message.
        /// </summary>
        [TestMethod]
        public void FavoriteRowDistinguishesStaleAndUnavailableReadings()
        {
            // Arrange
            var row = new FavoriteSensorRowViewModel(new FavoriteSensorReference());

            var sensor = new SensorModel
            {
                Name           = "Temperature",
                SensorKind     = SensorKind.Temperature,
                Unit           = HardwareMonitorUnits.Celsius,
                IsStale        = true,
                LastValidValue = 21,
            };

            // Act
            row.Update("Remote", null, sensor, true, TemperatureUnit.Celsius);

            // Assert
            Assert.AreEqual(LanguageResources.StaleSensorValue, row.StatusText);
            Assert.AreEqual($"{21.0:0.00} {HardwareMonitorUnits.Celsius}", row.ValueText);

            // Act
            row.Update("Remote", null, null, true, TemperatureUnit.Celsius);

            // Assert
            Assert.AreEqual(LanguageResources.FavoriteSensorUnavailable, row.StatusText);
            Assert.AreEqual(LanguageResources.NoSensorValue, row.ValueText);
        }

        /// <summary>
        /// Verifies that changing the temperature unit immediately reformats existing sensor nodes.
        /// </summary>
        [TestMethod]
        public void TemperatureUnitChangeReformatsExistingSensorValues()
        {
            // Arrange
            using var client = new RecoveringHardwareMonitorClient(false, false);

            var temperature = new SensorModel
            {
                SensorID   = "cpu-temperature",
                Name       = "CPU Package",
                SensorKind = SensorKind.Temperature,
                Value      = 100.0,
                Unit       = HardwareMonitorUnits.Celsius,
            };
            var hardware = new HardwareModel
            {
                HardwareID   = "cpu",
                Name         = "CPU",
                HardwareKind = HardwareKind.CPU,
                Sensors      = [temperature],
            };
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, client, TemperatureUnit.Celsius);
            var sensorNode = root.Children
                .SelectMany(child => child.Children)
                .Single(child => child.Name == temperature.Name);

            // Act and assert
            Assert.AreEqual($"{100.0:0.00} {HardwareMonitorUnits.Celsius}", sensorNode.ValueText);

            // Act
            root.ApplyTemperatureUnit(TemperatureUnit.Fahrenheit);

            // Assert
            Assert.AreEqual($"{212.0:0.00} {HardwareMonitorUnits.Fahrenheit}", sensorNode.ValueText);
            Assert.AreEqual(100.0                                            , temperature.Value   );
            Assert.AreEqual(HardwareMonitorUnits.Celsius                     , temperature.Unit    );

            // Act
            root.ApplyTemperatureUnit(TemperatureUnit.Kelvin);

            // Assert
            Assert.AreEqual($"{373.15:0.00} {HardwareMonitorUnits.Kelvin}", sensorNode.ValueText);
            Assert.AreEqual(100.0                                         , temperature.Value   );
            Assert.AreEqual(HardwareMonitorUnits.Celsius                  , temperature.Unit    );
        }

        /// <summary>
        /// Verifies that failed initial discovery reconnects and resumes refreshes.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task FailedInitialDiscoveryReconnectsAndResumesRefreshes()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(failInitialDiscovery: true, failFirstRefresh: false);
            var services = new TestServices();
            var settings = CreateFastSettings();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            await viewModel.StartAsync();
            await client.Reconnected.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Act
            await client.Refreshed.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Assert
            Assert.IsGreaterThanOrEqualTo(2, client.DiscoveryCount);
            Assert.IsGreaterThanOrEqualTo(1, client.RefreshCount);
        }

        /// <summary>
        /// Verifies that lost service reconnects and resumes refreshes.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task LostServiceReconnectsAndResumesRefreshes()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(failInitialDiscovery: false, failFirstRefresh: true);
            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services);

            var announcements = new List<string>();

            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainWindowViewModel.AccessibilityAnnouncement))
                {
                    announcements.Add(viewModel.AccessibilityAnnouncement);
                }
            };

            await viewModel.StartAsync();
            await client.Reconnected.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Act
            await client.Refreshed.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Assert
            Assert.IsGreaterThanOrEqualTo(2, client.DiscoveryCount);
            Assert.IsGreaterThanOrEqualTo(2, client.RefreshCount);

            Assert.IsTrue(announcements.Any(message => message.Contains(LanguageResources.AccessibilityConnectionDisconnected, StringComparison.Ordinal)));
            Assert.IsTrue(announcements.Any(message => message.Contains(LanguageResources.AccessibilityConnectionConnected   , StringComparison.Ordinal)));
        }

        /// <summary>
        /// Verifies that an export with the default selections controls busy state.
        /// </summary>
        /// <returns>A task that completes when the export and assertions finish.</returns>
        [TestMethod]
        public async Task ExportCommandControlsBusyState()
        {
            // Arrange
            var client = new RecoveringHardwareMonitorClient(failInitialDiscovery: false, failFirstRefresh: false);
            var services = new TestServices
            {
                ExportSaveCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
            };

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services);

            var session = viewModel.SelectedSession;

            // Act
            var commandTask = viewModel.ExportCommand.ExecuteAsync(session);

            await services.ExportSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Assert
            Assert.IsTrue(viewModel.IsBusy);

            Assert.AreEqual(viewModel.BusyMessage, viewModel.AccessibilityAnnouncement);

            Assert.IsFalse(viewModel.ExportCommand.CanExecute(session));

            services.ExportSaveCompletion.SetResult(true);

            await commandTask;

            Assert.IsFalse(viewModel.IsBusy);

            Assert.AreEqual(LanguageResources.AccessibilityExportCompleted, viewModel.AccessibilityAnnouncement);

            Assert.IsTrue(viewModel.ExportCommand.CanExecute(session));
        }

        /// <summary>
        /// Checks that a failed screenshot export reports the error and restores the export command to its ready state.
        /// </summary>
        /// <returns>A task that completes when the export and assertions finish.</returns>
        [TestMethod]
        public async Task ExportCommandReportsScreenshotFailure()
        {
            // Arrange
            const string failureMessage = "Screenshot dimensions unavailable.";

            var client = new RecoveringHardwareMonitorClient(false, false);

            var services = new TestServices
            {
                ExportSaveCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
            };

            services.ExportSaveCompletion.SetException(
                new SensorScreenshotExportException(new InvalidOperationException(failureMessage)));

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                messageDialogService: services);

            var session = viewModel.SelectedSession;

            // Act
            await viewModel.ExportCommand.ExecuteAsync(session);

            // Assert
            Assert.IsFalse(viewModel.IsBusy);
            Assert.IsTrue(viewModel.ExportCommand.CanExecute(session));

            Assert.AreEqual(1, services.CreatedReportCount);
            Assert.AreEqual(1, services.ErrorMessageCount);
            Assert.AreEqual(HardwareMonitorTranslation.SensorScreenshotSaveFailed(failureMessage), services.LastErrorMessage);

            Assert.AreNotEqual(LanguageResources.AccessibilityExportCompleted, viewModel.AccessibilityAnnouncement);
        }

        /// <summary>
        /// Verifies that active and cleared sensor warnings produce distinct accessibility announcements.
        /// </summary>
        /// <returns>A task that completes after both warning transitions are announced.</returns>
        [TestMethod]
        public async Task SensorWarningTransitionsAreAnnounced()
        {
            // Arrange
            var client = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices();

            var rule = new SensorWarningRule
            {
                ID         = "test-rule",
                HardwareID = "test-hardware",
                SensorID   = "test-sensor",
                Comparison = SensorWarningComparison.Above,
                Threshold  = 50,
            };

            client.SensorWarningRules = [rule];

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services);

            var activated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cleared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(MainWindowViewModel.AccessibilityAnnouncement))
                {
                    return;
                }

                if (viewModel.AccessibilityAnnouncement.Contains(LanguageResources.SensorWarningAboveStatus, StringComparison.Ordinal))
                {
                    activated.TrySetResult();
                }

                if (viewModel.AccessibilityAnnouncement.Contains(LanguageResources.AccessibilitySensorWarningCleared, StringComparison.Ordinal))
                {
                    cleared.TrySetResult();
                }
            };

            await viewModel.StartAsync();

            // Act
            client.ActiveSensorWarningRuleIDs = [rule.ID];
            await activated.Task.WaitAsync(TimeSpan.FromSeconds(2));

            client.ActiveSensorWarningRuleIDs = Array.Empty<string>();
            await cleared.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Assert
            Assert.IsTrue(activated.Task.IsCompletedSuccessfully);
            Assert.IsTrue(cleared.Task.IsCompletedSuccessfully);
        }

        /// <summary>
        /// Checks that the warning editor loads the selected sensor's rules and calls its close callback on cancellation.
        /// </summary>
        /// <returns>A task that represents the test.</returns>
        [TestMethod]
        public async Task SensorWarningEditorLoadsMatchingRulesAndCancels()
        {
            // Arrange
            var rule = new SensorWarningRule
            {
                ID         = "rule",
                HardwareID = "device",
                SensorID   = "temperature",
                Comparison = SensorWarningComparison.Above,
                Threshold  = 50,
            };

            var otherRule = rule.Clone();
            otherRule.ID       = "other-rule";
            otherRule.SensorID = "other";

            var client = new RecoveringHardwareMonitorClient(false, false)
            {
                SensorWarningRules = new[] { otherRule, rule },
            };

            using var session = new HardwareMonitorSessionViewModel(
                new HardwareMonitorConnectionProfile(),
                client,
                new HardwareMonitorSettings(),
                HardwareMonitorSessionKind.Live,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

            var root = HardwareTreeNodeViewModel.CreateHardwareNode(
                new HardwareModel
                {
                    HardwareID = rule.HardwareID,
                    Sensors = new[] { new SensorModel { SensorID = rule.SensorID, SensorKind = SensorKind.Temperature } },
                }, client, TemperatureUnit.Celsius);

            var sensor = root.Children.SelectMany(category => category.Children).Single();

            int closeCount = 0;
            var editor = new SensorWarningWindowViewModel(session, sensor);

            editor.CloseRequested += (_, _) => ++closeCount;

            // Act
            await editor.LoadCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(rule.ID, editor.Rules.Single().ToRule().ID);

            Assert.IsFalse(editor.IsBusy);

            Assert.AreEqual(string.Empty, editor.StatusText);
            Assert.AreEqual(0, closeCount);

            // Act
            editor.CancelCommand.Execute(null);

            // Assert
            Assert.AreEqual(1, closeCount);
        }

        /// <summary>
        /// Verifies selected export contents and available updates use the active remote session.
        /// </summary>
        [TestMethod]
        public async Task ExportOptionsAndUpdateCheckUseSelectedSessionMetadata()
        {
            // Arrange
            var client = new RecoveringHardwareMonitorClient(
                failInitialDiscovery: false,
                failFirstRefresh: false,
                serviceOperatingSystem: "Test OS");
            var services = new TestServices
            {
                ConfirmationResult = true,
                UpdateResult = new ApplicationUpdateResult(false, "An update is available.")
                {
                    IsUpdateAvailable = true,
                    AvailableVersion  = new Version(2, 0),
                },
            };
            var settings = CreateFastSettings();

            settings.ConnectionProfiles[0].ConnectionOptions.Host = "remote.example";
            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                remoteUpdateDialogService: services,
                applicationUpdateDialogService: services);

            var session = viewModel.SelectedSession;

            session.SensorHistory.AddSnapshot(new HardwareMonitorSnapshot
            {
                SnapshotRevision = 1,
                TimestampUtc     = DateTime.UtcNow,
                Hardware         =
                [
                    new HardwareModel
                    {
                        HardwareID = "test-hardware",
                        Sensors    =
                        [
                            new SensorModel { SensorID = "test-sensor", Value = 12.5 },
                        ],
                    },
                ],
            });

            // Act
            services.SelectedExportOptions = new HardwareExportOptions
            {
                IncludeHardwareData    = false,
                IncludeSensorHistory   = false,
                IncludeScreenshot      = false,
                IncludeACPITables      = false,
                IncludeAllSMBIOSTables = false,
            };

            await viewModel.ExportCommand.ExecuteAsync(session);

            services.SelectedExportOptions = new HardwareExportOptions { IncludeComputerName = true };

            await viewModel.ExportCommand.ExecuteAsync(session);

            services.SelectedExportOptions = null;

            await viewModel.ExportCommand.ExecuteAsync(session);

            await viewModel.CheckForUpdatesCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(2, services.ExportSaveCount      );
            Assert.AreEqual(1, services.HistoryExportCount   );
            Assert.AreEqual(1, services.ScreenshotExportCount);
            Assert.AreEqual(1, services.ACPITableExportCount );
            Assert.AreEqual(2, services.CreatedReportCount   );

            CollectionAssert.AreEqual(new[] { 0, 1 }, services.SavedHistorySeriesCounts);

            CollectionAssert.AreEqual(
                new[] { HardwareMonitorReportKind.Standard, HardwareMonitorReportKind.Extended },
                services.ExportReportKinds);

            Assert.AreEqual("Local"  , services.LastReportRequest.SourceDisplayName    );
            Assert.AreEqual("Test OS", services.LastReportRequest.SourceOperatingSystem);
            Assert.AreEqual(1        , services.UpdateConfirmationCount                );

            Assert.IsFalse(services.LastUpdateConfirmation.HasReleaseNotes);

            Assert.AreEqual(1        , services.RemoteUpdateDialogCount                );
            Assert.AreEqual(1        , services.UpdateStartCount                       );

            Assert.IsFalse(viewModel.IsBusy);
        }

        /// <summary>
        /// Checks that an export uses the requested tab's data without changing the active tab.
        /// </summary>
        [TestMethod]
        public async Task ExportCommandUsesTargetTab()
        {
            // Arrange
            var settings = CreateFastSettings();
            var interval = TimeSpan.FromMinutes(1);

            settings.ConnectionProfiles[0].SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = interval };
            settings.ConnectionProfiles.Add(new HardwareMonitorConnectionProfile
            {
                Name                = "Remote",
                ConnectionOptions   = new HardwareMonitorConnectionOptions { Host = "remote.example" },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = interval },
            });

            var local  = new RecoveringHardwareMonitorClient(false, false) { Hardware = CreateFavoriteSensorHardware(30) };
            var remote = new RecoveringHardwareMonitorClient(false, false, serviceOperatingSystem: "Remote OS")
            {
                Hardware = CreateFavoriteSensorHardware(45),
            };

            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                local, services, services, services, services, settings, services, services, services,
                new RecordingClientFactory(remote));

            await viewModel.StartAsync();

            var localSession  = viewModel.Sessions[0];
            var remoteSession = viewModel.Sessions[1];

            // Act
            bool canExport = viewModel.ExportCommand.CanExecute(remoteSession);

            await viewModel.ExportCommand.ExecuteAsync(remoteSession);

            // Assert
            Assert.IsTrue(canExport);

            Assert.AreEqual(string.Empty, services.LastReportRequest.SourceDisplayName    );
            Assert.AreEqual("Remote OS" , services.LastReportRequest.SourceOperatingSystem);

            Assert.AreSame(remote       .Hardware.Single(), services.LastReportRequest.Report.Snapshot.Hardware.Single());
            Assert.AreSame(remoteSession.Hardware.Single(), services.LastScreenshotRequest.Hardware.Single());
            Assert.AreSame(localSession, viewModel.SelectedSession);
        }

        /// <summary>
        /// Verifies that the donation command presents the donation dialog through its service abstraction.
        /// </summary>
        [TestMethod]
        public async Task OpenDonationReminderCommandUsesDialogService()
        {
            // Arrange
            using var client = new RecoveringHardwareMonitorClient(false, false);
            var services     = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                donationDialogService: services);

            // Act
            await viewModel.OpenDonationReminderCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(1, services.DonationDialogCount);
        }

        /// <summary>
        /// Verifies that sensor history is opened through the dialog service only for live sensors.
        /// </summary>
        [TestMethod]
        public void ShowSensorHistoryCommandUsesDialogService()
        {
            // Arrange
            using var client = new RecoveringHardwareMonitorClient(false, false);
            var services     = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                sensorHistoryDialogService: services);

            var hardware = new HardwareModel
            {
                HardwareID = "test-hardware",
                Sensors =
                [
                    new SensorModel { SensorID = "test-sensor", Name = "Test sensor" },
                ],
            };

            var hardwareNode = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, client, TemperatureUnit.Celsius);
            var sensorNode = hardwareNode.Children.SelectMany(child => child.Children).Single();

            // Act
            Assert.IsTrue(viewModel.ShowSensorHistoryCommand.CanExecute(sensorNode));
            viewModel.ShowSensorHistoryCommand.Execute(sensorNode);

            // Assert
            Assert.AreSame(viewModel.SelectedSession, services.LastSensorHistorySession);
            Assert.AreSame(sensorNode, services.LastSensorHistorySensor);

            Assert.IsFalse(viewModel.ShowSensorHistoryCommand.CanExecute(hardwareNode));
        }

        /// <summary>
        /// Checks that update confirmation shows the available version and unmodified release notes.
        /// The update starts only if the user confirms.
        /// </summary>
        [TestMethod]
        public async Task UpdateCheckRequiresConfirmationBeforeStartingUpdate()
        {
            // Arrange
            const string releaseNotes = "## Changes\n\n- **Fixed** update handling.";

            var client   = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices
            {
                UpdateResult = new ApplicationUpdateResult(false, "An update is available.")
                {
                    IsUpdateAvailable = true,
                    AvailableVersion  = new Version(2, 0),
                    ReleaseNotes      = releaseNotes,
                },
            };

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                applicationUpdateDialogService: services);

            // Act
            await viewModel.CheckForUpdatesCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(1, services.UpdateConfirmationCount);
            Assert.AreEqual(0, services.UpdateStartCount);
            Assert.AreEqual(new Version(2, 0), services.LastUpdateConfirmation.AvailableVersion);
            Assert.AreEqual(releaseNotes, services.LastUpdateConfirmation.ReleaseNotes);

            Assert.IsTrue(services.LastUpdateConfirmation.HasReleaseNotes);

            // Arrange
            services.ConfirmationResult = true;

            // Act
            await viewModel.CheckForUpdatesCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(2, services.UpdateConfirmationCount);
            Assert.AreEqual(1, services.UpdateStartCount);
        }

        /// <summary>
        /// Verifies that the UI command reports update-check failures.
        /// </summary>
        [TestMethod]
        public async Task UpdateCheckFailuresAreReportedWithoutEscapingCommand()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices
            {
                UpdateException = new HttpRequestException("Network unavailable."),
            };

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                messageDialogService: services);

            // Act
            await viewModel.CheckForUpdatesCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(1, services.ErrorMessageCount);
            Assert.Contains("Network unavailable.", services.LastErrorMessage, StringComparison.Ordinal);
            Assert.AreEqual(0, services.UpdateStartCount);
        }

        /// <summary>
        /// Verifies that status uses service sensor duration and protocol round trip.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task StartAsync_StatusUsesServiceSensorDurationAndProtocolRoundTrip()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices();
            var settings = CreateFastSettings();

            settings.ConnectionProfiles[0].SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval = TimeSpan.FromSeconds(5),
            };
            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.Contains("37", viewModel.StatusText, StringComparison.Ordinal);
            Assert.Contains("Ping: 4", viewModel.StatusText, StringComparison.Ordinal);
        }

        /// <summary>
        /// Verifies that session exposes remote operating system description.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task StartAsync_SessionExposesRemoteOperatingSystemDescription()
        {
            // Arrange
            const string operatingSystem = "openSUSE Leap 15.6 64-Bit (Linux 6.4.0)";

            var client = new RecoveringHardwareMonitorClient(
                failInitialDiscovery: false,
                failFirstRefresh: false,
                serviceOperatingSystem: operatingSystem);
            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.IsTrue(viewModel.SelectedSession.HasOperatingSystemDescription);

            Assert.AreEqual(operatingSystem, viewModel.SelectedSession.OperatingSystemDescription);
        }

        /// <summary>
        /// Verifies that ping uses configured refresh cycle interval.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task PingUsesConfiguredRefreshCycleInterval()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices();
            var settings = CreateFastSettings();

            settings.ConnectionProfiles[0].SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval = TimeSpan.FromMilliseconds(50),
            };
            settings.PingCycleInterval = 3;

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            await viewModel.StartAsync();

            // Act
            await client.SecondPing.Task.WaitAsync(TimeSpan.FromSeconds(2));

            // Assert
            Assert.IsGreaterThanOrEqualTo(3, client.RefreshCount);
            Assert.AreEqual(2, client.PingCount);
        }

        /// <summary>
        /// Verifies that all configured systems start and tabs change delivery intervals.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task StartAsync_AllConfiguredSystemsStartAndTabsChangeDeliveryIntervals()
        {
            // Arrange
            var firstClient  = new RecoveringHardwareMonitorClient(false, false);
            var secondClient = new RecoveringHardwareMonitorClient(false, false);
            var factory      = new RecordingClientFactory(secondClient);
            var services     = new TestServices();
            var settings     = CreateFastSettings();

            settings.InactiveTabUpdateIntervalMultiplier = 5;
            settings.ConnectionProfiles =
            [
                new HardwareMonitorConnectionProfile
                {
                    Name              = "First",
                    ConnectionOptions = new HardwareMonitorConnectionOptions
                    {
                        AuthenticationToken = "first",
                    },
                    SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                    {
                        UpdateInterval = TimeSpan.FromMilliseconds(20),
                    },
                },
                new HardwareMonitorConnectionProfile
                {
                    Name              = "Second",
                    ConnectionOptions = new HardwareMonitorConnectionOptions
                    {
                        Host                = "second.example.test",
                        AuthenticationToken = "second",
                        UseTLS              = true,
                    },
                    SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                    {
                        UpdateInterval = TimeSpan.FromMilliseconds(20),
                    },
                },
            ];
            settings.SelectedConnectionProfileID = settings.ConnectionProfiles[0].ID;

            using var viewModel = new MainWindowViewModel(
                firstClient,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                factory);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.HasCount(2, viewModel.Sessions);

            Assert.AreEqual(TimeSpan.FromMilliseconds(20) , firstClient.UpdateInterval );
            Assert.AreEqual(TimeSpan.FromMilliseconds(100), secondClient.UpdateInterval);
            Assert.IsGreaterThanOrEqualTo(1, firstClient.DiscoveryCount);
            Assert.IsGreaterThanOrEqualTo(1, secondClient.DiscoveryCount);

            viewModel.SelectedSession = viewModel.Sessions[1];

            Assert.AreEqual(TimeSpan.FromMilliseconds(100), firstClient.UpdateInterval );
            Assert.AreEqual(TimeSpan.FromMilliseconds(20) , secondClient.UpdateInterval);
        }

        /// <summary>
        /// Verifies that reorder session command reorders tabs and connection profiles.
        /// </summary>
        [TestMethod]
        public void ReorderSessionCommandReordersTabsAndConnectionProfiles()
        {
            // Arrange
            var firstClient  = new RecoveringHardwareMonitorClient(false, false);
            var secondClient = new RecoveringHardwareMonitorClient(false, false);
            var services     = new TestServices();
            var settings     = CreateFastSettings();
            var firstProfile = new HardwareMonitorConnectionProfile { Name = "First"  };

            var secondProfile = new HardwareMonitorConnectionProfile { Name = "Second" };

            settings.ConnectionProfiles =
            [
                firstProfile,
                secondProfile,
            ];
            settings.SelectedConnectionProfileID = firstProfile.ID;

            using var viewModel = new MainWindowViewModel(
                firstClient,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                new RecordingClientFactory(secondClient));

            var selectedSession = viewModel.SelectedSession;
            var reorderRequest  = new ItemReorderRequestedEventArgs(viewModel.Sessions[1], 1, 0);

            // Act
            viewModel.ReorderSessionCommand.Execute(reorderRequest);

            // Assert
            Assert.IsTrue(reorderRequest.Handled);

            CollectionAssert.AreEqual(
                new[] { secondProfile.ID, firstProfile.ID },
                viewModel.Sessions.Select(session => session.ID).ToArray());
            CollectionAssert.AreEqual(
                new[] { secondProfile.ID, firstProfile.ID },
                settings.ConnectionProfiles.Select(profile => profile.ID).ToArray());

            Assert.AreSame(selectedSession, viewModel.SelectedSession);
        }

        /// <summary>
        /// Checks that keyboard reorder commands move the active tab without losing its selection.
        /// </summary>
        [TestMethod]
        public void KeyboardReorderCommandsMoveSelectedTab()
        {
            // Arrange
            var firstClient   = new RecoveringHardwareMonitorClient(false, false);
            var secondClient  = new RecoveringHardwareMonitorClient(false, false);
            var services      = new TestServices();
            var settings      = CreateFastSettings();
            var firstProfile  = new HardwareMonitorConnectionProfile { Name = "First"  };
            var secondProfile = new HardwareMonitorConnectionProfile { Name = "Second" };

            settings.ConnectionProfiles = [firstProfile, secondProfile];
            settings.SelectedConnectionProfileID = firstProfile.ID;

            using var viewModel = new MainWindowViewModel(
                firstClient,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                new RecordingClientFactory(secondClient));

            var selectedSession = viewModel.SelectedSession;

            // Act
            viewModel.MoveSelectedSessionLeftCommand .Execute(null);
            viewModel.MoveSelectedSessionRightCommand.Execute(null);

            // Assert
            CollectionAssert.AreEqual(
                new[] { secondProfile.ID, firstProfile.ID },
                viewModel.Sessions.Select(session => session.ID).ToArray());

            Assert.AreSame(selectedSession, viewModel.SelectedSession);

            // Act
            viewModel.MoveSelectedSessionLeftCommand.Execute(null);

            // Assert
            CollectionAssert.AreEqual(
                new[] { firstProfile.ID, secondProfile.ID },
                viewModel.Sessions.Select(session => session.ID).ToArray());

            CollectionAssert.AreEqual(
                new[] { firstProfile.ID, secondProfile.ID },
                settings.ConnectionProfiles.Select(profile => profile.ID).ToArray());

            Assert.AreSame(selectedSession, viewModel.SelectedSession);
        }

        /// <summary>
        /// Verifies that hardware configuration requires administrator permissions.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task ApplyHardwareSettings_UserRoleCannotApplyHardwareConfiguration()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(false, false, HardwareMonitorAccessRole.User);
            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services);

            await viewModel.StartAsync();

            // Act
            viewModel.ApplyHardwareSettings(true, new HardwareMonitorHardwareOptions());

            // Assert
            Assert.IsFalse(viewModel.CanConfigureHardware);
            Assert.IsFalse(client.IncludeHiddenSensors);

            Assert.AreEqual(0, services.ConnectionOptionsSaveCount);
        }

        /// <summary>
        /// Verifies that the delivery interval respects the service update interval.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task StartAsync_DeliveryIntervalNeverRunsFasterThanServiceUpdateInterval()
        {
            // Arrange
            var client = new RecoveringHardwareMonitorClient(
                false,
                false,
                HardwareMonitorAccessRole.Local,
                TimeSpan.FromMilliseconds(40));
            var services = new TestServices();
            var settings = CreateFastSettings();

            settings.ConnectionProfiles[0].SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval = TimeSpan.FromMilliseconds(20),
            };
            settings.InactiveTabUpdateIntervalMultiplier = 5;
            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(TimeSpan.FromMilliseconds(40), client.UpdateInterval);

            viewModel.SelectedSession.SetActive(false);

            Assert.AreEqual(TimeSpan.FromMilliseconds(200), client.UpdateInterval);

            // An open history graph keeps an inactive connection at its normal delivery rate.
            viewModel.SelectedSession.RegisterHistoryViewer();

            Assert.AreEqual(TimeSpan.FromMilliseconds(40), client.UpdateInterval);

            viewModel.SelectedSession.UnregisterHistoryViewer();

            Assert.AreEqual(TimeSpan.FromMilliseconds(200), client.UpdateInterval);
        }

        /// <summary>
        /// Verifies that add system uses dedicated dialog and allows unencrypted remote host.
        /// </summary>
        /// <returns>
        /// The value produced by add system uses dedicated dialog and allows unencrypted remote host.
        /// </returns>
        [TestMethod]
        public async Task AddSystemUsesDedicatedDialogAndAllowsUnencryptedRemoteHost()
        {
            // Arrange
            var firstClient  = new RecoveringHardwareMonitorClient(false, false);
            var secondClient = new RecoveringHardwareMonitorClient(false, false);
            var services     = new TestServices
            {
                ConnectionDialogResult = new HardwareMonitorConnectionProfile
                {
                    Name              = "Remote system",
                    ConnectionOptions = new HardwareMonitorConnectionOptions
                    {
                        Host                      = "monitor.example.test",
                        AuthenticationToken       = "remote-token",
                        UseTLS                    = false,
                        MaximumConnectionAttempts = 7,
                    },
                    SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                    {
                        IncludeHiddenSensors = true,
                        UpdateInterval       = TimeSpan.FromMilliseconds(750),
                        RediscoveryInterval  = TimeSpan.FromSeconds(3),
                        HardwareOptions      = new HardwareMonitorHardwareOptions
                        {
                            IncludeBattery = false,
                        },
                    },
                },
            };

            using var viewModel = new MainWindowViewModel(
                firstClient,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                new RecordingClientFactory(secondClient),
                services);

            // Act
            await viewModel.AddSystemCommand.ExecuteAsync(null);

            // Assert
            Assert.IsTrue(services.LastConnectionDialogWasForNewProfile);

            Assert.HasCount(2, viewModel.Sessions);

            Assert.AreEqual("monitor.example.test", secondClient.ConnectionOptions.Host);

            Assert.IsFalse(secondClient.ConnectionOptions.UseTLS);

            Assert.AreEqual(7, secondClient.ConnectionOptions.MaximumConnectionAttempts);

            Assert.IsTrue(secondClient.IncludeHiddenSensors);

            Assert.AreEqual(TimeSpan.FromMilliseconds(750), secondClient.UpdateInterval     );
            Assert.AreEqual(TimeSpan.FromSeconds(3)       , secondClient.RediscoveryInterval);

            Assert.IsFalse(secondClient.HardwareOptions.IncludeBattery);

            foreach (var session in viewModel.Sessions.ToArray())
            {
                viewModel.CloseSession(session);
            }

            Assert.IsEmpty(viewModel.Sessions);

            Assert.IsNull(viewModel.SelectedSession);
        }

        /// <summary>
        /// Verifies that an application with zero configured connections remains usable.
        /// </summary>
        [TestMethod]
        public async Task StartAsync_EmptyConnectionStateRemainsUsable()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices();
            var settings = new HardwareMonitorSettings
            {
                InitialSetupCompleted = true,
            };

            using var viewModel = new MainWindowViewModel(
                null,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                new RecordingClientFactory(client),
                services);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.IsEmpty(viewModel.Sessions);

            Assert.IsNull(viewModel.SelectedSession);

            Assert.IsTrue(viewModel.HasNoConnections);

            Assert.IsFalse(viewModel.HasConnections);
            Assert.IsFalse(viewModel.HasOperatingSystemDescription);

            Assert.AreEqual(string.Empty, viewModel.OperatingSystemDescription);

            Assert.IsFalse(viewModel.IsReconnectLimitReached);
            Assert.IsFalse(viewModel.RetryConnectionCommand.CanExecute(null));

            Assert.IsTrue(viewModel.AddSystemCommand.CanExecute(null));
        }

        /// <summary>
        /// Verifies that application-level settings remain usable in the empty-session state.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public void EmptyStateSettingsAndPresentationPropertiesRemainUsable()
        {
            // Arrange
            var services = new TestServices
            {
                GlobalFontFamily = "System font",
            };

            var settings = new HardwareMonitorSettings
            {
                InitialSetupCompleted = true,
            };

            // Act and assert
            using var viewModel = new MainWindowViewModel(
                null,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            Assert.IsNotNull(viewModel.Hardware);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.BusyMessage));
            Assert.IsFalse(viewModel.IsProgressVisible);
            Assert.IsFalse(viewModel.ShowHiddenSensors);

            Assert.IsNotNull(viewModel.HardwareOptions);

            Assert.IsFalse(viewModel.CanConfigureHardware);

            viewModel.ShowHiddenSensors = true;
            viewModel.SetDarkThemeCommand.Execute(null);

            Assert.IsTrue(viewModel.IsDarkTheme);

            viewModel.SetLightThemeCommand.Execute(null);

            Assert.IsTrue(viewModel.IsLightTheme);

            viewModel.SetSystemThemeCommand.Execute(null);

            Assert.IsTrue(viewModel.IsSystemTheme);

            var originalCulture = Culture.GetCurrent();

            try
            {
                // Act and assert
                Assert.IsTrue(viewModel.ApplyLanguageSetting("de-DE"));
                Assert.IsFalse(viewModel.ApplyLanguageSetting("de-DE"));
                Assert.AreEqual("de-DE", viewModel.Language);
                Assert.AreEqual("de-DE", Culture.GetCurrent().Name);
            }
            finally
            {
                Culture.SetCurrent(originalCulture.Name);
            }

            viewModel.ApplyFontSettings(15, " ");

            Assert.AreEqual(15           , viewModel.FontSize  );
            Assert.AreEqual("System font", viewModel.FontFamily);

            viewModel.ApplyInactiveTabUpdateIntervalMultiplier(double.PositiveInfinity);

            Assert.AreEqual(
                HardwareMonitorSettings.DefaultInactiveTabUpdateIntervalMultiplier,
                viewModel.InactiveTabUpdateIntervalMultiplier);

            viewModel.ApplyInactiveTabUpdateIntervalMultiplier(1_000);

            Assert.AreEqual(
                HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier,
                viewModel.InactiveTabUpdateIntervalMultiplier);

            viewModel.ApplyPingCycleInterval(0);

            Assert.AreEqual(1, viewModel.PingCycleInterval);

            viewModel.ApplyTemperatureUnit(TemperatureUnit.Fahrenheit);

            Assert.AreEqual(TemperatureUnit.Fahrenheit, viewModel.TemperatureUnit);

            viewModel.ApplyTemperatureUnit(TemperatureUnit.Fahrenheit);
            viewModel.ApplyTemperatureUnit((TemperatureUnit)999);

            Assert.AreEqual(TemperatureUnit.Celsius, viewModel.TemperatureUnit);

            viewModel.CloseSession(null);
        }

        /// <summary>
        /// Verifies that imported hardware remains process-local and exposes one immutable snapshot.
        /// </summary>
        [TestMethod]
        public async Task ImportedHardwareDataCreatesReadOnlyProcessLocalSession()
        {
            // Arrange
            var services = new TestServices();
            var settings = new HardwareMonitorSettings
            {
                InitialSetupCompleted = true,
            };
            var capturedUtc = new DateTime(2026, 9, 6, 14, 30, 0, DateTimeKind.Utc);
            var dataFile = new HardwareMonitorDataFile
            {
                CaptureID             = Guid.NewGuid().ToString("D"),
                CapturedUtc           = capturedUtc,
                SourceDisplayName     = "Imported system",
                SourceOperatingSystem = "Test OS",
                ReportHash            = new string('A', HardwareMonitorDataFileSerializer.ReportHashHexLength),
                Snapshot              = new HardwareMonitorSnapshot
                {
                    TimestampUtc = capturedUtc,
                    Hardware    =
                    [
                        new HardwareModel
                        {
                            HardwareID   = "cpu/0",
                            Name         = "CPU",
                            HardwareKind = HardwareKind.CPU,
                            Sensors      = [new SensorModel { SensorID = "temperature", Name = "Temperature", Value = 42.0 }],
                        },
                    ],
                },
            };

            using var viewModel = new MainWindowViewModel(
                null,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                sensorHistoryDialogService: services);

            // Act
            viewModel.AddImportedHardwareData(dataFile, "capture.json");
            await viewModel.StartAsync();

            // Assert
            Assert.HasCount(1, viewModel.Sessions);

            Assert.IsTrue(viewModel.SelectedSession.IsImported);
            Assert.IsTrue(viewModel.SelectedSession.IsConnected);

            Assert.AreEqual("Imported system", viewModel.SelectedSession.DisplayName               );
            Assert.AreEqual("Test OS"        , viewModel.SelectedSession.OperatingSystemDescription);

            Assert.HasCount(1, viewModel.SelectedSession.Hardware);

            var importedSensor = viewModel.SelectedSession.Hardware[0].Children
                .SelectMany(child => child.Children)
                .Single(child => child.SensorID == "temperature");

            Assert.IsFalse(importedSensor.CanShowSensorHistory);
            Assert.IsFalse(viewModel.ShowSensorHistoryCommand.CanExecute(importedSensor));
            Assert.IsFalse(viewModel.ExportCommand.CanExecute(viewModel.SelectedSession));

            Assert.IsEmpty(settings.ConnectionProfiles);

            Assert.AreEqual(0, services.SettingsSaveCount);

            viewModel.CloseSession(viewModel.SelectedSession);

            Assert.IsEmpty(viewModel.Sessions);

            Assert.AreEqual(0, services.ConfirmationCount);
            Assert.AreEqual(0, services.SettingsSaveCount);
        }

        /// <summary>
        /// Verifies that category order is local, stable for peers, and applied to imported sessions immediately.
        /// </summary>
        [TestMethod]
        public async Task HardwareDisplayOrderSortsImportedHardwareAndAppliesChangesImmediately()
        {
            // Arrange
            var services    = new TestServices();
            var settings    = new HardwareMonitorSettings { InitialSetupCompleted = true };
            var capturedUtc = new DateTime(2026, 9, 6, 14, 30, 0, DateTimeKind.Utc);

            var dataFile    = new HardwareMonitorDataFile
            {
                CaptureID   = Guid.NewGuid().ToString("D"),
                CapturedUtc = capturedUtc,
                ReportHash  = new string('A', HardwareMonitorDataFileSerializer.ReportHashHexLength),
                Snapshot    = new HardwareMonitorSnapshot
                {
                    TimestampUtc = capturedUtc,
                    Hardware     =
                    [
                        new HardwareModel { HardwareID = "storage/0", HardwareKind = HardwareKind.Storage },
                        new HardwareModel { HardwareID = "cpu/0"    , HardwareKind = HardwareKind.CPU     },
                        new HardwareModel { HardwareID = "superio/0", HardwareKind = HardwareKind.SuperIO },
                        new HardwareModel { HardwareID = "storage/1", HardwareKind = HardwareKind.Storage },
                        new HardwareModel { HardwareID = "chipset/0", HardwareKind = HardwareKind.Chipset },
                    ],
                },
            };

            using var viewModel = new MainWindowViewModel(
                null, services, services, services, services, settings, services, services, services);

            // Act
            viewModel.AddImportedHardwareData(dataFile, "capture.json");
            await viewModel.StartAsync();

            // Assert
            CollectionAssert.AreEqual(
                new[] { "superio/0", "cpu/0", "chipset/0", "storage/0", "storage/1" },
                viewModel.SelectedSession.Hardware.Select(node => node.HardwareID).ToArray());

            // Act
            viewModel.ApplyHardwareDisplayOrder([HardwareKind.Storage, HardwareKind.CPU]);

            // Assert
            CollectionAssert.AreEqual(
                new[] { "storage/0", "storage/1", "cpu/0", "superio/0", "chipset/0" },
                viewModel.SelectedSession.Hardware.Select(node => node.HardwareID).ToArray());

            Assert.IsEmpty(settings.ConnectionProfiles);

            Assert.AreEqual(HardwareKind.Storage, settings.HardwareDisplayOrder[0]);
            Assert.AreEqual(HardwareKind.CPU, settings.HardwareDisplayOrder[1]);
        }

        /// <summary>
        /// Verifies that canceling remote setup completes onboarding and leaves the main window empty.
        /// </summary>
        [TestMethod]
        public async Task StartAsync_CanceledRemoteInitialSetupIsNotRepeated()
        {
            // Arrange
            var client = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices
            {
                InitialConnectionModeResult = InitialConnectionMode.Remote,
            };
            var settings = new HardwareMonitorSettings();

            using var viewModel = new MainWindowViewModel(
                null,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                new RecordingClientFactory(client),
                services,
                services,
                null,
                services,
                new HardwareMonitorConnectionProfile());

            // Act
            await viewModel.StartAsync();
            await viewModel.StartAsync();

            // Assert
            Assert.IsTrue(settings.InitialSetupCompleted);

            Assert.AreEqual(1, services.InitialConnectionDialogCount);

            Assert.IsEmpty(viewModel.Sessions);

            Assert.IsTrue(viewModel.HasNoConnections);
        }

        /// <summary>
        /// Verifies that choosing local setup creates and starts the offered local profile.
        /// </summary>
        [TestMethod]
        public async Task StartAsync_LocalInitialSetupCreatesLocalSession()
        {
            // Arrange
            var client = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices
            {
                InitialConnectionModeResult = InitialConnectionMode.Local,
            };
            var settings = new HardwareMonitorSettings();
            var profile  = new HardwareMonitorConnectionProfile
            {
                Name = "Local",
            };

            using var viewModel = new MainWindowViewModel(
                null,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services,
                new RecordingClientFactory(client),
                services,
                services,
                null,
                services,
                profile);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.IsTrue(settings.InitialSetupCompleted);

            Assert.HasCount(1, viewModel.Sessions);

            Assert.AreEqual("Local", viewModel.SelectedSession.DisplayName);
            Assert.IsGreaterThanOrEqualTo(1, client.DiscoveryCount);
        }

        /// <summary>
        /// Verifies that close session command uses confirmation service.
        /// </summary>
        [TestMethod]
        public void CloseSessionCommandUsesConfirmationService()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(false, false);
            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                confirmationDialogService: services);

            var session = viewModel.SelectedSession;

            // Act
            viewModel.CloseSessionCommand.Execute(session);

            // Assert
            Assert.HasCount(1, viewModel.Sessions);

            Assert.AreEqual(1, services.ConfirmationCount);

            services.ConfirmationResult = true;

            viewModel.CloseSessionCommand.Execute(session);

            Assert.IsEmpty(viewModel.Sessions);

            Assert.AreEqual(2, services.ConfirmationCount);
        }

        /// <summary>
        /// Verifies that edit connection command selects its session parameter.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task EditConnectionCommandSelectsItsSessionParameter()
        {
            // Arrange
            var firstClient  = new RecoveringHardwareMonitorClient(false, false);
            var secondClient = new RecoveringHardwareMonitorClient(false, false);
            var services     = new TestServices
            {
                ConnectionDialogResult = new HardwareMonitorConnectionProfile
                {
                    Name              = "Remote system",
                    ConnectionOptions = new HardwareMonitorConnectionOptions
                    {
                        Host                = "monitor.example.test",
                        AuthenticationToken = "remote-token",
                    },
                },
            };

            using var viewModel = new MainWindowViewModel(
                firstClient,
                services,
                services,
                services,
                services,
                CreateFastSettings(),
                services,
                services,
                services,
                new RecordingClientFactory(secondClient),
                services);

            await viewModel.AddSystemCommand.ExecuteAsync(null);

            var firstSession  = viewModel.Sessions[0];
            var secondSession = viewModel.Sessions[1];

            viewModel.SelectedSession            = firstSession;
            services.ConnectionDialogResult      = secondSession.Profile.Clone();
            services.ConnectionDialogResult.Name = "Edited remote system";

            // Act
            await viewModel.EditConnectionCommand.ExecuteAsync(secondSession);

            // Assert
            Assert.AreSame(secondSession, viewModel.SelectedSession);

            Assert.AreEqual("Edited remote system", secondSession.DisplayName);
        }

        /// <summary>
        /// Verifies that failed connections stop after default maximum attempts.
        /// </summary>
        /// <returns>A task that completes when the retry-limit assertions finish.</returns>
        [TestMethod]
        public async Task StartAsync_FailedConnectionsStopAfterDefaultMaximumAttempts()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(int.MaxValue, false);
            var services = new TestServices();
            var settings = CreateFastSettings();

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            // Act
            await viewModel.StartAsync();
            await WaitForReconnectLimitAsync(viewModel.SelectedSession);

            // Assert
            Assert.AreEqual(HardwareMonitorConnectionOptions.DefaultMaximumConnectionAttempts, client.DiscoveryCount);

            Assert.IsFalse(viewModel.SelectedSession.IsConnecting);
            Assert.IsTrue(viewModel.SelectedSession.IsReconnectLimitReached);
        }

        /// <summary>
        /// Verifies that failed connection remains connecting until attempt limit is reached.
        /// </summary>
        /// <returns>
        /// The value produced by failed connection remains connecting until attempt limit is reached.
        /// </returns>
        [TestMethod]
        public async Task StartAsync_FailedConnectionRemainsConnectingUntilAttemptLimitIsReached()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(int.MaxValue, false);
            var services = new TestServices();
            var settings = CreateFastSettings();

            settings.ServiceReconnectInterval = TimeSpan.FromMinutes(1);

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            // Act
            await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(1, client.DiscoveryCount);

            Assert.IsTrue(viewModel.SelectedSession.IsConnecting);

            Assert.IsFalse(viewModel.SelectedSession.IsConnected);
            Assert.IsFalse(viewModel.SelectedSession.IsReconnectLimitReached);
        }

        /// <summary>
        /// Verifies that manual retry starts another complete attempt series.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task StartAsync_ManualRetryStartsAnotherCompleteAttemptSeries()
        {
            // Arrange
            var client   = new RecoveringHardwareMonitorClient(int.MaxValue, false);
            var services = new TestServices();
            var settings = CreateFastSettings();

            settings.ConnectionProfiles[0].ConnectionOptions.MaximumConnectionAttempts = 2;

            using var viewModel = new MainWindowViewModel(
                client,
                services,
                services,
                services,
                services,
                settings,
                services,
                services,
                services);

            // Act
            await viewModel.StartAsync();

            var session = viewModel.SelectedSession;

            await WaitForReconnectLimitAsync(session);

            // Assert
            Assert.AreEqual(2, client.DiscoveryCount);
            Assert.IsTrue(viewModel.RetryConnectionCommand.CanExecute(null));

            // Act
            viewModel.RetryConnectionCommand.Execute(null);
            await WaitForReconnectLimitAsync(session);

            // Assert
            Assert.AreEqual(4, client.DiscoveryCount);
        }

        /// <summary>
        /// Verifies that declining service control preserves the connection. Confirming sends the request.
        /// </summary>
        [TestMethod]
        public async Task ServiceControlCommandsRequireConfirmation()
        {
            // Arrange
            var client   = new ConnectionWindowViewModelTests.AdministrationClient();
            var services = new TestServices();
            var settings = CreateFastSettings();
            settings.ConnectionProfiles[0].SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval = TimeSpan.FromMinutes(1),
            };

            using var viewModel = new MainWindowViewModel(
                client, services, services, services, services, settings, services, services, services,
                confirmationDialogService: services);
            await viewModel.StartAsync();

            // Act
            await viewModel.RestartServiceCommand.ExecuteAsync(null);
            await viewModel.ShutdownServiceCommand.ExecuteAsync(null);

            var rejectedRequests = client.RestartRequests + client.ShutdownRequests;
            var connectedAfterDeclining = viewModel.SelectedSession.IsConnected;

            services.ConfirmationResult = true;
            await viewModel.RestartServiceCommand.ExecuteAsync(null);
            await viewModel.ShutdownServiceCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(0, rejectedRequests);
            Assert.IsTrue(connectedAfterDeclining);
            Assert.AreEqual(4, services.ConfirmationCount);
            Assert.AreEqual(1, client.RestartRequests);
            Assert.AreEqual(1, client.ShutdownRequests);
            Assert.AreEqual(LanguageResources.ServiceShutdownStatus, viewModel.SelectedSession.StatusText);
            Assert.IsFalse(viewModel.IsBusy);
            Assert.IsFalse(viewModel.ShutdownServiceCommand.CanExecute(null));
        }

        /// <summary>
        /// Verifies that discovery reports only unverified SMBus candidates with the source diagnostics.
        /// </summary>
        [TestMethod]
        public async Task UnknownSMBusNotificationIncludesUnverifiedCandidatesAndSourceMetadata()
        {
            // Arrange
            var known   = new SMBusCandidateModel { VendorID = 1, DeviceID = 2, IsVerified = true };
            var unknown = new SMBusCandidateModel { VendorID = 3, DeviceID = 4, PCIAddress = 31 };
            var client  = new RecoveringHardwareMonitorClient(false, false, serviceOperatingSystem: "Test system")
            {
                SMBusCandidates       = [known, unknown],
                DriverAssemblyVersion = "1.2.3",
                DriverHash            = "test-driver-hash",
                Hardware =
                [
                    new HardwareModel { HardwareID = "cpu", HardwareKind = HardwareKind.CPU, Name = "Test CPU" },
                ],
            };
            var services = new TestServices();

            using var viewModel = new MainWindowViewModel(
                client, services, services, services, services, CreateFastSettings(), services, services, services);

            var notifications = new List<UnknownSMBusCandidatesEventArgs>();
            viewModel.UnknownSMBusCandidatesDetected += (_, args) => notifications.Add(args);

            // Act
            await viewModel.StartAsync();

            // Assert
            var notification = notifications.Single();

            CollectionAssert.AreEqual(new[] { unknown }, notification.Candidates.ToArray());
            Assert.AreEqual("Test CPU", notification.CPUModel);
            Assert.AreEqual("Test system", notification.OperatingSystem);
            Assert.AreEqual("1.2.3", notification.DriverAssemblyVersion);
            Assert.AreEqual("test-driver-hash", notification.DriverHash);
        }

        #endregion

        #region Private

        /// <summary>
        /// Checks the recording state during a tab switch.
        /// </summary>
        /// <returns>A task that completes after the recording assertions.</returns>
        private static async Task VerifyRecordingOnInactiveTabAsync()
        {
            // Arrange
            var scheduler      = TaskScheduler.Current;
            var folder         = Directory.CreateTempSubdirectory("mosaic-recording-test-");
            var settings       = CreateFastSettings();
            var interval       = TimeSpan.FromMinutes(1);
            var releaseRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var local = new RecoveringHardwareMonitorClient(false, false)
            {
                Hardware    = CreateFavoriteSensorHardware(30),
                RefreshGate = releaseRefresh.Task,
            };

            var remote   = new RecoveringHardwareMonitorClient(false, false) { Hardware = CreateFavoriteSensorHardware(90) };
            var services = new TestServices();

            settings.ConnectionProfiles[0].SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = interval };

            settings.ConnectionProfiles.Add(new HardwareMonitorConnectionProfile
            {
                Name                = "Remote",
                ConnectionOptions   = new HardwareMonitorConnectionOptions { Host = "remote.example" },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions { UpdateInterval = interval },
            });

            try
            {
                using var viewModel = new MainWindowViewModel(
                    local, services, services, services, services, settings, services, services, services,
                    new RecordingClientFactory(remote));

                await viewModel.StartAsync();

                var localSession  = viewModel.Sessions[0];
                var remoteSession = viewModel.Sessions[1];
                var command       = viewModel.ToggleSensorRecordingCommand;

                // Act
                await command.ExecuteAsync(null);

                // Assert
                Assert.IsFalse(viewModel.IsSensorRecording);

                Assert.AreEqual(localSession.StatusText, viewModel.StatusBarText);

                Assert.IsEmpty(folder.GetFileSystemInfos());

                // Act
                services.SensorRecordingFolder = folder.FullName;
                await command.ExecuteAsync(null);

                // Arrange
                var completion = localSession.SensorRecordingCompletion;
                Assert.IsNotNull(completion);

                var nextHardware    = CreateFavoriteSensorHardware(45);
                var snapshotApplied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                void OnSourceSnapshotChanged(object sender, PropertyChangedEventArgs args)
                {
                    if (args.PropertyName == nameof(HardwareMonitorSessionViewModel.LatestSnapshot)
                     && ReferenceEquals(localSession.LatestSnapshot?.Hardware, nextHardware))
                    {
                        if (!ReferenceEquals(TaskScheduler.Current, scheduler) || localSession.IsActive)
                        {
                            snapshotApplied.TrySetException(
                                new InvalidOperationException("The sample was not applied on the test scheduler with the source tab inactive."));
                        }
                        else
                        {
                            snapshotApplied.TrySetResult();
                        }
                    }
                }

                localSession.PropertyChanged += OnSourceSnapshotChanged;

                try
                {
                    local.Hardware = nextHardware;

                    // Act
                    viewModel.SelectedSession = remoteSession;
                    releaseRefresh.TrySetResult();

                    var completed = await Task.WhenAny(snapshotApplied.Task, completion).WaitAsync(TimeSpan.FromSeconds(10));

                    if (ReferenceEquals(completed, completion))
                    {
                        await completion;
                        Assert.Fail("The recording finished while the source tab was still updating.");
                    }

                    await snapshotApplied.Task;

                    // Assert
                    Assert.IsTrue(localSession.IsSensorRecording);
                    Assert.IsFalse(viewModel.IsSensorRecording);
                    Assert.IsFalse(remoteSession.IsSensorRecording);

                    Assert.AreEqual(remoteSession.StatusText, viewModel.StatusBarText);

                    Assert.AreEqual(interval, local.UpdateInterval);
                }
                finally
                {
                    releaseRefresh.TrySetResult();
                    localSession.PropertyChanged -= OnSourceSnapshotChanged;
                }

                // Arrange
                viewModel.SelectedSession = localSession;
                var recordingMessages = new List<string>();

                void OnRecordingStatusChanged(object sender, PropertyChangedEventArgs args)
                {
                    if (args.PropertyName == nameof(MainWindowViewModel.StatusBarText))
                    {
                        recordingMessages.Add(viewModel.StatusBarText);
                    }
                }

                viewModel.PropertyChanged += OnRecordingStatusChanged;

                try
                {
                    // Act
                    await command.ExecuteAsync(null);
                    await completion;
                }
                finally
                {
                    viewModel.PropertyChanged -= OnRecordingStatusChanged;
                }

                // Assert
                Assert.IsFalse(localSession.IsSensorRecording);

                var outputFolder = folder.GetDirectories().Single();
                var readings = (await File.ReadAllLinesAsync(Path.Combine(outputFolder.FullName, SensorRecording.CsvFileName))).Skip(1).ToArray();

                CollectionAssert.Contains(recordingMessages, string.Format(LanguageResources.SensorRecordingSavedFormat, outputFolder.FullName));

                Assert.IsNotEmpty(readings);

                Assert.IsTrue(readings.All(reading => reading.EndsWith(",45", StringComparison.Ordinal)));
                Assert.IsTrue(File.Exists(Path.Combine(outputFolder.FullName, SensorRecording.SqliteFileName)));
            }
            finally
            {
                folder.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that create fast settings.
        /// </summary>
        /// <returns>A new fast settings instance.</returns>
        private static HardwareMonitorSettings CreateFastSettings()
        {
            return new HardwareMonitorSettings
            {
                ProgressIndicatorDelay   = TimeSpan.FromSeconds(10),
                ServiceReconnectInterval = TimeSpan.FromMilliseconds(10),
                InitialSetupCompleted    = true,
                ConnectionProfiles      =
                [
                    new HardwareMonitorConnectionProfile
                    {
                        Name                = "Local",
                        SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                        {
                            UpdateInterval = TimeSpan.FromMilliseconds(10),
                        },
                    },
                ],
            };
        }

        /// <summary>
        /// Creates a nested device with one temperature sensor.
        /// </summary>
        /// <param name="reading">The temperature reading in Celsius.</param>
        /// <returns>The snapshot hardware hierarchy.</returns>
        private static HardwareModel[] CreateFavoriteSensorHardware(double reading) =>
        [
            new HardwareModel
            {
                HardwareID  = "device",
                Name        = "Device",
                SubHardware =
                [
                    new HardwareModel
                    {
                        HardwareID = "nested",
                        Name       = "Nested device",
                        Sensors    =
                        [
                            new SensorModel
                            {
                                SensorID   = "reading",
                                Name       = "Temperature",
                                SensorKind = SensorKind.Temperature,
                                Unit       = HardwareMonitorUnits.Celsius,
                                Value      = reading,
                            },
                        ],
                    },
                ],
            },
        ];

        /// <summary>
        /// Waits for the session to report that it has reached its reconnect limit.
        /// </summary>
        /// <param name="session">The session whose connection attempts are observed.</param>
        /// <returns>A task that completes when the session reaches its reconnect limit.</returns>
        /// <exception cref="TimeoutException">The session did not reach its reconnect limit.</exception>
        private static async Task WaitForReconnectLimitAsync(HardwareMonitorSessionViewModel session)
        {
            var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            // Observe the next notification. Check the current value for a limit reached earlier.
            session.PropertyChanged += OnPropertyChanged;

            try
            {
                if (!session.IsReconnectLimitReached)
                {
                    await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
                }
            }
            finally
            {
                session.PropertyChanged -= OnPropertyChanged;
            }

            void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsReconnectLimitReached)
                 && session.IsReconnectLimitReached)
                {
                    reached.TrySetResult();
                }
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides the recovering hardware monitor client implementation used by the hardware monitoring system.
        /// </summary>
        sealed class RecoveringHardwareMonitorClient :
            IConfigurableHardwareMonitorClient,
            IAuthorizedHardwareMonitorClient,
            IHardwareMonitorLatencyClient,
            IHardwareMonitorServiceInformationClient,
            IHardwareMonitorSensorWarningClient
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="RecoveringHardwareMonitorClient"/> class.
            /// </summary>
            /// <param name="failInitialDiscovery">The fail initial discovery used by the operation.</param>
            /// <param name="failFirstRefresh">The fail first refresh used by the operation.</param>
            /// <param name="accessRole">The access role used by the operation.</param>
            /// <param name="serviceUpdateInterval">The service update interval used by the operation.</param>
            /// <param name="serviceOperatingSystem">The service operating system used by the operation.</param>
            public RecoveringHardwareMonitorClient(
                bool failInitialDiscovery,
                bool failFirstRefresh,
                HardwareMonitorAccessRole accessRole = HardwareMonitorAccessRole.Local,
                TimeSpan? serviceUpdateInterval = null,
                string serviceOperatingSystem = null)
                : this(
                    failInitialDiscovery ? 1 : 0,
                    failFirstRefresh,
                    accessRole,
                    serviceUpdateInterval,
                    serviceOperatingSystem)
            {
            }

            /// <summary>
            /// Initializes a new instance of the <see cref="RecoveringHardwareMonitorClient"/> class.
            /// </summary>
            /// <param name="failedDiscoveryAttempts">The failed discovery attempts used by the operation.</param>
            /// <param name="failFirstRefresh">The fail first refresh used by the operation.</param>
            /// <param name="accessRole">The access role used by the operation.</param>
            /// <param name="serviceUpdateInterval">The service update interval used by the operation.</param>
            /// <param name="serviceOperatingSystem">The service operating system used by the operation.</param>
            public RecoveringHardwareMonitorClient(
                int failedDiscoveryAttempts,
                bool failFirstRefresh,
                HardwareMonitorAccessRole accessRole = HardwareMonitorAccessRole.Local,
                TimeSpan? serviceUpdateInterval = null,
                string serviceOperatingSystem = null)
            {
                _failedDiscoveryAttempts = Math.Max(0, failedDiscoveryAttempts);
                _failFirstRefresh        = failFirstRefresh;
                AccessRole               = accessRole;
                ServiceUpdateInterval = serviceUpdateInterval
                    ?? TimeSpan.FromMilliseconds(10);
                ServiceOperatingSystem = serviceOperatingSystem ?? string.Empty;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the failed discovery attempts state associated with this instance.
            /// </summary>
            private readonly int  _failedDiscoveryAttempts;

            /// <summary>
            /// Stores the fail first refresh state associated with this instance.
            /// </summary>
            private readonly bool _failFirstRefresh;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the reconnected.
            /// </summary>
            public TaskCompletionSource Reconnected { get; } =
                new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets the refreshed.
            /// </summary>
            public TaskCompletionSource Refreshed { get; } =
                new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets the second ping.
            /// </summary>
            public TaskCompletionSource SecondPing { get; } =
                new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <inheritdoc/>
            public HardwareMonitorSnapshot CurrentSnapshot { get; private set; } =
                HardwareMonitorSnapshot.Empty;

            /// <inheritdoc/>
            public HardwareMonitorConnectionOptions ConnectionOptions { get; private set; } =
                new();

            /// <inheritdoc/>
            public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

            /// <inheritdoc/>
            public bool IncludeHiddenSensors { get; set; }

            /// <inheritdoc/>
            public TimeSpan UpdateInterval { get; set; }

            /// <inheritdoc/>
            public TimeSpan? RediscoveryInterval { get; set; }

            /// <inheritdoc/>
            public HardwareMonitorAccessRole AccessRole { get; }

            /// <inheritdoc/>
            public HardwareMonitorPermissions Permissions =>
                HardwareMonitorAuthorization.GetPermissions(AccessRole);

            /// <inheritdoc/>
            public string ServiceOperatingSystem { get; }

            /// <inheritdoc/>
            public TimeSpan ServiceUpdateInterval { get; }

            /// <inheritdoc/>
            public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; } = new();

            /// <inheritdoc/>
            public IReadOnlyList<string> ActiveSensorWarningRuleIDs { get; set; } = Array.Empty<string>();

            /// <summary>
            /// Gets or sets the warning rules returned by the test client.
            /// </summary>
            public IReadOnlyList<SensorWarningRule> SensorWarningRules { get; set; } = Array.Empty<SensorWarningRule>();

            /// <summary>
            /// Gets or sets the hardware included in test snapshots.
            /// </summary>
            public IReadOnlyList<HardwareModel> Hardware { get; set; } = Array.Empty<HardwareModel>();

            /// <summary>
            /// Gets an optional task that gates refresh responses.
            /// </summary>
            public Task RefreshGate { get; init; }

            /// <summary>
            /// Gets the passive SMBus scan results included in discovery snapshots.
            /// </summary>
            public IReadOnlyList<SMBusCandidateModel> SMBusCandidates { get; init; } = Array.Empty<SMBusCandidateModel>();

            /// <summary>
            /// Gets the driver version supplied in discovery responses.
            /// </summary>
            public string DriverAssemblyVersion { get; init; } = string.Empty;

            /// <summary>
            /// Gets the driver hash supplied in discovery responses.
            /// </summary>
            public string DriverHash { get; init; } = string.Empty;

            /// <summary>
            /// Gets or sets the discovery count.
            /// </summary>
            public int DiscoveryCount { get; private set; }

            /// <summary>
            /// Gets or sets the ping count.
            /// </summary>
            public int PingCount { get; private set; }

            /// <summary>
            /// Gets or sets the refresh count.
            /// </summary>
            public int RefreshCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task<IReadOnlyList<SensorWarningRule>> GetSensorWarningRulesAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(SensorWarningRules);
            }

            /// <inheritdoc/>
            public Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
            {
                ConnectionOptions = connectionOptions?.Clone() ?? new();
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                ++DiscoveryCount;

                if (DiscoveryCount <= _failedDiscoveryAttempts)
                {
                    throw new IOException("Service unavailable.");
                }

                CurrentSnapshot = new HardwareMonitorSnapshot
                {
                    Hardware                         = Hardware,
                    SMBusCandidates                  = SMBusCandidates,
                    DriverAssemblyVersion            = DriverAssemblyVersion,
                    DriverHash                       = DriverHash,
                    SnapshotRevision                 = DiscoveryCount,
                    SensorUpdateDurationMilliseconds = 37,
                };

                if (DiscoveryCount >= 2)
                {
                    Reconnected.TrySetResult();
                }

                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public void Dispose()
            {
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportKind reportKind,
                CancellationToken cancellationToken)
            {
                return GetHardwareReportAsync(new HardwareMonitorReportOptions { ReportKind = reportKind }, cancellationToken);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportOptions options,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(new HardwareMonitorReportResult
                {
                    ReportKind = options.ReportKind,
                    Snapshot   = CurrentSnapshot,
                });
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new ACPITableSnapshot());
            }

            /// <inheritdoc/>
            public Task<long> MeasureRoundTripDurationAsync(CancellationToken cancellationToken)
            {
                ++PingCount;

                if (PingCount >= 2)
                {
                    SecondPing.TrySetResult();
                }

                return Task.FromResult(4L);
            }

            /// <inheritdoc/>
            public async Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (RefreshGate is Task refreshGate)
                {
                    await refreshGate.WaitAsync(cancellationToken);
                }

                ++RefreshCount;

                if (_failFirstRefresh && RefreshCount == 1)
                {
                    throw new IOException("Service connection lost.");
                }

                CurrentSnapshot = new HardwareMonitorSnapshot
                {
                    Hardware                         = Hardware,
                    SnapshotRevision                 = CurrentSnapshot.SnapshotRevision + 1,
                    SensorUpdateDurationMilliseconds = 41,
                };

                Refreshed.TrySetResult();

                return CurrentSnapshot;
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
                string hardwareID,
                string controlID,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed(string.Empty));
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
                string hardwareID,
                string controlID,
                int dutyPercent,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed(string.Empty));
            }

            #endregion
        }

        /// <summary>
        /// Creates recording client instances from the available platform data.
        /// </summary>
        sealed class RecordingClientFactory : IHardwareMonitorClientFactory
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="RecordingClientFactory"/> class.
            /// </summary>
            /// <param name="client">The client used by the operation.</param>
            public RecordingClientFactory(IConfigurableHardwareMonitorClient client)
            {
                _client = client;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the client state associated with this instance.
            /// </summary>
            private readonly IConfigurableHardwareMonitorClient _client;

            #endregion

            #region Public

            /// <inheritdoc/>
            public IConfigurableHardwareMonitorClient Create(
                HardwareMonitorConnectionOptions connectionOptions,
                HardwareMonitorSubscriptionOptions subscriptionOptions)
            {
                _client.ApplyConnectionOptions(connectionOptions);

                return _client;
            }

            #endregion
        }

        /// <summary>
        /// Provides the test services implementation used by the hardware monitoring system.
        /// </summary>
        sealed class TestServices :
            IApplicationThemeService,
            IApplicationUpdateService,
            IHardwareMonitorConnectionOptionsStore,
            IHardwareMonitorFontService,
            IHardwareMonitorSettingsStore,
            IHardwareExportService,
            IConnectionDialogService,
            IInitialConnectionDialogService,
            IConfirmationDialogService,
            IApplicationUpdateDialogService,
            IMessageDialogService,
            IRemoteUpdateDialogService,
            ISettingsDialogService,
            IDonationDialogService,
            ISensorHistoryDialogService
        {
            #region Properties

            /// <inheritdoc/>
            public ApplicationThemeMode ThemeMode { get; private set; }

            /// <inheritdoc/>
            public string GlobalFontFamily { get; set; } = string.Empty;

            /// <inheritdoc/>
            public double GlobalFontSize { get; set; } =
                HardwareMonitorSettings.DefaultFontSize;

            /// <summary>
            /// Gets or sets a completion gate for an export operation.
            /// </summary>
            public TaskCompletionSource<bool> ExportSaveCompletion { get; set; }

            /// <summary>
            /// Gets a signal that an export operation reached the file service.
            /// </summary>
            public TaskCompletionSource ExportSaveStarted { get; } =
                new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets or sets the connection options save count.
            /// </summary>
            public int ConnectionOptionsSaveCount { get; private set; }

            /// <summary>
            /// Gets the settings save count.
            /// </summary>
            public int SettingsSaveCount { get; private set; }

            /// <summary>
            /// Gets or sets the connection dialog result.
            /// </summary>
            public HardwareMonitorConnectionProfile ConnectionDialogResult { get; set; }

            /// <summary>
            /// Gets or sets the path returned by <see cref="SelectSensorRecordingFolderAsync"/>, or <see langword="null"/> to simulate cancellation.
            /// </summary>
            public string SensorRecordingFolder { get; set; }

            /// <summary>
            /// Gets or sets the last connection dialog was for new profile.
            /// </summary>
            public bool LastConnectionDialogWasForNewProfile { get; private set; }

            /// <summary>
            /// Gets or sets the confirmation count.
            /// </summary>
            public int ConfirmationCount { get; private set; }

            /// <summary>
            /// Gets or sets the confirmation result.
            /// </summary>
            public bool ConfirmationResult { get; set; }

            /// <summary>
            /// Gets the number of application update confirmation requests.
            /// </summary>
            public int UpdateConfirmationCount { get; private set; }

            /// <summary>
            /// Gets the most recent application update presented for confirmation.
            /// </summary>
            public ApplicationUpdateResult LastUpdateConfirmation { get; private set; }

            /// <summary>
            /// Gets or sets the initial connection mode returned by the setup dialog.
            /// </summary>
            public InitialConnectionMode? InitialConnectionModeResult { get; set; }

            /// <summary>
            /// Gets the number of times the initial connection dialog was shown.
            /// </summary>
            public int InitialConnectionDialogCount { get; private set; }

            /// <summary>
            /// Gets or sets the update result returned by the test service.
            /// </summary>
            public ApplicationUpdateResult UpdateResult { get; set; } =
                new(false, string.Empty);

            /// <summary>
            /// Gets or sets the exception raised by the update check.
            /// </summary>
            public Exception UpdateException { get; set; }

            /// <summary>
            /// Gets the number of requested application starts.
            /// </summary>
            public int UpdateStartCount { get; private set; }

            /// <summary>
            /// Gets the number of completed export operations.
            /// </summary>
            public int ExportSaveCount { get; private set; }

            /// <summary>
            /// Gets the number of exports that include a screenshot.
            /// </summary>
            public int ScreenshotExportCount { get; private set; }

            /// <summary>
            /// Gets the number of exports that requested ACPI tables.
            /// </summary>
            public int ACPITableExportCount { get; private set; }

            /// <summary>
            /// Gets or sets the next export selection returned by the dialog.
            /// </summary>
            public HardwareExportOptions SelectedExportOptions { get; set; } = new();

            /// <summary>
            /// Gets the report kinds requested by completed exports.
            /// </summary>
            public List<HardwareMonitorReportKind> ExportReportKinds { get; } = new();

            /// <summary>
            /// Gets the session passed to the sensor history dialog service.
            /// </summary>
            public HardwareMonitorSessionViewModel LastSensorHistorySession { get; private set; }

            /// <summary>
            /// Gets the sensor passed to the sensor history dialog service.
            /// </summary>
            public HardwareTreeNodeViewModel LastSensorHistorySensor { get; private set; }

            /// <summary>
            /// Gets the number of exports that include sensor history.
            /// </summary>
            public int HistoryExportCount { get; private set; }

            /// <summary>
            /// Gets the number of reports created for direct and combined exports.
            /// </summary>
            public int CreatedReportCount { get; private set; }

            /// <summary>
            /// Gets the number of history series included in each completed export request.
            /// </summary>
            public List<int> SavedHistorySeriesCounts { get; } = new();

            /// <summary>
            /// Gets the most recent report request.
            /// </summary>
            public HardwareReportExportRequest LastReportRequest { get; private set; }

            /// <summary>
            /// Gets the screenshot request supplied for the most recent export.
            /// </summary>
            public SensorScreenshotExportRequest LastScreenshotRequest { get; private set; }

            /// <summary>
            /// Gets the number of remote update dialogs shown.
            /// </summary>
            public int RemoteUpdateDialogCount { get; private set; }

            /// <summary>
            /// Gets the number of donation dialogs shown.
            /// </summary>
            public int DonationDialogCount { get; private set; }

            /// <summary>
            /// Gets the number of error messages shown.
            /// </summary>
            public int ErrorMessageCount { get; private set; }

            /// <summary>
            /// Gets the most recent error message.
            /// </summary>
            public string LastErrorMessage { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task<ApplicationUpdateResult> CheckForUpdateAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (UpdateException != null)
                {
                    return Task.FromException<ApplicationUpdateResult>(UpdateException);
                }

                return Task.FromResult(UpdateResult);
            }

            /// <inheritdoc/>
            public void StartUpdate()
            {
                ++UpdateStartCount;
            }

            /// <inheritdoc/>
            public void Dispose()
            {
            }

            /// <inheritdoc/>
            public bool Confirm(string title, string message)
            {
                ++ConfirmationCount;

                return ConfirmationResult;
            }

            /// <inheritdoc/>
            public Task<bool> ConfirmAsync(ApplicationUpdateResult update)
            {
                ++UpdateConfirmationCount;

                LastUpdateConfirmation = update;

                return Task.FromResult(ConfirmationResult);
            }

            /// <inheritdoc/>
            public void ShowError(string title, string message)
            {
                ++ErrorMessageCount;

                LastErrorMessage = message;
            }

            /// <inheritdoc/>
            public void ShowInformation(string title, string message)
            {
            }

            /// <inheritdoc/>
            public IReadOnlyList<string> GetSystemFontFamilies()
            {
                return Array.Empty<string>();
            }

            /// <inheritdoc/>
            public void Save(HardwareMonitorSettings settings)
            {
                ++SettingsSaveCount;
            }

            /// <inheritdoc/>
            public void SaveConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
            {
                ++ConnectionOptionsSaveCount;
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorConnectionProfile> ShowAsync(
                HardwareMonitorConnectionProfile profile,
                bool isNew,
                HardwareMonitorSessionViewModel session,
                IHardwareMonitorClientFactory clientFactory)
            {
                LastConnectionDialogWasForNewProfile = isNew;

                return Task.FromResult(ConnectionDialogResult?.Clone());
            }

            /// <inheritdoc/>
            public Task<InitialConnectionMode?> ShowAsync()
            {
                ++InitialConnectionDialogCount;

                return Task.FromResult(InitialConnectionModeResult);
            }

            /// <inheritdoc/>
            public Task<string> SelectSensorRecordingFolderAsync(CancellationToken cancellationToken)
                => Task.FromResult(SensorRecordingFolder);

            /// <inheritdoc/>
            public Task<HardwareExportOptions> SelectOptionsAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult(SelectedExportOptions);
            }

            /// <inheritdoc/>
            public async Task<bool> SaveExportAsync(
                HardwareExportOptions options,
                SensorScreenshotExportRequest screenshotRequest,
                IHardwareExportSource source,
                CancellationToken cancellationToken)
            {
                var report = await source.CreateReportAsync(options, cancellationToken);

                ++ExportSaveCount;
                ++CreatedReportCount;

                LastReportRequest     = report;
                LastScreenshotRequest = screenshotRequest;

                ExportReportKinds.Add(report.Report.ReportKind);

                SavedHistorySeriesCounts.Add(report.SensorHistories.Length);

                if (options.IncludeSensorHistory)
                {
                    ++HistoryExportCount;
                }

                if (options.IncludeACPITables)
                {
                    await source.GetACPITablesAsync(cancellationToken);

                    ++ACPITableExportCount;
                }

                if (screenshotRequest != null)
                {
                    ++ScreenshotExportCount;
                }

                ExportSaveStarted.TrySetResult();

                return ExportSaveCompletion == null || await ExportSaveCompletion.Task;
            }

            /// <inheritdoc/>
            public Task ShowAsync(IReadOnlyList<RemoteUpdateTarget> targets, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                ++RemoteUpdateDialogCount;

                Assert.HasCount(1, targets);

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task ShowDonationAsync()
            {
                ++DonationDialogCount;

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public void Show(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor)
            {
                LastSensorHistorySession = session;
                LastSensorHistorySensor  = sensor;
            }

            /// <inheritdoc/>
            public void Show(MainWindowViewModel mainWindowViewModel)
            {
            }

            /// <inheritdoc/>
            public void SetThemeMode(ApplicationThemeMode themeMode)
            {
                ThemeMode = themeMode;
            }

            #endregion
        }

        #endregion
    }
}
