// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using CommunityToolkit.Mvvm.Input;
using System.Net;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.MockData
{
    /// <summary>
    /// Provides the hardware monitor design data implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorDesignData
    {
        #region Fields

        /// <summary>
        /// Identifies the local preview connection used for the sensor warning sample.
        /// </summary>
        private const string LocalPreviewProfileID = "designer-local";

        /// <summary>
        /// Stores the shared main window value state used across component instances.
        /// </summary>
        private static readonly Lazy<MainWindowViewModel> MainWindowValue = new(CreateMainWindowViewModel);

        /// <summary>
        /// Stores the shared connection window value state used across component instances.
        /// </summary>
        private static readonly Lazy<ConnectionWindowViewModel> ConnectionWindowValue = new(CreateConnectionWindowViewModel);

        /// <summary>
        /// Stores the known settings window value entries used by this component.
        /// </summary>
        private static readonly Lazy<SettingsWindowViewModel> SettingsWindowValue = new(CreateSettingsWindowViewModel);

        /// <summary>
        /// Stores the shared remote update window value state used across component instances.
        /// </summary>
        private static readonly Lazy<RemoteUpdateWindowViewModel> RemoteUpdateWindowValue = new(CreateRemoteUpdateWindowViewModel);

        /// <summary>
        /// Stores representative sensor warning rules for the dialog preview.
        /// </summary>
        private static readonly Lazy<SensorWarningWindowViewModel> SensorWarningWindowValue = new(CreateSensorWarningWindowViewModel);

        /// <summary>
        /// Stores representative pinned sensors for the display designer.
        /// </summary>
        private static readonly Lazy<OnScreenDisplayViewModel> OnScreenDisplayValue = new(CreateOnScreenDisplayViewModel);

        /// <summary>
        /// Stores editable display preferences for the settings designer.
        /// </summary>
        private static readonly Lazy<OnScreenDisplaySettingsWindowViewModel> OnScreenDisplaySettingsValue =
            new(() => new OnScreenDisplaySettingsWindowViewModel(OnScreenDisplay));

        #endregion

        #region Properties

        /// <summary>
        /// Gets a sample update with a version and GitHub Markdown release notes.
        /// </summary>
        public static ApplicationUpdateResult ApplicationUpdateWindow => new(
            false,
            LanguageResources.RemoteUpdateAvailableStatus)
        {
            IsUpdateAvailable = true,
            AvailableVersion  = new Version(2, 1, 0),
            ReleaseNotes      = """
                ## What's new

                - **Sensor history** now opens from the sensor context menu.
                - Reports include the current service version.

                > [!NOTE]
                > Existing connection profiles are kept when updating.

                ## Fixes

                | Area | Change |
                | --- | --- |
                | Connections | Improved reconnection after sleep. |
                | Export | Fixed timestamps in `JSON` reports. |

                [Back to what's new](#whats-new)
                """,
        };

        /// <summary>
        /// Gets the connection window.
        /// </summary>
        public static ConnectionWindowViewModel ConnectionWindow => ConnectionWindowValue.Value;

        /// <summary>
        /// Gets the font service.
        /// </summary>
        public static IHardwareMonitorFontService FontService { get; } = new MockHardwareMonitorFontService();

        /// <summary>
        /// Gets the main window.
        /// </summary>
        public static MainWindowViewModel MainWindow => MainWindowValue.Value;

        /// <summary>
        /// Gets representative remote-update data for the Avalonia designer.
        /// </summary>
        public static RemoteUpdateWindowViewModel RemoteUpdateWindow => RemoteUpdateWindowValue.Value;

        /// <summary>
        /// Gets the settings window.
        /// </summary>
        public static SettingsWindowViewModel SettingsWindow => SettingsWindowValue.Value;

        /// <summary>
        /// Gets the sensor warning editor with editable example rules.
        /// </summary>
        public static SensorWarningWindowViewModel SensorWarningWindow => SensorWarningWindowValue.Value;

        /// <summary>
        /// Gets representative sensor groups for the display designer.
        /// </summary>
        public static OnScreenDisplayViewModel OnScreenDisplay => OnScreenDisplayValue.Value;

        /// <summary>
        /// Gets editable display preferences for the settings designer.
        /// </summary>
        public static OnScreenDisplaySettingsWindowViewModel OnScreenDisplaySettings => OnScreenDisplaySettingsValue.Value;

        #endregion

        #region Private

        /// <summary>
        /// Creates connection window view model.
        /// </summary>
        /// <returns>A new connection window view model instance.</returns>
        private static ConnectionWindowViewModel CreateConnectionWindowViewModel()
        {
            var settings = CreateSettings();

            var profile  = settings.ConnectionProfiles.First(item =>
                string.Equals(item.ID, "designer-remote", StringComparison.Ordinal));

            var client   = new MockHardwareMonitorClientFactory().Create(
                profile.ConnectionOptions,
                profile.SubscriptionOptions);

            // The connection editor needs session capabilities, but no discovery or polling loop.
            var session = new HardwareMonitorSessionViewModel(
                profile,
                client,
                settings,
                HardwareMonitorSessionKind.Live,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

            return new ConnectionWindowViewModel(
                session.Profile,
                false,
                session,
                new MockHardwareMonitorClientFactory());
        }

        /// <summary>
        /// Creates main window view model.
        /// </summary>
        /// <returns>A new main window view model instance.</returns>
        private static MainWindowViewModel CreateMainWindowViewModel()
        {
            var viewModel = CreateUnstartedMainWindowViewModel(CreateSettings());

            viewModel.StartAsync().GetAwaiter().GetResult();

            var selectedSession = viewModel.SelectedSession;

            // Select each preview session and favorite its first temperature sensor.
            foreach (var session in viewModel.Sessions)
            {
                viewModel.SelectedSession = session;

                var sensor = EnumeratePreviewNodes(session.Hardware).FirstOrDefault(node =>
                    node.CanFavoriteSensor && node.SensorID == "temperature");

                if (sensor != null)
                {
                    viewModel.Favorites.ToggleSensorCommand.Execute(sensor);
                }
            }

            viewModel.SelectedSession = selectedSession;

            // Expand branches that contain representative designer rows.
            foreach (var hardware in viewModel.Hardware)
            {
                ExpandPreviewBranches(hardware);
            }

            viewModel.Dispose();

            return viewModel;
        }

        /// <summary>
        /// Expands the ancestors of stale readings, fan controls and SMART details in the designer tree.
        /// </summary>
        /// <param name="node">The branch to inspect.</param>
        /// <returns>Whether the branch contains a preview row that should be visible.</returns>
        private static bool ExpandPreviewBranches(HardwareTreeNodeViewModel node)
        {
            bool containsPreviewRow = false;

            // Check each child for preview rows and apply its expansion state.
            foreach (var child in node.Children)
            {
                if (ExpandPreviewBranches(child))
                {
                    containsPreviewRow = true;
                }
            }

            node.IsExpanded = containsPreviewRow;

            return containsPreviewRow || node.IsSensorStale || node.IsFanControl || node.DriveBannerText != null;
        }

        /// <summary>
        /// Enumerates hardware nodes and their descendants for designer sample selection.
        /// </summary>
        /// <param name="nodes">The root nodes to traverse.</param>
        /// <returns>The root nodes and their descendants.</returns>
        private static IEnumerable<HardwareTreeNodeViewModel> EnumeratePreviewNodes(
            IEnumerable<HardwareTreeNodeViewModel> nodes)
        {
            // Walk every hardware branch to locate a representative temperature sensor.
            foreach (var node in nodes)
            {
                yield return node;

                // Yield the descendants of this branch in display order.
                foreach (var child in EnumeratePreviewNodes(node.Children))
                {
                    yield return child;
                }
            }
        }

        /// <summary>
        /// Creates a populated sensor warning editor from the local designer connection.
        /// </summary>
        /// <returns>A sensor warning editor with above and below threshold examples.</returns>
        private static SensorWarningWindowViewModel CreateSensorWarningWindowViewModel()
        {
            var session = MainWindow.Sessions.Single(item =>
                string.Equals(item.Profile.ID, LocalPreviewProfileID, StringComparison.Ordinal));
            var sensor  = EnumeratePreviewNodes(session.Hardware).First(node =>
                node.SensorID == "temperature" && node.SensorHardwareID.EndsWith("/cpu/0", StringComparison.Ordinal));

            var viewModel = new SensorWarningWindowViewModel(session, sensor);

            viewModel.LoadAsync().GetAwaiter().GetResult();

            return viewModel;
        }

        /// <summary>
        /// Creates static main-window presentation state for the designer.
        /// </summary>
        /// <param name="settings">The settings represented in the designer.</param>
        /// <returns>An unstarted main window view model.</returns>
        private static MainWindowViewModel CreateUnstartedMainWindowViewModel(HardwareMonitorSettings settings)
        {
            var settingsStore = new MockHardwareMonitorSettingsStore();
            var clientFactory = new MockHardwareMonitorClientFactory(true);
            var firstProfile  = settings.ConnectionProfiles.FirstOrDefault();

            var firstClient   = firstProfile == null
                ? null
                : clientFactory.Create(firstProfile.ConnectionOptions, firstProfile.SubscriptionOptions);

            return new MainWindowViewModel(
                firstClient,
                new MockApplicationThemeService(),
                new MockSettingsDialogService(),
                new MockHardwareExportService(),
                new MockApplicationUpdateService(),
                settings,
                settingsStore,
                settingsStore,
                FontService,
                clientFactory,
                new MockConnectionDialogService(),
                new MockConfirmationDialogService());
        }

        /// <summary>
        /// Creates remote update window view model.
        /// </summary>
        /// <returns>A new remote update window view model instance.</returns>
        private static RemoteUpdateWindowViewModel CreateRemoteUpdateWindowViewModel()
        {
            var targets = new[]
            {
                new RemoteUpdateTarget(
                    LocalPreviewProfileID,
                    "Local workstation",
                    CreateConnectionOptions(IPAddress.Loopback.ToString(), false)),
                new RemoteUpdateTarget(
                    "designer-linux-server",
                    "Linux server",
                    CreateConnectionOptions("192.168.1.42", true)),
                new RemoteUpdateTarget(
                    "designer-nas",
                    "Storage server",
                    CreateConnectionOptions("storage.example.test", true)),
                new RemoteUpdateTarget(
                    "designer-lab",
                    "Lab workstation",
                    CreateConnectionOptions("10.20.30.45", false)),
            };

            var viewModel = new RemoteUpdateWindowViewModel(
                targets,
                new MockRemoteUpdateClientFactory(),
                CancellationToken.None,
                true);

            viewModel.Targets[0].ApplyStatus(
                new RemoteUpdateStatus
                {
                    State            = RemoteUpdateJobState.UpdateAvailable,
                    Message          = "Version 1.4.0 is available.",
                    CurrentVersion   = "1.3.2",
                    AvailableVersion = "1.4.0",
                });

            // Set the preview target to UpdateAvailable, then apply its download progress.
            viewModel.Targets[1].ApplyStatus(
                new RemoteUpdateStatus
                {
                    State            = RemoteUpdateJobState.UpdateAvailable,
                    Message          = "Version 1.4.0 is available.",
                    CurrentVersion   = "1.3.1",
                    AvailableVersion = "1.4.0",
                });
            viewModel.Targets[1].ApplyStatus(
                new RemoteUpdateStatus
                {
                    State           = RemoteUpdateJobState.Downloading,
                    Message         = "Downloading update package...",
                    ProgressPercent = 68,
                });

            viewModel.Targets[2].ApplyStatus(
                new RemoteUpdateStatus
                {
                    State          = RemoteUpdateJobState.NoUpdate,
                    Message        = "The service is up to date.",
                    CurrentVersion = "1.4.0",
                });

            viewModel.Targets[3].SetFailure(
                new InvalidOperationException("The remote service is currently unreachable."));

            return viewModel;
        }

        /// <summary>
        /// Creates connection options.
        /// </summary>
        /// <param name="host">The host used by the operation.</param>
        /// <param name="useTLS">The use TLS used by the operation.</param>
        /// <returns>A new connection options instance.</returns>
        private static HardwareMonitorConnectionOptions CreateConnectionOptions(string host, bool useTLS)
        {
            return new HardwareMonitorConnectionOptions
            {
                Host                            = host,
                Port                            = HardwareMonitorProtocolDefaults.Port,
                AuthenticationToken             = "designer-token",
                UseTLS                          = useTLS,
                AllowUntrustedServerCertificate = useTLS,
                MaximumConnectionAttempts       = HardwareMonitorConnectionOptions.DefaultMaximumConnectionAttempts,
            };
        }

        /// <summary>
        /// Creates profile.
        /// </summary>
        /// <param name="id">The stable identifier associated with the target object.</param>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <param name="host">The host used by the operation.</param>
        /// <param name="useTLS">The use TLS used by the operation.</param>
        /// <param name="updateInterval">The update interval used by the operation.</param>
        /// <param name="rediscoveryInterval">The rediscovery interval used by the operation.</param>
        /// <returns>A new profile instance.</returns>
        private static HardwareMonitorConnectionProfile CreateProfile(
            string id,
            string name,
            string host,
            bool useTLS,
            TimeSpan updateInterval,
            TimeSpan? rediscoveryInterval)
        {
            return new HardwareMonitorConnectionProfile
            {
                ID                  = id,
                Name                = name,
                ConnectionOptions   = CreateConnectionOptions(host, useTLS),
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                {
                    UpdateInterval      = updateInterval,
                    RediscoveryInterval = rediscoveryInterval,
                    HardwareOptions     = new HardwareMonitorHardwareOptions(),
                },
            };
        }

        /// <summary>
        /// Creates settings.
        /// </summary>
        /// <returns>A new settings instance.</returns>
        private static HardwareMonitorSettings CreateSettings()
        {
            var localProfile = CreateProfile(
                LocalPreviewProfileID,
                "Local workstation",
                IPAddress.Loopback.ToString(),
                false,
                TimeSpan.FromSeconds(1),
                null);

            var remoteProfile = CreateProfile(
                "designer-remote",
                "Linux server",
                "192.168.1.42",
                true,
                TimeSpan.FromSeconds(2),
                null);

            var windowsTestProfile = CreateProfile(
                "designer-windows-test",
                "Windows Test",
                "windows-test.invalid",
                false,
                TimeSpan.FromSeconds(1),
                null);

            windowsTestProfile.ConnectionOptions.MaximumConnectionAttempts = 1;

            return new HardwareMonitorSettings
            {
                FontFamily                          = FontService.GlobalFontFamily,
                FontSize                            = FontService.GlobalFontSize,
                InactiveTabUpdateIntervalMultiplier = 5,
                PingCycleInterval                   = 5,
                ProgressIndicatorDelay              = TimeSpan.FromMinutes(1),
                ServiceReconnectInterval            = TimeSpan.FromMinutes(1),
                SelectedConnectionProfileID         = localProfile.ID,
                ConnectionProfiles                  =
                [
                    localProfile,
                    remoteProfile,
                    windowsTestProfile,
                ],
            };
        }

        /// <summary>
        /// Creates settings window view model.
        /// </summary>
        /// <returns>A new settings window view model instance.</returns>
        private static SettingsWindowViewModel CreateSettingsWindowViewModel()
        {
            var settings = CreateSettings();

            // Settings only reads application preferences; connection sessions add no preview value.
            settings.ConnectionProfiles.Clear();

            using var mainWindow = CreateUnstartedMainWindowViewModel(settings);

            return new SettingsWindowViewModel(
                mainWindow,
                new MockApplicationRestartService(),
                new MockSettingsDirectoryService());
        }

        /// <summary>
        /// Creates pinned hardware groups and readings for the display designer.
        /// </summary>
        /// <returns>A display view model with sample sensor readings.</returns>
        private static OnScreenDisplayViewModel CreateOnScreenDisplayViewModel()
        {
            var settings = new HardwareMonitorSettings
            {
                OnScreenDisplay = new OnScreenDisplaySettings
                {
                    IsEnabled = true,
                    Sensors = new List<OnScreenDisplaySensorReference>
                    {
                        new() { ConnectionID = "designer", HardwareID = "cpu", HardwareName = "Example processor"   , HardwareKind = HardwareKind.CPU, SensorID = "temperature", SensorName = "Package temperature" },
                        new() { ConnectionID = "designer", HardwareID = "cpu", HardwareName = "Example processor"   , HardwareKind = HardwareKind.CPU, SensorID = "load"       , SensorName = "Total load"          },
                        new() { ConnectionID = "designer", HardwareID = "psu", HardwareName = "Example power supply", HardwareKind = HardwareKind.PSU, SensorID = "voltage"    , SensorName = "+12 V"               },
                    },
                },
            };

            var display = new OnScreenDisplayViewModel(
                new ObservableCollectionEx<HardwareMonitorSessionViewModel>(),
                settings,
                new MockHardwareMonitorSettingsStore());
            var nowUtc = DateTime.UtcNow;

            display.Rows[0].Update("Package temperature", "63 °C", true, false, false, false);
            display.Rows[0].UpdateHistory(new[]
            {
                new SensorHistorySample(nowUtc.AddSeconds(-45), 57),
                new SensorHistorySample(nowUtc.AddSeconds(-30), 61),
                new SensorHistorySample(nowUtc.AddSeconds(-15), 60),
                new SensorHistorySample(nowUtc, 63),
            }, nowUtc);

            display.Rows[1].Update("Total load", "42 %", true, false, false, false);
            display.Rows[1].UpdateHistory(new[]
            {
                new SensorHistorySample(nowUtc.AddSeconds(-45), 20),
                new SensorHistorySample(nowUtc.AddSeconds(-30), 48),
                new SensorHistorySample(nowUtc.AddSeconds(-15), 35),
                new SensorHistorySample(nowUtc, 42),
            }, nowUtc);

            display.Rows[2].Update("+12 V", "12.08 V", true, false, false, false);
            display.Rows[2].UpdateHistory(new[]
            {
                new SensorHistorySample(nowUtc.AddSeconds(-45), 12.04),
                new SensorHistorySample(nowUtc.AddSeconds(-30), 12.09),
                new SensorHistorySample(nowUtc.AddSeconds(-15), 12.07),
                new SensorHistorySample(nowUtc, 12.08),
            }, nowUtc);

            return display;
        }

        #endregion
    }
}
