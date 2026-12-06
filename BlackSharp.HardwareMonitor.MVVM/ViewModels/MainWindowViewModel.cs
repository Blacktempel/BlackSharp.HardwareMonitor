// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.MVVM.Events;
using BlackSharp.MVVM.Theming;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Manages connection tabs, hardware presentation and client-wide settings for the main window.
    /// </summary>
    public sealed class MainWindowViewModel : ViewModelBase, IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="MainWindowViewModel"/> class.
        /// </summary>
        /// <param name="hardwareMonitorClient">The client for the first configured connection.</param>
        /// <param name="themeService">The service that applies the selected application theme.</param>
        /// <param name="settingsDialogService">The service that opens client settings.</param>
        /// <param name="hardwareExportService">The service that saves hardware reports and screenshots.</param>
        /// <param name="updateService">The service that checks for application updates.</param>
        /// <param name="settings">The persisted client preferences and connection profiles.</param>
        /// <param name="settingsStore">The store that persists client preferences.</param>
        /// <param name="connectionOptionsStore">The store for local service connection options.</param>
        /// <param name="fontService">The service that applies global font settings.</param>
        /// <param name="clientFactory">The factory for additional connection clients.</param>
        /// <param name="connectionDialogService">The dialog for adding and editing connections.</param>
        /// <param name="confirmationDialogService">The dialog for confirming service and tab actions.</param>
        /// <param name="remoteUpdateDialogService">The dialog for remote service updates.</param>
        /// <param name="initialConnectionDialogService">The one-time initial connection dialog service.</param>
        /// <param name="initialLocalProfile">The local profile offered by the initial connection dialog.</param>
        /// <param name="messageDialogService">The service that presents information and error messages.</param>
        /// <param name="donationDialogService">The service that opens the donation reminder.</param>
        /// <param name="sensorHistoryDialogService">The service that displays live or imported sensor history.</param>
        /// <param name="sensorWarningDialogService">The service that edits warning rules for a live sensor.</param>
        /// <param name="applicationUpdateDialogService">The dialog that presents release notes and confirms an application update.</param>
        /// <param name="hardwareTreeExpansionStatePath">The state-file path for connection expansion paths. A blank value disables persistence.</param>
        /// <param name="onScreenDisplaySettingsDialogService">The on-screen display settings dialog service, if available.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="themeService"/> is <see langword="null"/>.
        /// </exception>
        public MainWindowViewModel(
            IConfigurableHardwareMonitorClient hardwareMonitorClient,
            IApplicationThemeService themeService,
            ISettingsDialogService settingsDialogService,
            IHardwareExportService hardwareExportService,
            IApplicationUpdateService updateService,
            HardwareMonitorSettings settings,
            IHardwareMonitorSettingsStore settingsStore,
            IHardwareMonitorConnectionOptionsStore connectionOptionsStore,
            IHardwareMonitorFontService fontService,
            IHardwareMonitorClientFactory clientFactory = null,
            IConnectionDialogService connectionDialogService = null,
            IConfirmationDialogService confirmationDialogService = null,
            IRemoteUpdateDialogService remoteUpdateDialogService = null,
            IInitialConnectionDialogService initialConnectionDialogService = null,
            HardwareMonitorConnectionProfile initialLocalProfile = null,
            IMessageDialogService messageDialogService = null,
            IDonationDialogService donationDialogService = null,
            ISensorHistoryDialogService sensorHistoryDialogService = null,
            ISensorWarningDialogService sensorWarningDialogService = null,
            IApplicationUpdateDialogService applicationUpdateDialogService = null,
            string hardwareTreeExpansionStatePath = null,
            IOnScreenDisplaySettingsDialogService onScreenDisplaySettingsDialogService = null)
        {
            // Store dependencies and wrap the client settings store if it needs favorite tracking.
            _themeService                   = themeService           ?? throw new ArgumentNullException(nameof(themeService          ));
            _settingsDialogService          = settingsDialogService  ?? throw new ArgumentNullException(nameof(settingsDialogService ));
            _hardwareExportService          = hardwareExportService  ?? throw new ArgumentNullException(nameof(hardwareExportService ));
            _updateService                  = updateService          ?? throw new ArgumentNullException(nameof(updateService         ));
            _settings                       = settings               ?? throw new ArgumentNullException(nameof(settings              ));
            _settingsStore                  = settingsStore as FavoriteTrackingSettingsStore ?? new FavoriteTrackingSettingsStore(settingsStore, _settings);
            _connectionOptionsStore         = connectionOptionsStore ?? throw new ArgumentNullException(nameof(connectionOptionsStore));
            _connectionDialogService        = connectionDialogService;
            _confirmationDialogService      = confirmationDialogService;
            _fontService                    = fontService            ?? throw new ArgumentNullException(nameof(fontService           ));
            _clientFactory                  = clientFactory;
            _remoteUpdateDialogService      = remoteUpdateDialogService;
            _initialConnectionDialogService = initialConnectionDialogService;
            _initialLocalProfile            = initialLocalProfile?.Clone();
            _messageDialogService           = messageDialogService;
            _donationDialogService          = donationDialogService;
            _sensorHistoryDialogService     = sensorHistoryDialogService;
            _sensorWarningDialogService     = sensorWarningDialogService;
            _applicationUpdateDialogService = applicationUpdateDialogService;

            _hardwareTreeExpansionStateStore = string.IsNullOrWhiteSpace(hardwareTreeExpansionStatePath)
                ? null
                : new HardwareTreeExpansionStateStore(hardwareTreeExpansionStatePath);

            NormalizeProfiles();

            OnScreenDisplay = new OnScreenDisplayViewModel(Sessions, _settings, _settingsStore, onScreenDisplaySettingsDialogService);
            Favorites       = new FavoriteSensorsViewModel(Sessions, _settings, _sensorHistoryDialogService);
            Search          = new HardwareSearchViewModel();

            Search.HardwareViewRequested += (_, _) => Favorites.ShowHardwareCommand.Execute(null);

            _favoriteSaveScheduler = new FavoriteSettingsSaveScheduler();

            _favoriteSaveScheduler.SaveRequested += SaveChangedFavorites;
            Favorites             .SaveRequested += OnFavoriteSaveRequested;

            FontFamilies = _fontService.GetSystemFontFamilies();

            SetSystemThemeCommand = new RelayCommand(() => SetThemeMode(ApplicationThemeMode.System));
            SetLightThemeCommand  = new RelayCommand(() => SetThemeMode(ApplicationThemeMode.Light ));
            SetDarkThemeCommand   = new RelayCommand(() => SetThemeMode(ApplicationThemeMode.Dark  ));

            OpenSettingsCommand         = new RelayCommand     (() => _settingsDialogService.Show(this), () => !IsBusy);
            OpenDonationReminderCommand = new AsyncRelayCommand(
                OpenDonationReminderAsync,
                () => !IsBusy && _donationDialogService != null);
            CheckForUpdatesCommand      = new AsyncRelayCommand(CheckForUpdatesAsync, () => !IsBusy);

            AddSystemCommand          = new AsyncRelayCommand                                 (AddSystemAsync         , CanAddSystem         );
            CloseSessionCommand       = new RelayCommand<HardwareMonitorSessionViewModel>     (ConfirmAndCloseSession , CanCloseSession      );
            EditConnectionCommand     = new AsyncRelayCommand<HardwareMonitorSessionViewModel>(EditConnectionAsync    , CanEditConnection    );
            ReorderSessionCommand     = new RelayCommand<ItemReorderRequestedEventArgs>       (ReorderSession                                );

            MoveSelectedSessionLeftCommand  = new RelayCommand(() => MoveSelectedSession(-1));
            MoveSelectedSessionRightCommand = new RelayCommand(() => MoveSelectedSession( 1));

            RetryConnectionCommand    = new RelayCommand                                      (RetryConnection        , CanRetryConnection   );
            RestartServiceCommand     = new AsyncRelayCommand                                 (RestartServiceAsync    , CanRestartService    );
            ShutdownServiceCommand    = new AsyncRelayCommand                                 (ShutdownServiceAsync   , CanShutdownService   );
            ShowSensorHistoryCommand  = new RelayCommand<HardwareTreeNodeViewModel>           (ShowSensorHistory      , CanShowSensorHistory );
            ShowSensorWarningsCommand = new AsyncRelayCommand<HardwareTreeNodeViewModel>      (ShowSensorWarningsAsync, CanShowSensorWarnings);
            NavigateToFavoriteCommand = new RelayCommand<FavoriteSensorRowViewModel>          (NavigateToFavorite                            );

            ExportCommand                = new AsyncRelayCommand<HardwareMonitorSessionViewModel>(SaveExportAsync           , CanSaveHardwareReport   );
            ToggleSensorRecordingCommand = new AsyncRelayCommand                                 (ToggleSensorRecordingAsync, CanToggleSensorRecording);

            // Set the initial theme mode and update the theme state based on the settings.
            _themeService.SetThemeMode(_settings.ThemeMode);
            UpdateThemeState();
            RefreshSpecialEffect();

            var useInitialClient = hardwareMonitorClient != null;

            // Create live sessions for enabled profiles from the supplied client or the client factory.
            foreach (var profile in _settings.ConnectionProfiles.Where(item => item.IsEnabled))
            {
                var client = useInitialClient
                    ? hardwareMonitorClient
                    : _clientFactory?.Create(
                        profile.ConnectionOptions,
                        HardwareMonitorConnectionProfileNormalizer.GetSubscriptionOptions(profile));

                useInitialClient = false;

                if (client != null)
                {
                    AddSession(profile, client, HardwareMonitorSessionKind.Live);
                }
            }

            SelectedSession = Sessions.Find(session => string.Equals(session.ID, _settings.SelectedConnectionProfileID, StringComparison.OrdinalIgnoreCase))
                           ?? Sessions.FirstOrDefault();

            Culture.Changed += OnCultureChanged;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Presents the version and release notes for application update confirmation.
        /// </summary>
        private readonly IApplicationUpdateDialogService                 _applicationUpdateDialogService;

        /// <summary>
        /// Cancels connection, export, update, and animation work during window disposal.
        /// </summary>
        private readonly CancellationTokenSource                         _cancellationTokenSource = new();

        /// <summary>
        /// Confirms connection closure and monitoring service actions.
        /// </summary>
        private readonly IConfirmationDialogService                      _confirmationDialogService;

        /// <summary>
        /// Opens the connection editor for new and existing profiles.
        /// </summary>
        private readonly IConnectionDialogService                        _connectionDialogService;

        /// <summary>
        /// Opens the donation reminder from the main window.
        /// </summary>
        private readonly IDonationDialogService                          _donationDialogService;

        /// <summary>
        /// Contains the scheduler for delayed favorite settings writes.
        /// </summary>
        private readonly FavoriteSettingsSaveScheduler                   _favoriteSaveScheduler;

        /// <summary>
        /// Persists local service connection options after profile edits.
        /// </summary>
        private readonly IHardwareMonitorConnectionOptionsStore          _connectionOptionsStore;

        /// <summary>
        /// Creates transport clients for configured connections.
        /// </summary>
        private readonly IHardwareMonitorClientFactory                   _clientFactory;

        /// <summary>
        /// Applies font preferences and supplies installed font families.
        /// </summary>
        private readonly IHardwareMonitorFontService                     _fontService;

        /// <summary>
        /// Saves hardware reports and sensor screenshots.
        /// </summary>
        private readonly IHardwareExportService                          _hardwareExportService;

        /// <summary>
        /// Contains the optional store for connection-specific expansion paths.
        /// </summary>
        private readonly HardwareTreeExpansionStateStore                 _hardwareTreeExpansionStateStore;

        /// <summary>
        /// Contains the expansion-state tracker for the selected connection.
        /// </summary>
        private HardwareTreeExpansionStateTracker                        _hardwareTreeExpansionStateTracker;

        /// <summary>
        /// Displays update-check results and errors.
        /// </summary>
        private readonly IMessageDialogService                           _messageDialogService;

        /// <summary>
        /// Opens the history of a live or imported sensor.
        /// </summary>
        private readonly ISensorHistoryDialogService                     _sensorHistoryDialogService;

        /// <summary>
        /// Opens service warning rules for a live sensor.
        /// </summary>
        private readonly ISensorWarningDialogService                     _sensorWarningDialogService;

        /// <summary>
        /// Holds the client preferences and connection profiles shown by this window.
        /// </summary>
        private readonly HardwareMonitorSettings                         _settings;

        /// <summary>
        /// Opens the settings dialog with this view model as its source.
        /// </summary>
        private readonly ISettingsDialogService                          _settingsDialogService;

        /// <summary>
        /// Persists changes to client preferences and connection profiles.
        /// </summary>
        private readonly FavoriteTrackingSettingsStore                   _settingsStore;

        /// <summary>
        /// Applies the chosen system, light, or dark theme.
        /// </summary>
        private readonly IApplicationThemeService                        _themeService;

        /// <summary>
        /// Checks for application updates on request.
        /// </summary>
        private readonly IApplicationUpdateService                       _updateService;

        /// <summary>
        /// Presents update options for connected remote services.
        /// </summary>
        private readonly IRemoteUpdateDialogService                      _remoteUpdateDialogService;

        /// <summary>
        /// Stores the one-time initial connection dialog service.
        /// </summary>
        private readonly IInitialConnectionDialogService                 _initialConnectionDialogService;

        /// <summary>
        /// Stores the local profile offered during initial setup.
        /// </summary>
        private readonly HardwareMonitorConnectionProfile                _initialLocalProfile;

        /// <summary>
        /// Supplies the hardware tree for the empty-tab state.
        /// </summary>
        private readonly ObservableCollectionEx<HardwareTreeNodeViewModel> _emptyHardware = new();

        /// <summary>
        /// Stores warning identifiers already observed in the selected session.
        /// </summary>
        private readonly HashSet<string>        _observedActiveWarningIDs = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Contains the latest message sent to the accessibility live region.
        /// </summary>
        private string                          _accessibilityAnnouncement = string.Empty;

        /// <summary>
        /// Contains the last connection failure announced for the selected session.
        /// </summary>
        private string                          _lastAnnouncedConnectionFailure = string.Empty;

        /// <summary>
        /// Tracks whether window resources have been released.
        /// </summary>
        private bool                            _disposed;

        private bool                            _isBusy;

        private bool                            _isDarkTheme;

        private bool                            _isLightTheme;

        private bool                            _isSystemTheme;

        private SpecialEffectKind               _activeSpecialEffect;

        /// <summary>
        /// Prevents concurrent startup of connection sessions.
        /// </summary>
        private bool                            _starting;

        /// <summary>
        /// Tracks whether initial connection startup has completed.
        /// </summary>
        private bool                            _started;

        private HardwareMonitorSessionViewModel _selectedSession;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the open connection and imported-data tabs in display order.
        /// </summary>
        public ObservableCollectionEx<HardwareMonitorSessionViewModel> Sessions { get; } = new();

        /// <summary>
        /// Gets the process CPU readings collected during an attached debugging session.
        /// </summary>
        public DebuggerCpuUsageViewModel CpuUsageDiagnostics { get; } = new();

        /// <summary>
        /// Gets the pinned live-sensor display state.
        /// </summary>
        public OnScreenDisplayViewModel OnScreenDisplay { get; }

        /// <summary>
        /// Gets the saved sensors and commands for the favorites view.
        /// </summary>
        public FavoriteSensorsViewModel Favorites { get; }

        /// <summary>
        /// Gets a value indicating whether at least one connection is configured.
        /// </summary>
        public bool HasConnections => Sessions.Count > 0;

        /// <summary>
        /// Gets whether the connection list is empty.
        /// </summary>
        public bool HasNoConnections => Sessions.Count == 0;

        /// <summary>
        /// Gets the hardware tree of the selected tab.
        /// </summary>
        public ObservableCollectionEx<HardwareTreeNodeViewModel> Hardware => SelectedSession?.Hardware ?? _emptyHardware;

        /// <summary>
        /// Gets provider detection results for the selected connection.
        /// </summary>
        public IReadOnlyList<ProviderDetectionStatusViewModel> ProviderDetectionStatuses =>
            SelectedSession?.ProviderDetectionStatuses ?? Array.Empty<ProviderDetectionStatusViewModel>();

        /// <summary>
        /// Gets the compact provider detection status for the selected connection.
        /// </summary>
        public string DetectionStatusText => SelectedSession?.DetectionStatusText ?? LanguageResources.DetectionNoData;

        /// <summary>
        /// Gets whether the selected connection reported provider detection problems.
        /// </summary>
        public bool HasDetectionWarnings => SelectedSession?.DetectionWarningCount > 0;

        /// <summary>
        /// Gets whether the selected connection has no active provider diagnostic data.
        /// </summary>
        public bool HasNoProviderDetectionData => SelectedSession?.HasProviderDetectionData != true;

        /// <summary>
        /// Gets whether the selected connection has provider results with no reported problem.
        /// </summary>
        public bool HasDetectionResultsWithoutWarnings =>
            SelectedSession?.HasSuccessfulProviderDetection == true && !HasDetectionWarnings;

        /// <summary>
        /// Gets whether detection has neither a completed result nor a reported problem.
        /// </summary>
        public bool HasNeutralDetectionStatus => !HasDetectionResultsWithoutWarnings && !HasDetectionWarnings;

        /// <summary>
        /// Gets the search state for the selected connection's hardware tree.
        /// </summary>
        public HardwareSearchViewModel Search { get; }

        /// <summary>
        /// Gets the command that opens the connection editor for a new system.
        /// </summary>
        public IAsyncRelayCommand AddSystemCommand { get; }

        /// <summary>
        /// Gets the command that checks for application updates.
        /// </summary>
        public IAsyncRelayCommand CheckForUpdatesCommand { get; }

        /// <summary>
        /// Gets the command that closes a tab, confirming live connections.
        /// </summary>
        public IRelayCommand<HardwareMonitorSessionViewModel> CloseSessionCommand { get; }

        /// <summary>
        /// Gets the command that edits a live connection profile.
        /// </summary>
        public IAsyncRelayCommand<HardwareMonitorSessionViewModel> EditConnectionCommand { get; }

        /// <summary>
        /// Gets the installed font families available for client settings.
        /// </summary>
        public IReadOnlyList<string> FontFamilies { get; }

        /// <summary>
        /// Gets the local hardware-category order shared by all connection tabs.
        /// </summary>
        public IReadOnlyList<HardwareKind> HardwareDisplayOrder =>
            _settings.HardwareDisplayOrder?.AsReadOnly() ?? HardwareKindDisplayOrder.Default;

        /// <summary>
        /// Gets the command that opens client settings.
        /// </summary>
        public IRelayCommand OpenSettingsCommand { get; }

        /// <summary>
        /// Gets the command that opens the donation reminder dialog.
        /// </summary>
        public IAsyncRelayCommand OpenDonationReminderCommand { get; }

        /// <summary>
        /// Gets the command that applies a tab drag-and-drop move.
        /// </summary>
        public IRelayCommand<ItemReorderRequestedEventArgs> ReorderSessionCommand { get; }

        /// <summary>
        /// Gets the command that moves the selected tab one position left.
        /// </summary>
        public IRelayCommand MoveSelectedSessionLeftCommand { get; }

        /// <summary>
        /// Gets the command that moves the selected tab one position right.
        /// </summary>
        public IRelayCommand MoveSelectedSessionRightCommand { get; }

        /// <summary>
        /// Gets the command that retries the selected connection.
        /// </summary>
        public IRelayCommand RetryConnectionCommand { get; }

        /// <summary>
        /// Gets the command that restarts the selected monitoring service.
        /// </summary>
        public IAsyncRelayCommand RestartServiceCommand { get; }

        /// <summary>
        /// Gets the command that shuts down the selected monitoring service.
        /// </summary>
        public IAsyncRelayCommand ShutdownServiceCommand { get; }

        /// <summary>
        /// Gets the command that opens the history of a live or imported sensor.
        /// </summary>
        public IRelayCommand<HardwareTreeNodeViewModel> ShowSensorHistoryCommand { get; }

        /// <summary>
        /// Gets the command that opens service warning rules for a live sensor.
        /// </summary>
        public IAsyncRelayCommand<HardwareTreeNodeViewModel> ShowSensorWarningsCommand { get; }

        /// <summary>
        /// Gets the command that selects a favorite's sensor in its connection's hardware tree.
        /// </summary>
        public IRelayCommand<FavoriteSensorRowViewModel> NavigateToFavoriteCommand { get; }

        /// <summary>
        /// Gets the command that opens the export selection dialog for a connection.
        /// </summary>
        public IAsyncRelayCommand<HardwareMonitorSessionViewModel> ExportCommand { get; }

        /// <summary>
        /// Gets the command that starts or stops sensor recording on the selected live tab.
        /// </summary>
        public IAsyncRelayCommand ToggleSensorRecordingCommand { get; }

        /// <summary>
        /// Gets whether the selected tab is a live session.
        /// </summary>
        public bool ShowSensorRecording => SelectedSession?.IsLive == true;

        /// <summary>
        /// Gets whether the selected session is accepting snapshots for recording.
        /// </summary>
        public bool IsSensorRecording => SelectedSession?.IsSensorRecording == true;

        /// <summary>
        /// Gets the localized stop label during capture and the start label otherwise.
        /// </summary>
        public string SensorRecordingButtonText => IsSensorRecording
            ? LanguageResources.SensorRecordingStop
            : LanguageResources.SensorRecordingStart;

        /// <summary>
        /// Gets the command that applies the dark theme.
        /// </summary>
        public IRelayCommand SetDarkThemeCommand { get; }

        /// <summary>
        /// Gets the command that applies the light theme.
        /// </summary>
        public IRelayCommand SetLightThemeCommand { get; }

        /// <summary>
        /// Gets the command that follows the system theme.
        /// </summary>
        public IRelayCommand SetSystemThemeCommand { get; }

        /// <summary>
        /// Gets or sets the selected connection session, or <see langword="null"/> when none is selected.
        /// </summary>
        /// <remarks>With persistence enabled, changing the selection saves the previous session's expansion paths
        /// and attaches a tracker to the new session, if present.</remarks>
        public HardwareMonitorSessionViewModel SelectedSession
        {
            get => _selectedSession;
            set
            {
                if (ReferenceEquals(_selectedSession, value))
                {
                    return;
                }

                SaveAndReleaseHardwareTreeExpansionState();

                if (_selectedSession != null)
                {
                    _selectedSession.SetActive(false);

                    _selectedSession.PropertyChanged -= OnSelectedSessionPropertyChanged;
                }

                _selectedSession                = value;
                Favorites.SelectedSession       = value;
                OnScreenDisplay.SelectedSession = value;

                CpuUsageDiagnostics.SelectSession(value);

                _observedActiveWarningIDs.Clear();
                _lastAnnouncedConnectionFailure = string.Empty;

                if (_selectedSession != null)
                {
                    if (_hardwareTreeExpansionStateStore != null)
                    {
                        _hardwareTreeExpansionStateTracker = new HardwareTreeExpansionStateTracker(
                            _selectedSession.Hardware, _hardwareTreeExpansionStateStore, _selectedSession.ID);
                    }

                    _observedActiveWarningIDs.UnionWith(_selectedSession.ActiveSensorWarningRuleIDs);

                    // Subscribe to the selected session's property changes and activate it.
                    _selectedSession.PropertyChanged += OnSelectedSessionPropertyChanged;
                    _selectedSession.SetActive(true);

                    Favorites.RefreshTreeMarkers(_selectedSession);

                    // Save the profile ID when the selected session is live.
                    if (_selectedSession.IsLive)
                    {
                        _settings.SelectedConnectionProfileID = _selectedSession.ID;

                        SaveSettings();
                    }
                }
                else
                {
                    _settings.SelectedConnectionProfileID = string.Empty;
                }

                OnPropertyChanged();

                Search.SetHardware(Hardware);

                NotifySelectedSessionProperties();
            }
        }

        /// <summary>
        /// Gets the localized message shown during a blocking operation.
        /// </summary>
        public string BusyMessage => LanguageResources.BusyMessage;

        /// <summary>
        /// Gets the latest significant status message for assistive technology.
        /// </summary>
        public string AccessibilityAnnouncement
        {
            get => _accessibilityAnnouncement;
            private set => SetField(ref _accessibilityAnnouncement, value);
        }

        /// <summary>
        /// Gets the selected connection's status or the empty-window message.
        /// </summary>
        public string StatusText => SelectedSession?.StatusText ?? LanguageResources.NoConnectionsMessage;

        /// <summary>
        /// Gets the recording message or the selected connection's status with available service CPU usage.
        /// </summary>
        /// <remarks>A disconnected session displays its connection status during capture.</remarks>
        public string StatusBarText
        {
            get
            {
                var session = SelectedSession;

                var status = !string.IsNullOrEmpty(session?.SensorRecordingStatusText) && (!session.IsSensorRecording || session.IsConnected)
                    ? session.SensorRecordingStatusText
                    : StatusText;

                var cpuUsage = CpuUsageDiagnostics.ServiceCpuUsageText;

                if (cpuUsage.Length == 0)
                {
                    return status;
                }

                var serviceUsage = $"CPU: {cpuUsage}";

                return string.IsNullOrEmpty(status) ? serviceUsage : $"{status} · {serviceUsage}";
            }
        }

        /// <summary>
        /// Gets the operating system description of the selected connection.
        /// </summary>
        public string OperatingSystemDescription => SelectedSession?.OperatingSystemDescription ?? string.Empty;

        /// <summary>
        /// Gets a value indicating whether the selected connection provides an operating system description.
        /// </summary>
        public bool HasOperatingSystemDescription => SelectedSession?.HasOperatingSystemDescription == true;

        /// <summary>
        /// Gets a value indicating whether the selected connection exhausted its reconnect attempts.
        /// </summary>
        public bool IsReconnectLimitReached => SelectedSession?.IsReconnectLimitReached == true;

        /// <summary>
        /// Gets whether the selected connection has visible progress.
        /// </summary>
        public bool IsProgressVisible => SelectedSession?.IsProgressVisible == true;

        /// <summary>
        /// Gets whether the selected session permits a service restart.
        /// </summary>
        public bool CanRestartSelectedService => SelectedSession?.CanRestartService == true;

        /// <summary>
        /// Gets whether the selected session permits a service shutdown.
        /// </summary>
        public bool CanShutdownSelectedService => SelectedSession?.CanShutdownService == true;

        /// <summary>
        /// Gets or sets whether the selected connection includes hidden sensors.
        /// </summary>
        public bool ShowHiddenSensors
        {
            get => SelectedSession?.Profile.SubscriptionOptions?.IncludeHiddenSensors == true;
            set => ApplyHardwareSettings(value, HardwareOptions);
        }

        /// <summary>
        /// Gets whether a main-window operation is in progress.
        /// </summary>
        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (SetField(ref _isBusy, value))
                {
                    AccessibilityAnnouncement = value ? BusyMessage : string.Empty;

                    NotifyCommandStates();
                }
            }
        }

        /// <summary>
        /// Gets whether the dark theme is active.
        /// </summary>
        public bool IsDarkTheme
        {
            get => _isDarkTheme;
            private set => SetField(ref _isDarkTheme, value);
        }

        /// <summary>
        /// Gets whether the light theme is active.
        /// </summary>
        public bool IsLightTheme
        {
            get => _isLightTheme;
            private set => SetField(ref _isLightTheme, value);
        }

        /// <summary>
        /// Gets whether the application follows the system theme.
        /// </summary>
        public bool IsSystemTheme
        {
            get => _isSystemTheme;
            private set => SetField(ref _isSystemTheme, value);
        }

        /// <summary>
        /// Gets the preferred application font family.
        /// </summary>
        public string                         FontFamily                          => _settings.FontFamily;

        /// <summary>
        /// Gets the preferred application font size.
        /// </summary>
        public double                         FontSize                            => _settings.FontSize;

        /// <summary>
        /// Gets the normalized language selected for the client.
        /// </summary>
        public string                         Language                            => Culture.Normalize(_settings.Language);

        /// <summary>
        /// Gets whether the service tray is enabled for the current user.
        /// </summary>
        public bool                           EnableTrayIcon                      => _settings.EnableTrayIcon;

        /// <summary>
        /// Gets whether the tray closes when its service shuts down normally.
        /// </summary>
        public bool                           CloseTrayOnServiceShutdown          => _settings.CloseTrayOnServiceShutdown;

        /// <summary>
        /// Gets whether the service tray starts when the current user signs in.
        /// </summary>
        public bool                           StartTrayAtLogin                    => _settings.StartTrayAtLogin;

        /// <summary>
        /// Gets the selected connection's hardware discovery options.
        /// </summary>
        public HardwareMonitorHardwareOptions HardwareOptions =>
            HardwareMonitorHardwareOptions.CloneOrDefault(SelectedSession?.Profile.SubscriptionOptions?.HardwareOptions);

        /// <summary>
        /// Gets the refresh interval multiplier applied to background tabs.
        /// </summary>
        public double                         InactiveTabUpdateIntervalMultiplier => _settings.InactiveTabUpdateIntervalMultiplier;

        /// <summary>
        /// Gets the number of update cycles between connection pings.
        /// </summary>
        public int                            PingCycleInterval                   => _settings.PingCycleInterval;

        /// <summary>
        /// Gets the number of minutes retained for live sensor history.
        /// </summary>
        public int                            SensorHistoryDurationMinutes        => _settings.SensorHistoryDurationMinutes;

        /// <summary>
        /// Gets the temperature unit used to present sensor values.
        /// </summary>
        public TemperatureUnit                TemperatureUnit                     => _settings.TemperatureUnit;

        /// <summary>
        /// Gets whether seasonal interface decorations are enabled.
        /// </summary>
        public bool SpecialEffectsEnabled => _settings.SpecialEffectsEnabled;

        /// <summary>
        /// Gets whether seasonal decorations animate.
        /// </summary>
        public bool AnimateSpecialEffects => _settings.AnimateSpecialEffects;

        /// <summary>
        /// Gets the events eligible for automatic seasonal display.
        /// </summary>
        public IReadOnlyList<SpecialEffectKind> EnabledSpecialEffects =>
            _settings.EnabledSpecialEffects is { } effects
                ? effects.AsReadOnly()
                : Array.Empty<SpecialEffectKind>();

        /// <summary>
        /// Gets the event selected for permanent display.
        /// </summary>
        public SpecialEffectKind ForcedSpecialEffect => _settings.ForcedSpecialEffect;

        /// <summary>
        /// Gets the currently displayed seasonal decoration.
        /// </summary>
        public SpecialEffectKind ActiveSpecialEffect
        {
            get => _activeSpecialEffect;
            private set
            {
                if (SetField(ref _activeSpecialEffect, value))
                {
                    OnPropertyChanged(nameof(HasActiveSpecialEffect    ));
                    OnPropertyChanged(nameof(HasNoActiveSpecialEffect  ));
                    OnPropertyChanged(nameof(IsValentinesDayActive     ));
                    OnPropertyChanged(nameof(IsEasterActive            ));
                    OnPropertyChanged(nameof(IsHalloweenActive         ));
                    OnPropertyChanged(nameof(IsChristmasActive         ));
                    OnPropertyChanged(nameof(IsNewYearsEveActive       ));
                    OnPropertyChanged(nameof(IsNewYearActive           ));
                    OnPropertyChanged(nameof(IsOtherSpecialEffectActive));
                }
            }
        }

        /// <summary>
        /// Gets whether a seasonal decoration is currently shown.
        /// </summary>
        public bool HasActiveSpecialEffect => ActiveSpecialEffect != SpecialEffectKind.Automatic;

        /// <summary>
        /// Gets whether the standard background logo is displayed.
        /// </summary>
        public bool HasNoActiveSpecialEffect => !HasActiveSpecialEffect;

        /// <summary>
        /// Gets whether the Halloween decoration is currently shown.
        /// </summary>
        public bool IsHalloweenActive => ActiveSpecialEffect == SpecialEffectKind.Halloween;

        /// <summary>
        /// Gets whether the Valentine's Day decoration is currently shown.
        /// </summary>
        public bool IsValentinesDayActive => ActiveSpecialEffect == SpecialEffectKind.ValentinesDay;

        /// <summary>
        /// Gets whether the Easter decoration is currently shown.
        /// </summary>
        public bool IsEasterActive => ActiveSpecialEffect == SpecialEffectKind.Easter;

        /// <summary>
        /// Gets whether the Christmas decoration is currently shown.
        /// </summary>
        public bool IsChristmasActive => ActiveSpecialEffect == SpecialEffectKind.Christmas;

        /// <summary>
        /// Gets whether the New Year's Eve decoration is currently shown.
        /// </summary>
        public bool IsNewYearsEveActive => ActiveSpecialEffect == SpecialEffectKind.NewYearsEve;

        /// <summary>
        /// Gets whether the New Year decoration is currently shown.
        /// </summary>
        public bool IsNewYearActive => ActiveSpecialEffect == SpecialEffectKind.NewYear;

        /// <summary>
        /// Gets whether another seasonal decoration is currently displayed.
        /// </summary>
        public bool IsOtherSpecialEffectActive => HasActiveSpecialEffect && !IsHalloweenActive;

        /// <summary>
        /// Gets whether the selected connection permits hardware configuration.
        /// </summary>
        public bool                           CanConfigureHardware                => SelectedSession?.CanConfigureHardware == true;

        #endregion

        #region Public

        /// <summary>
        /// Starts the initial setup flow and all configured connection sessions.
        /// </summary>
        /// <returns>A task that completes when the sessions have started.</returns>
        public async Task StartAsync()
        {
            if (_disposed || _started || _starting)
            {
                return;
            }

            _starting = true;

            try
            {
                if (!_settings.InitialSetupCompleted && _initialConnectionDialogService != null)
                {
                    await RunInitialConnectionSetupAsync().ConfigureAwait(true);
                }

                if (_disposed)
                {
                    return;
                }

                _started = true;

                CpuUsageDiagnostics.PropertyChanged += OnCpuUsageDiagnosticsPropertyChanged;
                _ = CpuUsageDiagnostics.RunAsync(_cancellationTokenSource.Token);

                await Task.WhenAll(Sessions.Select(session => session.StartAsync())).ConfigureAwait(true);
            }
            finally
            {
                _starting = false;
            }
        }

        /// <summary>
        /// Saves the selected client language and applies the corresponding culture.
        /// </summary>
        /// <param name="cultureName">The requested culture name.</param>
        /// <returns>
        /// <see langword="true"/> when the selected language changed; otherwise, <see langword="false"/>.
        /// </returns>
        public bool ApplyLanguageSetting(string cultureName)
        {
            var normalized = Culture.Normalize(cultureName);

            var previousLanguage = _settings.Language;

            if (string.Equals(normalized, previousLanguage, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            _settings.Language = normalized;

            try
            {
                SaveSettings();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _settings.Language = previousLanguage;
                throw;
            }

            Culture.SetCurrent(normalized);
            OnPropertyChanged(nameof(Language));

            return true;
        }

        /// <summary>
        /// Saves the current user's tray preferences.
        /// </summary>
        /// <param name="enabled">Whether the tray is enabled.</param>
        /// <param name="startAtLogin">Whether it starts when this user signs in.</param>
        /// <param name="closeOnServiceShutdown">Whether it closes after a normal service shutdown.</param>
        public void ApplyTraySettings(bool enabled, bool startAtLogin, bool closeOnServiceShutdown)
        {
            if (_settings.EnableTrayIcon             == enabled
             && _settings.StartTrayAtLogin           == startAtLogin
             && _settings.CloseTrayOnServiceShutdown == closeOnServiceShutdown)
            {
                return;
            }

            _settings.EnableTrayIcon             = enabled;
            _settings.StartTrayAtLogin           = startAtLogin;
            _settings.CloseTrayOnServiceShutdown = closeOnServiceShutdown;

            SaveSettings();

            OnPropertyChanged(nameof(EnableTrayIcon));
            OnPropertyChanged(nameof(StartTrayAtLogin));
            OnPropertyChanged(nameof(CloseTrayOnServiceShutdown));
        }

        /// <summary>
        /// Saves and applies the application's font size and family.
        /// </summary>
        /// <param name="fontSize">The requested font size.</param>
        /// <param name="fontFamily">The requested font family.</param>
        public void ApplyFontSettings(double fontSize, string fontFamily)
        {
            _settings.FontSize   = fontSize;
            _settings.FontFamily = string.IsNullOrWhiteSpace(fontFamily)
                ? _fontService.GlobalFontFamily
                : fontFamily.Trim();

            _fontService.GlobalFontSize   = _settings.FontSize;
            _fontService.GlobalFontFamily = _settings.FontFamily;

            _settings.FontSize            = _fontService.GlobalFontSize;
            _settings.FontFamily          = _fontService.GlobalFontFamily;

            SaveSettings();
            NotifyAllPropertyChanged();
        }

        /// <summary>
        /// Saves a local hardware-category order and applies it to every existing session.
        /// </summary>
        /// <param name="order">The requested display order.</param>
        public void ApplyHardwareDisplayOrder(IEnumerable<HardwareKind> order)
        {
            var normalized = HardwareKindDisplayOrder.Normalize(order);

            if (_settings.HardwareDisplayOrder?.SequenceEqual(normalized) == true)
            {
                return;
            }

            _settings.HardwareDisplayOrder = normalized;

            foreach (var session in Sessions)
            {
                session.ApplyHardwareDisplayOrder();
            }

            SaveSettings();

            OnPropertyChanged(nameof(HardwareDisplayOrder));
        }

        /// <summary>
        /// Saves the selected connection's hardware discovery and sensor visibility options.
        /// </summary>
        /// <param name="includeHiddenSensors">Whether hidden sensors appear in the hardware tree.</param>
        /// <param name="hardwareOptions">The hardware categories and discovery options to apply.</param>
        public void ApplyHardwareSettings(bool includeHiddenSensors, HardwareMonitorHardwareOptions hardwareOptions)
        {
            if (!CanConfigureHardware)
            {
                return;
            }

            var normalized = HardwareMonitorHardwareOptions.CloneOrDefault(hardwareOptions);

            var subscriptionOptions = SelectedSession.Profile.SubscriptionOptions ?? new HardwareMonitorSubscriptionOptions();

            if (subscriptionOptions.IncludeHiddenSensors == includeHiddenSensors
             && HardwareMonitorHardwareOptions.AreEquivalent(subscriptionOptions.HardwareOptions, normalized))
            {
                return;
            }

            // Applying hardware filters invalidates the server topology, so delegate a full rediscovery to the session.
            SelectedSession.ApplyHardwareSettings(includeHiddenSensors, normalized);

            SaveSettings();

            OnPropertyChanged(nameof(ShowHiddenSensors));
            OnPropertyChanged(nameof(HardwareOptions));
        }

        /// <summary>
        /// Adds one validated hardware data file as an immutable session.
        /// </summary>
        /// <param name="dataFile">The imported hardware data file.</param>
        /// <param name="sourceFilePath">The source file path used as a display-name fallback.</param>
        public void AddImportedHardwareData(HardwareMonitorDataFile dataFile, string sourceFilePath)
        {
            ArgumentNullException.ThrowIfNull(dataFile);

            var displayName = string.IsNullOrWhiteSpace(dataFile.SourceDisplayName)
                ? Path.GetFileNameWithoutExtension(sourceFilePath ?? string.Empty)
                : dataFile.SourceDisplayName.Trim();

            AddImportedSession(
                dataFile.Snapshot,
                dataFile.SourceOperatingSystem,
                displayName,
                dataFile.CaptureID,
                null);
        }

        /// <summary>
        /// Creates a read-only session from the supplied database's snapshot and history.
        /// </summary>
        /// <param name="database">The validated database to display.</param>
        public void AddImportedSensorHistoryDatabase(SensorHistoryDatabase database)
        {
            ArgumentNullException.ThrowIfNull(database);

            var displayName = string.IsNullOrWhiteSpace(database.Metadata.SourceDisplayName)
                ? Path.GetFileNameWithoutExtension(database.Path)
                : database.Metadata.SourceDisplayName.Trim();

            AddImportedSession(
                database.Metadata.Snapshot,
                database.Metadata.SourceOperatingSystem,
                displayName,
                Guid.NewGuid().ToString("D"),
                database);
        }

        /// <summary>
        /// Saves the refresh interval multiplier for background connection tabs.
        /// </summary>
        /// <param name="multiplier">The requested multiplier relative to the active tab.</param>
        public void ApplyInactiveTabUpdateIntervalMultiplier(double multiplier)
        {
            _settings.InactiveTabUpdateIntervalMultiplier = double.IsFinite(multiplier)
                ? Math.Clamp(multiplier, 1, HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier)
                : HardwareMonitorSettings.DefaultInactiveTabUpdateIntervalMultiplier;

            SaveSettings();

            foreach (var session in Sessions)
            {
                session.SetActive(ReferenceEquals(session, SelectedSession));
            }

            OnPropertyChanged(nameof(InactiveTabUpdateIntervalMultiplier));
        }

        /// <summary>
        /// Saves the number of update cycles between connection pings.
        /// </summary>
        /// <param name="interval">The requested number of update cycles.</param>
        public void ApplyPingCycleInterval(int interval)
        {
            _settings.PingCycleInterval = Math.Clamp(interval, 1, HardwareMonitorSettings.MaximumPingCycleInterval);

            SaveSettings();
            OnPropertyChanged(nameof(PingCycleInterval));
        }

        /// <summary>
        /// Applies the local retention duration to every live connection.
        /// </summary>
        /// <param name="minutes">The requested number of minutes.</param>
        public void ApplySensorHistoryDuration(int minutes)
        {
            _settings.SensorHistoryDurationMinutes = Math.Clamp(
                minutes,
                1,
                HardwareMonitorSettings.MaximumSensorHistoryDurationMinutes);

            foreach (var session in Sessions)
            {
                session.SensorHistory?.SetDuration(TimeSpan.FromMinutes(_settings.SensorHistoryDurationMinutes));
            }

            SaveSettings();

            OnPropertyChanged(nameof(SensorHistoryDurationMinutes));
        }

        /// <summary>
        /// Applies the temperature unit used by every hardware session.
        /// </summary>
        /// <param name="temperatureUnit">The temperature unit to use for sensor-value presentation.</param>
        public void ApplyTemperatureUnit(TemperatureUnit temperatureUnit)
        {
            var normalized = Enum.IsDefined(temperatureUnit)
                ? temperatureUnit
                : BlackSharp.HardwareMonitor.MVVM.Enums.TemperatureUnit.Celsius;

            if (_settings.TemperatureUnit == normalized)
            {
                return;
            }

            _settings.TemperatureUnit = normalized;

            foreach (var session in Sessions)
            {
                session.ApplyTemperatureUnit(normalized);
            }

            OnScreenDisplay.RefreshRows();
            Favorites.RefreshConnections();

            SaveSettings();
            OnPropertyChanged(nameof(TemperatureUnit));
        }

        /// <summary>
        /// Saves and applies the user's seasonal decoration preferences.
        /// </summary>
        /// <param name="enabled">Whether seasonal decorations are enabled.</param>
        /// <param name="animate">Whether visible decorations animate.</param>
        /// <param name="automaticEvents">Events eligible for their calendar windows.</param>
        /// <param name="forcedEffect">A decoration selected for permanent display.</param>
        public void ApplySpecialEffects(bool enabled, bool animate, IEnumerable<SpecialEffectKind> automaticEvents, SpecialEffectKind forcedEffect)
        {
            ArgumentNullException.ThrowIfNull(automaticEvents);

            _settings.SpecialEffectsEnabled = enabled;
            _settings.AnimateSpecialEffects = animate;
            _settings.EnabledSpecialEffects = automaticEvents.Where(SpecialEffectSchedule.Available.Contains).Distinct().ToList();
            _settings.ForcedSpecialEffect   = SpecialEffectSchedule.Available.Contains(forcedEffect)
                ? forcedEffect
                : SpecialEffectKind.Automatic;

            SaveSettings();
            RefreshSpecialEffect();

            OnPropertyChanged(nameof(SpecialEffectsEnabled));
            OnPropertyChanged(nameof(AnimateSpecialEffects));
            OnPropertyChanged(nameof(EnabledSpecialEffects));
            OnPropertyChanged(nameof(ForcedSpecialEffect  ));
        }

        /// <summary>
        /// Selects the current decoration from the local date and client preferences.
        /// </summary>
        public void RefreshSpecialEffect()
        {
            ActiveSpecialEffect = SpecialEffectSchedule.Resolve(DateTime.Now, _settings);
        }

        /// <summary>
        /// Removes a connection tab and selects an adjacent tab when needed.
        /// </summary>
        /// <param name="session">The connection tab to close.</param>
        public void CloseSession(HardwareMonitorSessionViewModel session)
        {
            if (session == null || !Sessions.Contains(session))
            {
                return;
            }

            var wasSelected = ReferenceEquals(session, SelectedSession);
            var index       = Sessions.IndexOf(session);

            Sessions.Remove(session);

            session.PropertyChanged -= OnSessionPropertyChanged;

            if (session.IsLive)
            {
                _settings.ConnectionProfiles.RemoveAll(profile => string.Equals(profile.ID, session.ID, StringComparison.OrdinalIgnoreCase));
            }

            if (wasSelected)
            {
                SelectedSession = Sessions.Count == 0
                    ? null
                    : Sessions[Math.Min(index, Sessions.Count - 1)];
            }

            session.Dispose();

            if (session.IsLive)
            {
                SaveSettings();
            }

            NotifyConnectionCollectionChanged();
        }

        /// <summary>
        /// Immediately saves changed favorite settings.
        /// </summary>
        public void FlushFavoriteSettings()
        {
            _favoriteSaveScheduler.Flush();
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            Culture.Changed -= OnCultureChanged;

            Favorites.SaveRequested -= OnFavoriteSaveRequested;
            _favoriteSaveScheduler.Dispose();
            _favoriteSaveScheduler.SaveRequested -= SaveChangedFavorites;

            SaveAndReleaseHardwareTreeExpansionState();

            CpuUsageDiagnostics.PropertyChanged -= OnCpuUsageDiagnosticsPropertyChanged;

            _cancellationTokenSource.Cancel();
            _settingsDialogService.Dispose();
            OnScreenDisplay.Dispose();

            // Detach the property-change handler and dispose each session.
            foreach (var session in Sessions.ToArray())
            {
                session.PropertyChanged -= OnSessionPropertyChanged;

                session.Dispose();
            }

            _cancellationTokenSource.Dispose();
        }

        #endregion

        #region Private

        /// <summary>
        /// Refreshes localized session labels, search results and client status properties.
        /// </summary>
        /// <param name="sender">The culture event source.</param>
        /// <param name="e">The culture change event.</param>
        private void OnCultureChanged(object sender, EventArgs e)
        {
            // Refresh the localized labels and values in each current connection.
            foreach (var session in Sessions)
            {
                session.RefreshLocalization();
            }

            Favorites.RefreshConnections();
            OnScreenDisplay.RefreshRows();
            Search.Refresh();

            OnPropertyChanged(nameof(BusyMessage              ));
            OnPropertyChanged(nameof(DetectionStatusText      ));
            OnPropertyChanged(nameof(SensorRecordingButtonText));
            OnPropertyChanged(nameof(StatusText               ));
            OnPropertyChanged(nameof(StatusBarText            ));
        }

        /// <summary>
        /// Schedules a save for the latest favorite edit.
        /// </summary>
        /// <param name="sender">The favorites view model.</param>
        /// <param name="e">The save request.</param>
        private void OnFavoriteSaveRequested(object sender, EventArgs e)
        {
            _ = _favoriteSaveScheduler.ScheduleAsync();
        }

        /// <summary>
        /// Saves changed favorites and reports I/O or access failures through the optional dialog service.
        /// </summary>
        /// <param name="sender">The favorites save scheduler.</param>
        /// <param name="e">The save request event.</param>
        private void SaveChangedFavorites(object sender, EventArgs e)
        {
            try
            {
                _settingsStore.SaveChangedFavorites();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _messageDialogService?.ShowError(LanguageResources.SettingsSaveHeader, LanguageResources.SettingsSaveFailed);
            }
        }

        /// <summary>
        /// Saves the tracked tree's expansion paths and disposes its tracker.
        /// </summary>
        private void SaveAndReleaseHardwareTreeExpansionState()
        {
            if (_hardwareTreeExpansionStateTracker is not { } tracker)
            {
                return;
            }

            _hardwareTreeExpansionStateTracker = null;

            tracker.SaveExpansionState();
            tracker.Dispose();
        }

        /// <summary>
        /// Adds an immutable hardware source to the session list.
        /// </summary>
        /// <param name="snapshot">The imported hardware tree.</param>
        /// <param name="operatingSystem">The source operating system description.</param>
        /// <param name="displayName">The connection-tab label.</param>
        /// <param name="captureID">The unique imported capture identifier.</param>
        /// <param name="database">The recorded sensor history, if present.</param>
        private void AddImportedSession(
            HardwareMonitorSnapshot snapshot,
            string operatingSystem,
            string displayName,
            string captureID,
            SensorHistoryDatabase database)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = captureID;
            }

            var profile = new HardwareMonitorConnectionProfile
            {
                ID                  = "import-" + captureID,
                Name                = displayName,
                IsEnabled           = true,
                ConnectionOptions   = new HardwareMonitorConnectionOptions { Host = string.Empty },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions(),
            };

            var client = new ImportedHardwareMonitorClient(snapshot, operatingSystem, database);

            AddSession(profile, client, HardwareMonitorSessionKind.Imported);

            SelectedSession ??= Sessions[^1];
        }

        /// <summary>
        /// Updates favorite readings, favorite markers, export availability and forwards unknown SMBus inventories.
        /// </summary>
        /// <param name="sender">The session that published the change.</param>
        /// <param name="e">The changed property.</param>
        private void OnSessionPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (sender is not HardwareMonitorSessionViewModel session || !session.IsLive)
            {
                return;
            }

            if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.Permissions))
            {
                ExportCommand.NotifyCanExecuteChanged();
            }

            if (e.PropertyName is nameof(HardwareMonitorSessionViewModel.LatestSnapshot)
                               or nameof(HardwareMonitorSessionViewModel.IsConnected   )
                               or nameof(HardwareMonitorSessionViewModel.DisplayName   ))
            {
                Favorites.RefreshSession(session);
            }
            else if (session.IsActive && e.PropertyName == nameof(HardwareMonitorSessionViewModel.HardwareTreeRevision))
            {
                Favorites.RefreshTreeMarkers(session);
            }

            if (e.PropertyName != nameof(HardwareMonitorSessionViewModel.UnknownSMBusCandidates)
             || session.UnknownSMBusCandidates.Count == 0)
            {
                return;
            }

            UnknownSMBusCandidatesDetected?.Invoke(
                this,
                new UnknownSMBusCandidatesEventArgs(
                    session.UnknownSMBusCandidates,
                    session.CPUModel,
                    session.OperatingSystemDescription,
                    session.DriverAssemblyVersion,
                    session.DriverHash));
        }

        /// <summary>
        /// Moves a connection tab and persists the order of live profiles.
        /// </summary>
        /// <param name="session">The tab to move.</param>
        /// <param name="targetIndex">The requested position in the tab collection.</param>
        /// <returns>
        /// <see langword="true"/> when the tab changed position; otherwise, <see langword="false"/>.
        /// </returns>
        private bool MoveSession(HardwareMonitorSessionViewModel session, int targetIndex)
        {
            var sourceIndex = Sessions.IndexOf(session);

            if (sourceIndex < 0 || Sessions.Count < 2)
            {
                return false;
            }

            targetIndex = Math.Clamp(targetIndex, 0, Sessions.Count - 1);

            if (sourceIndex == targetIndex)
            {
                return false;
            }

            Sessions.Move(sourceIndex, targetIndex);

            // Preserve the visible tab order in memory and persist the order of live connection profiles.
            if (Sessions.Contains(item => item.IsLive))
            {
                SynchronizeConnectionProfileOrder();
                SaveSettings();
            }

            return true;
        }

        /// <summary>
        /// Applies a tab drag-and-drop move to the session collection.
        /// </summary>
        /// <param name="e">The tab and insertion position requested by the drag operation.</param>
        private void ReorderSession(ItemReorderRequestedEventArgs e)
        {
            if (e?.Item is not HardwareMonitorSessionViewModel session)
            {
                return;
            }

            MoveSession(session, e.NewIndex);

            e.Handled = true;
        }

        /// <summary>
        /// Moves the selected tab by one position.
        /// </summary>
        /// <param name="offset">The direction of the move: -1 for left or 1 for right.</param>
        private void MoveSelectedSession(int offset)
        {
            if (SelectedSession is { } session)
            {
                MoveSession(session, Sessions.IndexOf(session) + offset);
            }
        }

        /// <summary>
        /// Retries the selected connection after its reconnect limit was reached.
        /// </summary>
        private void RetryConnection()
        {
            var command = SelectedSession?.RetryConnectionCommand;

            if (command?.CanExecute(null) == true)
            {
                command.Execute(null);
            }
        }

        /// <summary>
        /// Determines whether the selected monitoring service can be restarted.
        /// </summary>
        private bool CanRestartService()
        {
            return !_disposed
                && !IsBusy
                && _confirmationDialogService != null
                && CanRestartSelectedService;
        }

        /// <summary>
        /// Determines whether the selected monitoring service can be shut down.
        /// </summary>
        private bool CanShutdownService()
        {
            return !_disposed
                && !IsBusy
                && _confirmationDialogService != null
                && CanShutdownSelectedService;
        }

        /// <summary>
        /// Confirms and requests a restart of the selected monitoring service.
        /// </summary>
        private async Task RestartServiceAsync()
        {
            var session = SelectedSession;

            if (session == null
             || !CanRestartService()
             || !_confirmationDialogService.Confirm(
                    LanguageResources.ServiceControlHeader,
                    HardwareMonitorTranslation.RestartServiceConfirmation(session.DisplayName)))
            {
                return;
            }

            IsBusy = true;

            try
            {
                await session.RestartServiceAsync(_cancellationTokenSource.Token).ConfigureAwait(true);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Confirms and requests shutdown of the selected monitoring service.
        /// </summary>
        private async Task ShutdownServiceAsync()
        {
            var session = SelectedSession;

            if (session == null
             || !CanShutdownService()
             || !_confirmationDialogService.Confirm(
                    LanguageResources.ServiceControlHeader,
                    HardwareMonitorTranslation.ShutdownServiceConfirmation(session.DisplayName)))
            {
                return;
            }

            IsBusy = true;

            try
            {
                await session.ShutdownServiceAsync(_cancellationTokenSource.Token).ConfigureAwait(true);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Creates a hardware session for a live connection or imported data file.
        /// </summary>
        /// <param name="profile">The tab's connection profile.</param>
        /// <param name="client">The client supplying hardware data.</param>
        /// <param name="sessionKind">The source of the session's hardware data.</param>
        private void AddSession(
            HardwareMonitorConnectionProfile profile,
            IConfigurableHardwareMonitorClient client,
            HardwareMonitorSessionKind sessionKind)
        {
            var subscriptionOptions = HardwareMonitorConnectionProfileNormalizer.GetSubscriptionOptions(profile);

            if (sessionKind == HardwareMonitorSessionKind.Live)
            {
                // Configure the transport before starting the session so its first subscription already uses the profile.
                client.IncludeHiddenSensors = subscriptionOptions.IncludeHiddenSensors;
                client.HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(subscriptionOptions.HardwareOptions);
                client.UpdateInterval       = subscriptionOptions.UpdateInterval;
                client.RediscoveryInterval  = subscriptionOptions.RediscoveryInterval;
            }

            var session = new HardwareMonitorSessionViewModel(
                profile,
                client,
                _settings,
                sessionKind,
                CloseSessionCommand,
                EditConnectionCommand);

            session.PropertyChanged += OnSessionPropertyChanged;

            Sessions.Add(session);
            NotifyConnectionCollectionChanged();

            if (_started)
            {
                _ = session.StartAsync();
            }
        }

        /// <summary>
        /// Opens the connection editor and adds the configured remote system as a tab.
        /// </summary>
        /// <returns>A task that completes after the connection dialog closes.</returns>
        private async Task AddSystemAsync()
        {
            // Seed the dialog with an empty remote profile. A valid completed profile creates a persisted session.
            if (!CanAddSystem())
            {
                return;
            }

            var profile = await _connectionDialogService.ShowAsync(
                new HardwareMonitorConnectionProfile
                {
                    ConnectionOptions = new HardwareMonitorConnectionOptions
                    {
                        Host                = string.Empty,
                        AuthenticationToken = string.Empty,
                    },
                    SubscriptionOptions = new HardwareMonitorSubscriptionOptions(),
                },
                true,
                null,
                _clientFactory).ConfigureAwait(true);

            if (profile == null || _disposed)
            {
                return;
            }

            HardwareMonitorConnectionProfileNormalizer.Normalize(profile);

            _settings.ConnectionProfiles.Add(profile);

            var client = _clientFactory.Create(profile.ConnectionOptions, profile.SubscriptionOptions.Clone());

            AddSession(profile, client, HardwareMonitorSessionKind.Live);

            SelectedSession = Sessions[^1];

            SaveSettings();
        }

        /// <summary>
        /// Checks whether a connection can be added from the main window.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the connection editor and client factory are available; otherwise, <see langword="false"/>.
        /// </returns>
        private bool CanAddSystem()
        {
            return !_disposed
                && !IsBusy
                && _clientFactory != null
                && _connectionDialogService != null;
        }

        /// <summary>
        /// Checks whether the specified connection tab can be closed.
        /// </summary>
        /// <param name="session">The tab to check.</param>
        /// <returns>
        /// <see langword="true"/> when the tab is open and closure can be confirmed; otherwise, <see langword="false"/>.
        /// </returns>
        private bool CanCloseSession(HardwareMonitorSessionViewModel session)
        {
            return !_disposed
                && !IsBusy
                && session != null
                && Sessions.Contains(session)
                && (session.IsImported || _confirmationDialogService != null);
        }

        /// <summary>
        /// Determines whether the selected session can display the given sensor's history.
        /// </summary>
        /// <param name="sensor">The sensor node to inspect.</param>
        /// <returns><see langword="true"/> when history can be opened; otherwise, <see langword="false"/>.</returns>
        private bool CanShowSensorHistory(HardwareTreeNodeViewModel sensor)
        {
            return !_disposed
                && _sensorHistoryDialogService != null
                && (SelectedSession?.CanReadRecordedHistory == true
                 || SelectedSession?.IsLive == true && SelectedSession.SensorHistory != null)
                && sensor?.CanShowSensorHistory == true;
        }

        /// <summary>
        /// Opens the selected sensor's history through the platform dialog service.
        /// </summary>
        /// <param name="sensor">The sensor node to inspect.</param>
        private void ShowSensorHistory(HardwareTreeNodeViewModel sensor)
        {
            if (CanShowSensorHistory(sensor))
            {
                _sensorHistoryDialogService.Show(SelectedSession, sensor);
            }
        }

        /// <summary>
        /// Selects the favorite's source connection and reveals its sensor in the hardware tree.
        /// </summary>
        /// <param name="row">The favorite to locate, or null.</param>
        private void NavigateToFavorite(FavoriteSensorRowViewModel row)
        {
            if (!Favorites.TryResolveSensor(row, out var session, out var sensor))
            {
                return;
            }

            SelectedSession = session;
            Favorites.ShowHardwareCommand.Execute(null);

            Search.NavigateToNode(sensor);
        }

        /// <summary>
        /// Determines whether service warning rules can be displayed for a live sensor.
        /// </summary>
        /// <param name="sensor">The sensor node to inspect.</param>
        /// <returns><see langword="true"/> when warning rules can be opened.</returns>
        private bool CanShowSensorWarnings(HardwareTreeNodeViewModel sensor)
        {
            return !_disposed
                && _sensorWarningDialogService != null
                && SelectedSession?.IsLive == true
                && SelectedSession.IsConnected
                && sensor?.CanShowSensorWarnings == true;
        }

        /// <summary>
        /// Opens the selected sensor's modal service warning editor.
        /// </summary>
        /// <param name="sensor">The sensor node to inspect.</param>
        /// <returns>A task that completes when the editor closes.</returns>
        private async Task ShowSensorWarningsAsync(HardwareTreeNodeViewModel sensor)
        {
            if (CanShowSensorWarnings(sensor))
            {
                await _sensorWarningDialogService.ShowAsync(SelectedSession, sensor).ConfigureAwait(true);
            }
        }

        /// <summary>
        /// Determines whether the connection can create a hardware report.
        /// </summary>
        /// <param name="session">The connection to export.</param>
        /// <returns><see langword="true"/> when report export is available; otherwise, <see langword="false"/>.</returns>
        private bool CanSaveHardwareReport(HardwareMonitorSessionViewModel session)
        {
            return !_disposed
                && !IsBusy
                && session?.CanReadHardwareReport == true
                && Sessions.Contains(session);
        }

        /// <summary>
        /// Checks whether the selected live connection can be edited.
        /// </summary>
        /// <param name="session">The tab to edit, or <see langword="null"/> for the selected tab.</param>
        /// <returns>
        /// <see langword="true"/> when an open live tab and the connection editor are available; otherwise, <see langword="false"/>.
        /// </returns>
        private bool CanEditConnection(HardwareMonitorSessionViewModel session)
        {
            var targetSession = session ?? SelectedSession;

            return CanAddSystem()
                && targetSession != null
                && targetSession.IsLive
                && Sessions.Contains(targetSession);
        }

        /// <summary>
        /// Determines whether the selected connection can be retried.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the selected connection can be retried; otherwise, <see langword="false"/>.
        /// </returns>
        private bool CanRetryConnection()
        {
            return SelectedSession?.RetryConnectionCommand.CanExecute(null) == true;
        }

        /// <summary>
        /// Closes imported tabs directly and live connection tabs after confirmation.
        /// </summary>
        /// <param name="session">The tab to close.</param>
        private void ConfirmAndCloseSession(HardwareMonitorSessionViewModel session)
        {
            if (!CanCloseSession(session))
            {
                return;
            }

            if (session.IsImported)
            {
                CloseSession(session);
            }
            else if (_confirmationDialogService.Confirm(
                LanguageResources.ConnectionHeader,
                HardwareMonitorTranslation.CloseConnectionConfirmation(session.DisplayName)))
            {
                CloseSession(session);
            }
        }

        /// <summary>
        /// Opens the selected connection's settings and applies the edited profile.
        /// </summary>
        /// <param name="session">The tab to edit, or <see langword="null"/> for the selected tab.</param>
        /// <returns>A task that completes after the connection dialog closes.</returns>
        private async Task EditConnectionAsync(HardwareMonitorSessionViewModel session)
        {
            session ??= SelectedSession;

            if (session == null || !CanEditConnection(session))
            {
                return;
            }

            SelectedSession = session;

            var profile = await _connectionDialogService.ShowAsync(session.Profile, false, session, _clientFactory).ConfigureAwait(true);

            if (profile == null || _disposed || !Sessions.Contains(session))
            {
                return;
            }

            HardwareMonitorConnectionProfileNormalizer.Normalize(profile);

            // Preserve the authenticated role while replacing transport settings; the reconnect will negotiate a new
            // role if the credentials changed.
            var accessRole = session.AccessRole;

            session.ApplyConnectionProfile(profile);

            if (HardwareMonitorHost.IsLoopback(profile.ConnectionOptions.Host)
             && (accessRole == HardwareMonitorAccessRole.Local
              || accessRole == HardwareMonitorAccessRole.Administrator))
            {
                _connectionOptionsStore.SaveConnectionOptions(profile.ConnectionOptions);
            }

            SaveSettings();
        }

        /// <summary>
        /// Presents the initial local-or-remote connection choice and saves the selected setup.
        /// </summary>
        private async Task RunInitialConnectionSetupAsync()
        {
            var mode = await _initialConnectionDialogService.ShowAsync().ConfigureAwait(true);

            // Persist completion before opening a second dialog so closing either window cannot repeat the first-run
            // question on the next application launch.
            _settings.InitialSetupCompleted = true;
            SaveSettings();

            if (_disposed || mode == null)
            {
                return;
            }

            if (mode == InitialConnectionMode.Remote)
            {
                await AddSystemAsync().ConfigureAwait(true);

                return;
            }

            if (_initialLocalProfile == null || _clientFactory == null)
            {
                return;
            }

            var profile = _initialLocalProfile.Clone();

            HardwareMonitorConnectionProfileNormalizer.Normalize(profile);

            _settings.ConnectionProfiles.Add(profile);

            var client = _clientFactory.Create(
                profile.ConnectionOptions,
                HardwareMonitorConnectionProfileNormalizer.GetSubscriptionOptions(profile));

            AddSession(profile, client, HardwareMonitorSessionKind.Live);

            SelectedSession = Sessions[^1];

            SaveSettings();
        }

        /// <summary>
        /// Validates persisted connection profiles and client timing preferences.
        /// </summary>
        private void NormalizeProfiles()
        {
            _settings.ConnectionProfiles ??= new List<HardwareMonitorConnectionProfile>();

            foreach (var profile in _settings.ConnectionProfiles)
            {
                HardwareMonitorConnectionProfileNormalizer.Normalize(profile);
            }

            if (_settings.ConnectionProfiles.Count == 0)
            {
                _settings.SelectedConnectionProfileID = string.Empty;
            }
            else if (string.IsNullOrWhiteSpace(_settings.SelectedConnectionProfileID)
                  || !_settings.ConnectionProfiles.Any(profile => string.Equals(
                         profile.ID,
                         _settings.SelectedConnectionProfileID,
                         StringComparison.OrdinalIgnoreCase)))
            {
                _settings.SelectedConnectionProfileID = _settings.ConnectionProfiles[0].ID;
            }

            // Clamp persisted timing values because older or manually edited settings may be invalid.
            _settings.InactiveTabUpdateIntervalMultiplier = double.IsFinite(_settings.InactiveTabUpdateIntervalMultiplier)
                    ? Math.Clamp(
                        _settings.InactiveTabUpdateIntervalMultiplier,
                        1,
                        HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier)
                    : HardwareMonitorSettings.DefaultInactiveTabUpdateIntervalMultiplier;

            _settings.PingCycleInterval = Math.Clamp(_settings.PingCycleInterval, 1, HardwareMonitorSettings.MaximumPingCycleInterval);

            _settings.SensorHistoryDurationMinutes = Math.Clamp(
                _settings.SensorHistoryDurationMinutes,
                1,
                HardwareMonitorSettings.MaximumSensorHistoryDurationMinutes);
        }

        /// <summary>
        /// Copies the visible live-tab order into persisted connection profiles.
        /// </summary>
        private void SynchronizeConnectionProfileOrder()
        {
            var orderedProfiles = Sessions
                .Where(session => session.IsLive)
                .Select(session => session.Profile)
                .ToArray();

            var visibleProfileIDs = new HashSet<string>(
                orderedProfiles.Select(profile => profile.ID),
                StringComparer.OrdinalIgnoreCase);

            int orderedIndex = 0;

            for (int index = 0; index < _settings.ConnectionProfiles.Count && orderedIndex < orderedProfiles.Length; ++index)
            {
                if (!visibleProfileIDs.Contains(_settings.ConnectionProfiles[index].ID))
                {
                    continue;
                }

                _settings.ConnectionProfiles[index] = orderedProfiles[orderedIndex++];
            }
        }

        /// <summary>
        /// Checks for updates and presents the result or update dialog.
        /// </summary>
        /// <returns>A task that completes when the update check finishes.</returns>
        private async Task CheckForUpdatesAsync()
        {
            // Skip the network request once teardown has started; successful results are applied on
            // the UI synchronization context below.
            if (_disposed)
            {
                return;
            }

            try
            {
                var result = await _updateService
                    .CheckForUpdateAsync(_cancellationTokenSource.Token)
                    .ConfigureAwait(true);

                if (!result.IsUpdateAvailable)
                {
                    _messageDialogService?.ShowInformation(
                        LanguageResources.CheckForUpdatesHeader,
                        result.Message);

                    return;
                }

                if (_applicationUpdateDialogService == null
                 || !await _applicationUpdateDialogService.ConfirmAsync(result).ConfigureAwait(true))
                {
                    return;
                }

                var remoteTargets = Sessions
                    .Where(session => session.IsLive && !session.IsLocalConnection)
                    .Select(session => new RemoteUpdateTarget(session.ID, session.DisplayName, session.Profile.ConnectionOptions.Clone()))
                    .ToArray();

                if (remoteTargets.Length > 0 && _remoteUpdateDialogService != null)
                {
                    await _remoteUpdateDialogService
                        .ShowAsync(remoteTargets, _cancellationTokenSource.Token)
                        .ConfigureAwait(true);
                }

                _updateService.StartUpdate();
            }
            catch (OperationCanceledException) when (_cancellationTokenSource.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _messageDialogService?.ShowError(
                    LanguageResources.CheckForUpdatesHeader,
                    HardwareMonitorTranslation.UpdateCheckFailed(exception.GetBaseException().Message));
            }
        }

        /// <summary>
        /// Captures the connection's hardware tree and appearance settings for a screenshot export.
        /// </summary>
        /// <param name="session">The connection to capture.</param>
        /// <param name="reportKind">The detail level selected for the export.</param>
        /// <returns>The screenshot request for the connection.</returns>
        private SensorScreenshotExportRequest CreateSensorScreenshotExportRequest(HardwareMonitorSessionViewModel session, HardwareMonitorReportKind reportKind)
        {
            session.ApplyPendingHardwareTree();

            return new SensorScreenshotExportRequest(reportKind, session.Hardware.ToArray(), FontSize, FontFamily, IsDarkTheme);
        }

        /// <summary>
        /// Exports the live connection to a new folder.
        /// </summary>
        /// <param name="session">The connection to export.</param>
        /// <returns>A task that completes when the export finishes.</returns>
        private async Task SaveExportAsync(HardwareMonitorSessionViewModel session)
        {
            if (!CanSaveHardwareReport(session))
            {
                return;
            }

            HardwareExportOptions options;

            try
            {
                options = await _hardwareExportService.SelectOptionsAsync(_cancellationTokenSource.Token);
            }
            catch (OperationCanceledException) when (_cancellationTokenSource.IsCancellationRequested)
            {
                return;
            }

            if (options == null || !CanSaveHardwareReport(session))
            {
                return;
            }

            // Keep export commands disabled while the remote report and local save operation are in flight.
            IsBusy = true;

            bool saved = false;
            SensorScreenshotExportException screenshotFailure = null;

            try
            {
                saved = await _hardwareExportService.SaveExportAsync(
                    options,
                    options.IncludeScreenshot
                        ? CreateSensorScreenshotExportRequest(session, options.ReportKind)
                        : null,
                    session,
                    _cancellationTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
                // Window shutdown cancels exports and requires no user-facing error.
            }
            catch (SensorScreenshotExportException exception)
            {
                screenshotFailure = exception;
            }
            finally
            {
                if (!_disposed)
                {
                    IsBusy = false;
                }
            }

            if (_disposed)
            {
                return;
            }

            if (screenshotFailure != null)
            {
                _messageDialogService?.ShowError(
                    LanguageResources.ExportNowHeader,
                    HardwareMonitorTranslation.SensorScreenshotSaveFailed(screenshotFailure.GetBaseException().Message));
            }
            else if (saved)
            {
                AccessibilityAnnouncement = LanguageResources.AccessibilityExportCompleted;
            }
        }

        /// <summary>
        /// Checks recording command availability for the selected session.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the view model is idle and undisposed, the selected live session is connected
        /// or recording, and no start or stop is pending.
        /// </returns>
        private bool CanToggleSensorRecording()
        {
            var session = SelectedSession;

            return !_disposed && !IsBusy && session?.IsLive == true
                && !session.IsSensorRecordingTransitioning
                && (session.IsSensorRecording || session.IsConnected);
        }

        /// <summary>
        /// Stops the selected session's recording or prompts for a folder and requests a recording start.
        /// </summary>
        /// <returns>A task that completes after the recording request is handled or skipped.</returns>
        private async Task ToggleSensorRecordingAsync()
        {
            if (!CanToggleSensorRecording())
            {
                return;
            }

            var session = SelectedSession;

            if (session.IsSensorRecording)
            {
                await session.StopSensorRecordingAsync();

                if (!_disposed && ReferenceEquals(SelectedSession, session))
                {
                    AccessibilityAnnouncement = session.SensorRecordingStatusText;
                }

                return;
            }

            string folder;

            try
            {
                folder = await _hardwareExportService.SelectSensorRecordingFolderAsync(_cancellationTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception)
            {
                if (!_disposed)
                {
                    _messageDialogService?.ShowError(LanguageResources.SensorRecordingStart, LanguageResources.SensorRecordingFailed);
                }

                return;
            }

            // Apply the folder selection to the session that requested it if that tab is still open.
            if (!_disposed && folder != null && Sessions.Contains(session))
            {
                await session.StartSensorRecordingAsync(folder);

                if (!_disposed && ReferenceEquals(SelectedSession, session))
                {
                    AccessibilityAnnouncement = session.SensorRecordingStatusText;
                }
            }
        }

        /// <summary>
        /// Updates the status bar when the selected service CPU reading changes.
        /// </summary>
        /// <param name="sender">The CPU diagnostics view model.</param>
        /// <param name="e">The diagnostics property that changed.</param>
        private void OnCpuUsageDiagnosticsPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DebuggerCpuUsageViewModel.ServiceCpuUsageText))
            {
                OnPropertyChanged(nameof(StatusBarText));
            }
        }

        /// <summary>
        /// Refreshes main-window bindings when the selected session changes status.
        /// </summary>
        /// <param name="sender">The selected session.</param>
        /// <param name="e">The session property that changed.</param>
        private void OnSelectedSessionPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.SensorRecordingStatusText))
            {
                OnPropertyChanged(nameof(StatusBarText));
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsSensorRecording))
            {
                OnPropertyChanged(nameof(IsSensorRecording        ));
                OnPropertyChanged(nameof(SensorRecordingButtonText));
                OnPropertyChanged(nameof(StatusBarText            ));

                ToggleSensorRecordingCommand.NotifyCanExecuteChanged();
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsSensorRecordingTransitioning))
            {
                ToggleSensorRecordingCommand.NotifyCanExecuteChanged();
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.StatusText))
            {
                OnPropertyChanged(nameof(StatusText   ));
                OnPropertyChanged(nameof(StatusBarText));

                if (sender is HardwareMonitorSessionViewModel failedSession
                 && failedSession.IsReconnectLimitReached
                 && !string.Equals(_lastAnnouncedConnectionFailure, failedSession.StatusText, StringComparison.Ordinal))
                {
                    _lastAnnouncedConnectionFailure = failedSession.StatusText;

                    AccessibilityAnnouncement = $"{failedSession.DisplayName}: {failedSession.StatusText}";
                }
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsProgressVisible))
            {
                OnPropertyChanged(nameof(IsProgressVisible));
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.OperatingSystemDescription))
            {
                OnPropertyChanged(nameof(OperatingSystemDescription));
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.HasOperatingSystemDescription))
            {
                OnPropertyChanged(nameof(HasOperatingSystemDescription));
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsReconnectLimitReached))
            {
                OnPropertyChanged(nameof(IsReconnectLimitReached));

                RetryConnectionCommand.NotifyCanExecuteChanged();
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsConnected))
            {
                CpuUsageDiagnostics.ResetServiceUsage();
                OnPropertyChanged(nameof(StatusBarText));

                ShowSensorWarningsCommand   .NotifyCanExecuteChanged();
                ToggleSensorRecordingCommand.NotifyCanExecuteChanged();

                if (sender is HardwareMonitorSessionViewModel connectionSession)
                {
                    _lastAnnouncedConnectionFailure = string.Empty;

                    AccessibilityAnnouncement = $"{connectionSession.DisplayName}: "
                        + (connectionSession.IsConnected
                            ? LanguageResources.AccessibilityConnectionConnected
                            : LanguageResources.AccessibilityConnectionDisconnected);
                }
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.HardwareTreeRevision))
            {
                if (Search.HasQuery)
                {
                    Search.Refresh();
                }

                if (sender is HardwareMonitorSessionViewModel warningSession)
                {
                    AnnounceSensorWarningChanges(warningSession);
                }
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.ProviderDetectionStatuses))
            {
                OnPropertyChanged(nameof(ProviderDetectionStatuses         ));
                OnPropertyChanged(nameof(DetectionStatusText               ));
                OnPropertyChanged(nameof(HasDetectionWarnings              ));
                OnPropertyChanged(nameof(HasNoProviderDetectionData        ));
                OnPropertyChanged(nameof(HasDetectionResultsWithoutWarnings));
                OnPropertyChanged(nameof(HasNeutralDetectionStatus         ));
            }
            else if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.CanRestartService)
                  || e.PropertyName == nameof(HardwareMonitorSessionViewModel.CanShutdownService))
            {
                OnPropertyChanged(nameof(CanRestartSelectedService ));
                OnPropertyChanged(nameof(CanShutdownSelectedService));

                RestartServiceCommand .NotifyCanExecuteChanged();
                ShutdownServiceCommand.NotifyCanExecuteChanged();
            }
        }

        /// <summary>
        /// Announces changes to the selected session's active sensor warning rules.
        /// </summary>
        /// <param name="session">The selected session.</param>
        private void AnnounceSensorWarningChanges(HardwareMonitorSessionViewModel session)
        {
            var activeIDs = session.ActiveSensorWarningRuleIDs;

            if (_observedActiveWarningIDs.SetEquals(activeIDs))
            {
                return;
            }

            var currentIDs = new HashSet<string>(activeIDs, StringComparer.OrdinalIgnoreCase);
            var messages = new List<string>();

            // Find newly active rules and identify their sensor and threshold direction.
            foreach (var ruleID in currentIDs)
            {
                if (_observedActiveWarningIDs.Contains(ruleID))
                {
                    continue;
                }

                var rule = session.SensorWarningRules.FirstOrDefault(item => string.Equals(item.ID, ruleID, StringComparison.OrdinalIgnoreCase));

                if (rule == null)
                {
                    continue;
                }

                var sensorName = FindSensorNode(session.Hardware, rule)?.Name ?? rule.SensorID;

                var status = rule.Comparison == SensorWarningComparison.Above
                    ? LanguageResources.SensorWarningAboveStatus
                    : LanguageResources.SensorWarningBelowStatus;

                messages.Add($"{sensorName}: {status}");

                _observedActiveWarningIDs.Add(ruleID);
            }

            // Find previously active rules that are absent from the current service state.
            foreach (var ruleID in _observedActiveWarningIDs.ToArray())
            {
                if (currentIDs.Contains(ruleID))
                {
                    continue;
                }

                var rule = session.SensorWarningRules.FirstOrDefault(item => string.Equals(item.ID, ruleID, StringComparison.OrdinalIgnoreCase));

                if (rule != null)
                {
                    var sensorName = FindSensorNode(session.Hardware, rule)?.Name ?? rule.SensorID;

                    messages.Add($"{sensorName}: {LanguageResources.AccessibilitySensorWarningCleared}");
                }

                _observedActiveWarningIDs.Remove(ruleID);
            }

            if (messages.Count > 0)
            {
                AccessibilityAnnouncement = $"{session.DisplayName}: {string.Join("; ", messages)}";
            }
        }

        /// <summary>
        /// Finds a displayed sensor node matching a warning rule.
        /// </summary>
        /// <param name="nodes">The nodes to search.</param>
        /// <param name="rule">The warning rule identifying the sensor.</param>
        /// <returns>The matching node, or <see langword="null"/> when no node matches.</returns>
        private static HardwareTreeNodeViewModel FindSensorNode(
            IEnumerable<HardwareTreeNodeViewModel> nodes,
            SensorWarningRule rule)
        {
            // Search each node and its descendants for the rule's hardware and sensor identifiers.
            foreach (var node in nodes)
            {
                if (string.Equals(node.SensorHardwareID, rule.HardwareID, StringComparison.OrdinalIgnoreCase)
                 && string.Equals(node.SensorID, rule.SensorID, StringComparison.OrdinalIgnoreCase))
                {
                    return node;
                }

                var child = FindSensorNode(node.Children, rule);

                if (child != null)
                {
                    return child;
                }
            }

            return null;
        }

        /// <summary>
        /// Notifies bindings whose state depends on whether any connection sessions exist.
        /// </summary>
        private void NotifyConnectionCollectionChanged()
        {
            Favorites.RefreshConnections();

            OnPropertyChanged(nameof(HasConnections  ));
            OnPropertyChanged(nameof(HasNoConnections));
            OnPropertyChanged(nameof(StatusText      ));
        }

        /// <summary>
        /// Refreshes hardware, status, and service-control bindings for the selected tab.
        /// </summary>
        private void NotifySelectedSessionProperties()
        {
            OnPropertyChanged(nameof(Hardware                          ));
            OnPropertyChanged(nameof(ProviderDetectionStatuses         ));
            OnPropertyChanged(nameof(DetectionStatusText               ));
            OnPropertyChanged(nameof(HasDetectionWarnings              ));
            OnPropertyChanged(nameof(HasNoProviderDetectionData        ));
            OnPropertyChanged(nameof(HasDetectionResultsWithoutWarnings));
            OnPropertyChanged(nameof(HasNeutralDetectionStatus         ));
            OnPropertyChanged(nameof(StatusText                        ));
            OnPropertyChanged(nameof(StatusBarText                     ));
            OnPropertyChanged(nameof(IsProgressVisible                 ));
            OnPropertyChanged(nameof(CanConfigureHardware              ));
            OnPropertyChanged(nameof(ShowHiddenSensors                 ));
            OnPropertyChanged(nameof(HardwareOptions                   ));
            OnPropertyChanged(nameof(OperatingSystemDescription        ));
            OnPropertyChanged(nameof(HasOperatingSystemDescription     ));
            OnPropertyChanged(nameof(IsReconnectLimitReached           ));
            OnPropertyChanged(nameof(CanRestartSelectedService         ));
            OnPropertyChanged(nameof(CanShutdownSelectedService        ));
            OnPropertyChanged(nameof(ShowSensorRecording               ));
            OnPropertyChanged(nameof(IsSensorRecording                 ));
            OnPropertyChanged(nameof(SensorRecordingButtonText         ));

            NotifyCommandStates();
        }

        /// <summary>
        /// Re-evaluates main-window commands after connection or busy state changes.
        /// </summary>
        private void NotifyCommandStates()
        {
            AddSystemCommand            .NotifyCanExecuteChanged();
            CloseSessionCommand         .NotifyCanExecuteChanged();
            EditConnectionCommand       .NotifyCanExecuteChanged();
            RetryConnectionCommand      .NotifyCanExecuteChanged();
            RestartServiceCommand       .NotifyCanExecuteChanged();
            ShutdownServiceCommand      .NotifyCanExecuteChanged();
            ShowSensorHistoryCommand    .NotifyCanExecuteChanged();
            ShowSensorWarningsCommand   .NotifyCanExecuteChanged();
            ExportCommand               .NotifyCanExecuteChanged();
            ToggleSensorRecordingCommand.NotifyCanExecuteChanged();
            OpenSettingsCommand         .NotifyCanExecuteChanged();
            OpenDonationReminderCommand .NotifyCanExecuteChanged();
            CheckForUpdatesCommand      .NotifyCanExecuteChanged();
        }

        /// <summary>
        /// Opens the donation reminder dialog.
        /// </summary>
        /// <returns>The dialog task, if the donation dialog is available.</returns>
        private Task OpenDonationReminderAsync()
        {
            return _donationDialogService?.ShowDonationAsync() ?? Task.CompletedTask;
        }

        /// <summary>
        /// Persists the current client preferences and connection profiles.
        /// </summary>
        private void SaveSettings()
        {
            _settingsStore.Save(_settings);
        }

        /// <summary>
        /// Saves and applies the selected application theme mode.
        /// </summary>
        /// <param name="themeMode">The theme mode selected by the user.</param>
        private void SetThemeMode(ApplicationThemeMode themeMode)
        {
            _settings.ThemeMode = themeMode;

            SaveSettings();

            _themeService.SetThemeMode(themeMode);
            UpdateThemeState();
        }

        /// <summary>
        /// Synchronizes theme-selection flags with the active application theme.
        /// </summary>
        private void UpdateThemeState()
        {
            IsSystemTheme = _themeService.ThemeMode == ApplicationThemeMode.System;
            IsLightTheme  = _themeService.ThemeMode == ApplicationThemeMode.Light;
            IsDarkTheme   = _themeService.ThemeMode == ApplicationThemeMode.Dark;
        }

        #endregion

        #region Events

        /// <summary>
        /// Raised once per live session when unknown PCI SMBus controllers are reported.
        /// </summary>
        public event EventHandler<UnknownSMBusCandidatesEventArgs> UnknownSMBusCandidatesDetected;

        #endregion
    }
}
