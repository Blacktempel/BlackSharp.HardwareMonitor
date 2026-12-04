// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies saved on-screen display preferences and pinned-sensor rows.
    /// </summary>
    [TestClass]
    public sealed class OnScreenDisplayViewModelTests
    {
        #region Public

        /// <summary>
        /// Checks that the overlay settings command passes its display to the dialog service.
        /// Disposing the display disables the command and disposes the service once.
        /// </summary>
        [TestMethod]
        public void OpenSettingsCommandUsesTheOwnedDialogService()
        {
            // Arrange
            var service = new TestDisplaySettingsDialogService();
            using var display = new OnScreenDisplayViewModel(
                new ObservableCollectionEx<HardwareMonitorSessionViewModel>(),
                new HardwareMonitorSettings(),
                new TestSettingsStore(),
                service);

            // Act
            display.OpenSettingsCommand.Execute(null);

            // Assert
            Assert.AreSame(display, service.Display);

            // Act
            display.Dispose();
            display.Dispose();

            // Assert
            Assert.AreEqual(1, service.DisposeCount);

            Assert.IsFalse(display.OpenSettingsCommand.CanExecute(null));
        }

        /// <summary>
        /// Verifies the accessible warning status for both threshold directions.
        /// </summary>
        [TestMethod]
        public void SensorRowReportsActiveWarningDirections()
        {
            // Arrange
            var row = new OnScreenDisplaySensorRow(new OnScreenDisplaySensorReference());

            // Act
            row.Update("Sensor", "12", true, false, true, false);

            // Assert
            Assert.AreEqual(LanguageResources.SensorWarningAboveStatus, row.WarningStatusText);

            // Act
            row.Update("Sensor", "12", true, false, false, true);

            // Assert
            Assert.AreEqual(LanguageResources.SensorWarningBelowStatus, row.WarningStatusText);

            // Act
            row.Update("Sensor", "12", true, false, true, true);

            // Assert
            Assert.AreEqual(
                $"{LanguageResources.SensorWarningAboveStatus}; {LanguageResources.SensorWarningBelowStatus}",
                row.WarningStatusText);

            // Act
            row.Update("Sensor", "12", true, false, false, false);

            // Assert
            Assert.AreEqual(string.Empty, row.WarningStatusText);
        }

        /// <summary>
        /// Verifies that display controls update and persist their settings.
        /// </summary>
        [TestMethod]
        public void DisplayPreferencesAreSaved()
        {
            // Arrange
            var settings = new HardwareMonitorSettings();
            var store    = new TestSettingsStore();

            var sessions = new ObservableCollectionEx<HardwareMonitorSessionViewModel>();
            using var viewModel = new OnScreenDisplayViewModel(sessions, settings, store);

            // Act
            viewModel.IsEnabled    = true;
            viewModel.ClickThrough = true;
            viewModel.AlwaysOnTop  = true;
            viewModel.Opacity      = 0.6;
            viewModel.FontScale    = 1.5;
            viewModel.Width        = 340;
            viewModel.SavePosition(50, 80);

            // Assert
            Assert.IsTrue(settings.OnScreenDisplay.IsEnabled);
            Assert.IsTrue(settings.OnScreenDisplay.ClickThrough);
            Assert.IsTrue(settings.OnScreenDisplay.AlwaysOnTop);

            Assert.AreEqual(0.6, settings.OnScreenDisplay.Opacity);
            Assert.AreEqual(1.5, settings.OnScreenDisplay.FontScale);
            Assert.AreEqual(340, settings.OnScreenDisplay.Width);
            Assert.AreEqual(50, settings.OnScreenDisplay.PositionX);
            Assert.AreEqual(80, settings.OnScreenDisplay.PositionY);
            Assert.AreEqual(18, viewModel.TextFontSize);
            Assert.AreEqual(7, store.SaveCount);

            Assert.IsTrue(viewModel.IsVisible);
            Assert.IsTrue(viewModel.HasNoSensors);
        }

        /// <summary>
        /// Verifies the default topmost and opacity preferences.
        /// </summary>
        [TestMethod]
        public void DefaultDisplayPreferencesAreNotTopmostAndUsePartialOpacity()
        {
            // Arrange
            var settings = new OnScreenDisplaySettings();

            // Act
            var alwaysOnTop = settings.AlwaysOnTop;
            var opacity     = settings.Opacity;

            // Assert
            Assert.IsFalse(alwaysOnTop);

            Assert.AreEqual(0.75, opacity);
        }

        /// <summary>
        /// Verifies that pinned sensors remain visible when their connection is unavailable.
        /// </summary>
        [TestMethod]
        public void UnavailablePinnedSensorCanBeRemoved()
        {
            // Arrange
            var reference = new OnScreenDisplaySensorReference
            {
                ConnectionID = "connection-a",
                HardwareID   = "device-a",
                SensorID     = "sensor-a",
                SensorName   = "Example sensor",
            };

            var settings = new HardwareMonitorSettings
            {
                OnScreenDisplay = new OnScreenDisplaySettings
                {
                    IsEnabled = true,
                    Sensors   = new List<OnScreenDisplaySensorReference> { reference },
                },
            };

            var store = new TestSettingsStore();

            var sessions = new ObservableCollectionEx<HardwareMonitorSessionViewModel>();
            using var viewModel = new OnScreenDisplayViewModel(sessions, settings, store);

            // Assert initial state
            Assert.IsTrue(viewModel.IsVisible);

            Assert.HasCount(1, viewModel.Rows);

            Assert.AreEqual("Example sensor", viewModel.Rows[0].SensorName);

            Assert.IsFalse(viewModel.Rows[0].IsAvailable);

            // Act
            viewModel.RemoveSensorCommand.Execute(viewModel.Rows[0]);

            // Assert removal
            Assert.IsTrue(viewModel.IsVisible);
            Assert.IsTrue(viewModel.HasNoSensors);

            Assert.IsEmpty(viewModel.Rows);
            Assert.IsEmpty(settings.OnScreenDisplay.Sensors);

            Assert.AreEqual(1, store.SaveCount);

            // Act and assert visibility
            viewModel.ToggleVisibilityCommand.Execute(null);

            Assert.IsFalse(viewModel.IsVisible);
        }

        /// <summary>
        /// Verifies that a refresh updates existing sensor rows and hardware groups.
        /// </summary>
        [TestMethod]
        public void RefreshPreservesPinnedRowInstances()
        {
            // Arrange
            var reference = new OnScreenDisplaySensorReference
            {
                ConnectionID = "connection-a",
                HardwareID   = "device-a",
                HardwareName = "Example device",
                SensorID     = "sensor-a",
                SensorName   = "Example sensor",
            };

            var settings = new HardwareMonitorSettings
            {
                OnScreenDisplay = new OnScreenDisplaySettings
                {
                    Sensors = new List<OnScreenDisplaySensorReference> { reference },
                },
            };

            using var viewModel = new OnScreenDisplayViewModel(
                new ObservableCollectionEx<HardwareMonitorSessionViewModel>(),
                settings,
                new TestSettingsStore());

            var row   = viewModel.Rows[0];
            var group = viewModel.Groups[0];

            // Act
            viewModel.RefreshRows();

            // Assert
            Assert.AreSame(row, viewModel.Rows[0]);
            Assert.AreSame(group, viewModel.Groups[0]);
            Assert.AreSame(row, viewModel.Groups[0].Sensors[0]);

            Assert.AreEqual("Example device", group.HardwareName);
        }

        /// <summary>
        /// Verifies nested sensor pins, duplicate suppression and recovery when their source session is reopened.
        /// </summary>
        [TestMethod]
        public async Task PinnedReadingFollowsAvailabilityOfItsLiveConnection()
        {
            // Arrange
            var settings = new HardwareMonitorSettings();
            var client = new TestHardwareMonitorClient
            {
                CurrentSnapshot = new HardwareMonitorSnapshot
                {
                    Hardware =
                    [
                        new HardwareModel
                        {
                            HardwareID   = "parent",
                            HardwareKind = HardwareKind.Other,
                            Name         = "Main board",
                            SubHardware =
                            [
                                new HardwareModel
                                {
                                    HardwareID   = "controller",
                                    HardwareKind = HardwareKind.EmbeddedController,
                                    Name         = "Embedded controller",
                                    Sensors =
                                    [
                                        new SensorModel
                                        {
                                            SensorID   = "temp",
                                            Name       = "Board temperature",
                                            SensorKind = SensorKind.Temperature,
                                            Unit       = "°C",
                                            Value      = 34,
                                        },
                                    ],
                                },
                            ],
                        },
                    ],
                },
            };

            var profile = new HardwareMonitorConnectionProfile { Name = "Test station" };
            using var session = new HardwareMonitorSessionViewModel(
                profile,
                client,
                settings,
                HardwareMonitorSessionKind.Live,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

            session.SetActive(true);
            await session.StartAsync();

            var sessions = new ObservableCollectionEx<HardwareMonitorSessionViewModel>();
            var store    = new TestSettingsStore();
            using var viewModel = new OnScreenDisplayViewModel(sessions, settings, store);

            sessions.Add(session);
            viewModel.SelectedSession = session;

            var sensor = session.Hardware.SelectMany(EnumerateTree).Single(node => node.SensorID == "temp");

            // Act
            viewModel.PinSensorCommand.Execute(sensor);
            viewModel.PinSensorCommand.Execute(sensor);

            var row = viewModel.Rows.Single();
            var pinned = sensor.IsPinnedToOnScreenDisplay;
            var reading = row.ValueText;
            var groupName = viewModel.Groups.Single().HardwareName;
            var pinsAfterRepeatedRequest = settings.OnScreenDisplay.Sensors.Count;

            sessions.Remove(session);

            var unavailable = !row.IsAvailable;
            var oldNodeCleared = !sensor.IsPinnedToOnScreenDisplay;

            sessions.Add(session);

            var restored = row.IsAvailable && sensor.IsPinnedToOnScreenDisplay;
            var restoredRow = viewModel.Rows.Single();

            viewModel.RemoveSensorCommand.Execute(row);

            // Assert
            Assert.IsTrue(pinned);
            Assert.AreEqual(sensor.ValueText, reading);
            Assert.AreEqual("Embedded controller", groupName);
            Assert.AreEqual(1, pinsAfterRepeatedRequest);
            Assert.IsTrue(unavailable);
            Assert.IsTrue(oldNodeCleared);
            Assert.IsTrue(restored);
            Assert.AreSame(row, restoredRow);
            Assert.IsEmpty(settings.OnScreenDisplay.Sensors);
            Assert.IsEmpty(viewModel.Rows);
            Assert.IsEmpty(viewModel.Groups);
            Assert.IsFalse(sensor.IsPinnedToOnScreenDisplay);
            Assert.AreEqual(2, store.SaveCount);
        }

        /// <summary>
        /// Verifies that cancelling a settings draft leaves saved display preferences unchanged.
        /// </summary>
        [TestMethod]
        public void SettingsDraftAppliesOnlyAfterSave()
        {
            // Arrange
            var settings = new HardwareMonitorSettings();
            var store    = new TestSettingsStore();

            using var display = new OnScreenDisplayViewModel(
                new ObservableCollectionEx<HardwareMonitorSessionViewModel>(),
                settings,
                store);

            int closeCount = 0;
            var draft = new OnScreenDisplaySettingsWindowViewModel(display);

            draft.CloseRequested += (_, _) => closeCount++;

            // Assert initial category
            Assert.IsTrue(draft.IsAppearanceCategorySelected);
            Assert.IsFalse(draft.IsWindowCategorySelected);

            // Act
            draft.AlwaysOnTop      = true;
            draft.Opacity          = 0.6;
            draft.Width            = 400;
            draft.HideTitleBar     = true;
            draft.SelectedCategory = draft.Categories[1];

            draft.CancelCommand.Execute(null);

            // Assert
            Assert.IsTrue(draft.IsWindowCategorySelected);

            Assert.AreEqual(OnScreenDisplaySettingsCategory.Window, draft.SelectedCategory.Value);

            Assert.IsFalse(display.AlwaysOnTop);
            Assert.IsTrue(display.IsTitleBarVisible);

            Assert.AreEqual(0.75, display.Opacity);
            Assert.AreEqual(OnScreenDisplaySettings.DefaultWidth, display.Width);
            Assert.AreEqual(0, store.SaveCount);
            Assert.AreEqual(1, closeCount);

            // Act
            var savedDraft = new OnScreenDisplaySettingsWindowViewModel(display)
            {
                AlwaysOnTop  = true,
                Opacity      = 0.6,
                Width        = 400,
                HideTitleBar = true,
            };

            savedDraft.CloseRequested += (_, _) => closeCount++;

            savedDraft.SaveCommand.Execute(null);

            // Assert
            Assert.IsTrue(display.AlwaysOnTop);
            Assert.IsFalse(display.IsTitleBarVisible);
            Assert.IsTrue(settings.OnScreenDisplay.HideTitleBar);

            Assert.AreEqual(0.6, display.Opacity);
            Assert.AreEqual(400, display.Width);
            Assert.AreEqual(4, store.SaveCount);
            Assert.AreEqual(2, closeCount);
        }

        /// <summary>
        /// Verifies the configurable sparkline duration and its positive-value requirement.
        /// </summary>
        [TestMethod]
        public void SparklineDurationAcceptsPositiveIntervals()
        {
            // Arrange
            using var display = new OnScreenDisplayViewModel(
                new ObservableCollectionEx<HardwareMonitorSessionViewModel>(),
                new HardwareMonitorSettings(),
                new TestSettingsStore());

            // Act
            display.SparklineDuration = TimeSpan.FromSeconds(90);

            // Assert
            Assert.AreEqual(TimeSpan.FromSeconds(90), display.SparklineDuration);

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => display.SparklineDuration = TimeSpan.Zero);
        }

        #endregion

        #region Private

        /// <summary>
        /// Enumerates the supplied hardware node and all descendants.
        /// </summary>
        /// <param name="node">The root of the enumerated branch.</param>
        /// <returns>The nodes in depth-first order.</returns>
        private static IEnumerable<HardwareTreeNodeViewModel> EnumerateTree(HardwareTreeNodeViewModel node)
        {
            yield return node;

            // Yield the descendants from each child branch in tree order.
            foreach (var child in node.Children.SelectMany(EnumerateTree))
            {
                yield return child;
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records the supplied display view model and counts disposal requests.
        /// </summary>
        private sealed class TestDisplaySettingsDialogService : IOnScreenDisplaySettingsDialogService
        {
            #region Properties

            /// <summary>
            /// Gets the display passed to the service.
            /// </summary>
            public OnScreenDisplayViewModel Display { get; private set; }

            /// <summary>
            /// Gets the number of disposal requests.
            /// </summary>
            public int DisposeCount { get; private set; }

            #endregion

            #region Public

            /// <summary>
            /// Records the display supplied by the command.
            /// </summary>
            /// <param name="viewModel">The display to record.</param>
            public void Show(OnScreenDisplayViewModel viewModel)
            {
                Display = viewModel;
            }

            /// <summary>
            /// Counts a disposal request.
            /// </summary>
            public void Dispose()
            {
                ++DisposeCount;
            }

            #endregion
        }

        /// <summary>
        /// Counts settings saves requested by the on-screen display.
        /// </summary>
        private sealed class TestSettingsStore : IHardwareMonitorSettingsStore
        {
            #region Properties

            /// <summary>
            /// Gets the number of requested saves.
            /// </summary>
            public int SaveCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Save(HardwareMonitorSettings settings)
            {
                ++SaveCount;
            }

            #endregion
        }

        #endregion
    }
}
