// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Globalization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides presentation state and commands for hardware monitor session.
    /// </summary>
    public sealed class HardwareMonitorSessionViewModel : ViewModelBase, IHardwareExportSource, IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorSessionViewModel"/> class.
        /// </summary>
        /// <param name="profile">The connection profile displayed by this tab.</param>
        /// <param name="client">The source of live or imported hardware data.</param>
        /// <param name="settings">The client preferences shared across sessions.</param>
        /// <param name="sessionKind">The kind of data source represented by the session.</param>
        /// <param name="closeSessionCommand">Closes this connection tab.</param>
        /// <param name="editConnectionCommand">Opens settings for this live connection.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="profile"/> is <see langword="null"/>.
        /// </exception>
        public HardwareMonitorSessionViewModel(
            HardwareMonitorConnectionProfile profile,
            IConfigurableHardwareMonitorClient client,
            HardwareMonitorSettings settings,
            HardwareMonitorSessionKind sessionKind,
            IRelayCommand<HardwareMonitorSessionViewModel> closeSessionCommand,
            IAsyncRelayCommand<HardwareMonitorSessionViewModel> editConnectionCommand)
        {
            Profile               = profile               ?? throw new ArgumentNullException(nameof(profile              ));
            Client                = client                ?? throw new ArgumentNullException(nameof(client               ));
            _settings             = settings              ?? throw new ArgumentNullException(nameof(settings             ));
            SessionKind           = sessionKind;
            CloseSessionCommand   = closeSessionCommand   ?? throw new ArgumentNullException(nameof(closeSessionCommand  ));
            EditConnectionCommand = editConnectionCommand ?? throw new ArgumentNullException(nameof(editConnectionCommand));

            SensorHistory = sessionKind == HardwareMonitorSessionKind.Live
                ? new SensorHistoryStore(TimeSpan.FromMinutes(Math.Clamp(
                    settings.SensorHistoryDurationMinutes,
                    1,
                    HardwareMonitorSettings.MaximumSensorHistoryDurationMinutes)))
                : (client as ImportedHardwareMonitorClient)?.SensorHistory;

            if (client is TcpHardwareMonitorClient tcpClient)
            {
                tcpClient.SensorHistory = SensorHistory;
            }

            RetryConnectionCommand = new RelayCommand(RestartConnectionAttempts, () => IsReconnectLimitReached);
        }

        #endregion

        #region Fields

        /// <summary>
        /// The display duration of a completed recording's status.
        /// </summary>
        private static readonly TimeSpan s_recordingNoticeDuration = TimeSpan.FromSeconds(5);

        /// <summary>
        /// The sequence number used to identify the current recording notice.
        /// </summary>
        private int _recordingNoticeVersion;

        /// <summary>
        /// The current recording writer.
        /// </summary>
        private SensorRecording _sensorRecording;

        /// <summary>
        /// The writer initialization task for the current start request.
        /// </summary>
        private Task<SensorRecording> _sensorRecordingStart;

        /// <summary>
        /// The task that processes the writer's completion and updates the session status.
        /// </summary>
        private Task _sensorRecordingObserver;

        /// <summary>
        /// The snapshot already available when capture was enabled.
        /// </summary>
        private HardwareMonitorSnapshot _sensorRecordingBaseline;

        /// <summary>
        /// Whether a stop has been requested for the current recording.
        /// </summary>
        private bool _isSensorRecordingStopping;

        private string _sensorRecordingStatusText = string.Empty;

        /// <summary>
        /// Holds the current recording notice and its formatting arguments.
        /// </summary>
        private LocalizedMessage _recordingStatusMessage;

        /// <summary>
        /// Cancels connection and update work when the session closes.
        /// </summary>
        private readonly CancellationTokenSource                       _cancellationTokenSource = new();

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private readonly object                                        _delayLock = new();

        /// <summary>
        /// Locates displayed hardware nodes by their service identifiers.
        /// </summary>
        private readonly Dictionary<string, HardwareTreeNodeViewModel> _hardwareNodesByID = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Holds the active warning identifiers last applied to the tree.
        /// </summary>
        private readonly HashSet<string>                               _appliedActiveWarningRuleIDs = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Wakes connection attempts after an explicit retry request.
        /// </summary>
        private readonly SemaphoreSlim                                 _reconnectSignal = new(0, 1);

        /// <summary>
        /// Serializes hardware refresh operations for this session.
        /// </summary>
        private readonly SemaphoreSlim                                 _refreshSemaphore = new(1, 1);

        /// <summary>
        /// Holds the client preferences shared with this session.
        /// </summary>
        private readonly HardwareMonitorSettings                       _settings;

        /// <summary>
        /// Holds the service rules last loaded for this connection.
        /// </summary>
        private IReadOnlyList<SensorWarningRule>                       _sensorWarningRules = Array.Empty<SensorWarningRule>();

        /// <summary>
        /// Holds the rules last applied to the tree.
        /// </summary>
        private IReadOnlyList<SensorWarningRule>                       _appliedSensorWarningRules = Array.Empty<SensorWarningRule>();

        /// <summary>
        /// Holds the last reconciled hardware models in the service's order.
        /// </summary>
        private IReadOnlyList<HardwareModel>                           _synchronizedHardwareItems = Array.Empty<HardwareModel>();

        private string                                                 _sensorWarningLoadError = string.Empty;

        /// <summary>
        /// Interrupts a pending refresh or reconnect delay.
        /// </summary>
        private CancellationTokenSource                                _delayCancellationTokenSource;
        private int                                                    _connectionAttemptCount;

        /// <summary>
        /// Tracks whether session resources have been released.
        /// </summary>
        private bool                                                   _disposed;

        /// <summary>
        /// Signals an immediate connection attempt after settings change.
        /// </summary>
        private int                                                    _immediateConnectionRequested;
        private bool                                                   _isActive;
        private bool                                                   _isConnected;
        private bool                                                   _isConnecting = true;
        private bool                                                   _isProgressVisible;
        private bool                                                   _isReconnectLimitReached;

        /// <summary>
        /// Counts open history windows that require the connection's normal delivery interval.
        /// </summary>
        private int                                                    _historyViewerCount;

        /// <summary>
        /// Counts on-screen displays showing sensors from this connection.
        /// </summary>
        private int                                                    _onScreenDisplayViewerCount;

        /// <summary>
        /// Tracks whether the session update loop has started.
        /// </summary>
        private bool                                                   _started;

        /// <summary>
        /// Holds the last service round-trip duration in milliseconds.
        /// </summary>
        private long?                                                  _lastPingDurationMilliseconds;

        /// <summary>
        /// Holds the last sensor refresh duration in milliseconds.
        /// </summary>
        private long?                                                  _lastSensorUpdateDurationMilliseconds;

        /// <summary>
        /// Holds a received snapshot until the hardware tree can be updated.
        /// </summary>
        private HardwareMonitorSnapshot                                _pendingSnapshot;

        /// <summary>
        /// Counts hardware-tree updates applied to the selected session.
        /// </summary>
        private int                                                    _hardwareTreeRevision;

        /// <summary>
        /// Tracks unknown-SMBus notifications across periodic snapshots.
        /// </summary>
        private bool                                                   _unknownSMBusCandidatesNotified;

        private IReadOnlyList<SMBusCandidateModel>                     _unknownSMBusCandidates = Array.Empty<SMBusCandidateModel>();
        private string                                                 _cpuModel = string.Empty;
        private string                                                 _driverAssemblyVersion = string.Empty;
        private string                                                 _driverHash = string.Empty;
        private IReadOnlyList<ProviderDiscoveryStatusModel>            _providerDiagnostics = Array.Empty<ProviderDiscoveryStatusModel>();
        private IReadOnlyList<ProviderDetectionStatusViewModel>        _providerDetectionStatuses = Array.Empty<ProviderDetectionStatusViewModel>();
        private int                                                    _detectionWarningCount;

        /// <summary>
        /// Counts polling cycles until the next connection health check.
        /// </summary>
        private int                                                    _pingCycleCount;
        private string                                                 _statusText = LanguageResources.InitializingHardwareMonitor;

        /// <summary>
        /// Holds the resource key and arguments for the current connection status message.
        /// </summary>
        private LocalizedMessage                                       _statusMessage = new(nameof(LanguageResources.InitializingHardwareMonitor));

        /// <summary>
        /// Holds the snapshot used by the current connection statistics label.
        /// </summary>
        private HardwareMonitorSnapshot                                _statusSnapshot;

        /// <summary>
        /// Tracks the session's background update loop.
        /// </summary>
        private Task                                                   _updateTask;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether the session accepts snapshots for recording.
        /// </summary>
        public bool IsSensorRecording => _sensorRecording != null && !_isSensorRecordingStopping;

        /// <summary>
        /// Gets whether recording is starting or stopping.
        /// </summary>
        public bool IsSensorRecordingTransitioning => _sensorRecordingStart != null || _isSensorRecordingStopping;

        /// <summary>
        /// Gets the writer task associated with the session's recording.
        /// </summary>
        /// <value>The writer task, or <see langword="null"/> when the session has no associated writer.</value>
        internal Task SensorRecordingCompletion => _sensorRecording?.Completion;

        /// <summary>
        /// Gets the elapsed time or recording message, or an empty string when neither is displayed.
        /// </summary>
        public string SensorRecordingStatusText
        {
            get => _sensorRecordingStatusText;
            private set => SetField(ref _sensorRecordingStatusText, value);
        }

        /// <summary>
        /// Gets the connection profile represented by this session.
        /// </summary>
        public HardwareMonitorConnectionProfile Profile { get; }

        /// <summary>
        /// Gets the client used for service requests in this session.
        /// </summary>
        internal IConfigurableHardwareMonitorClient Client { get; }

        /// <summary>
        /// Gets the hardware tree displayed in this connection tab.
        /// </summary>
        public ObservableCollectionEx<HardwareTreeNodeViewModel> Hardware { get; } = new();

        /// <summary>
        /// Gets the number of hardware-tree updates applied to this session.
        /// </summary>
        public int HardwareTreeRevision => _hardwareTreeRevision;

        /// <summary>
        /// Gets the latest received snapshot, including snapshots deferred for an inactive tab.
        /// </summary>
        internal HardwareMonitorSnapshot LatestSnapshot { get; private set; }

        /// <summary>
        /// Gets the in-memory history for this live connection, or <see langword="null"/> for imported data.
        /// </summary>
        public SensorHistoryStore SensorHistory { get; }

        /// <summary>
        /// Gets whether the connection and its in-memory history have been released.
        /// </summary>
        public bool IsDisposed => _disposed;

        /// <summary>
        /// Gets the close session command.
        /// </summary>
        public IRelayCommand<HardwareMonitorSessionViewModel> CloseSessionCommand { get; }

        /// <summary>
        /// Gets the edit connection command.
        /// </summary>
        public IAsyncRelayCommand<HardwareMonitorSessionViewModel> EditConnectionCommand { get; }

        /// <summary>
        /// Gets the retry connection command.
        /// </summary>
        public IRelayCommand RetryConnectionCommand { get; }

        /// <summary>
        /// Gets the kind of data source represented by this session.
        /// </summary>
        public HardwareMonitorSessionKind SessionKind { get; }

        /// <summary>
        /// Gets the stable identifier of this connection profile.
        /// </summary>
        public string ID => Profile.ID;

        /// <summary>
        /// Gets the service-owned sensor warning rules last loaded for this connection.
        /// </summary>
        public IReadOnlyList<SensorWarningRule> SensorWarningRules => _sensorWarningRules;

        /// <summary>
        /// Gets the warning identifiers active in the latest service update.
        /// </summary>
        public IReadOnlyList<string> ActiveSensorWarningRuleIDs =>
            (Client as IHardwareMonitorSensorWarningClient)?.ActiveSensorWarningRuleIDs
            ?? Array.Empty<string>();

        /// <summary>
        /// Gets whether the connected user can change service warning rules.
        /// </summary>
        public bool CanManageSensorWarnings =>
            CanManageServiceConfiguration && Client is IHardwareMonitorSensorWarningClient;

        /// <summary>
        /// Gets the last error encountered while loading service warning rules.
        /// </summary>
        public string SensorWarningLoadError
        {
            get => _sensorWarningLoadError;
            private set => SetField(ref _sensorWarningLoadError, value ?? string.Empty);
        }

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public string DisplayName => string.IsNullOrWhiteSpace(Profile.Name)
            ? Profile.ConnectionOptions?.Host ?? string.Empty
            : Profile.Name;

        /// <summary>
        /// Gets the connection summary.
        /// </summary>
        public string ConnectionSummary => IsImported
            ? string.Empty
            : $"{Profile.ConnectionOptions?.Host}:{Profile.ConnectionOptions?.Port}";

        /// <summary>
        /// Gets the unknown SMBus candidates first observed in this live session.
        /// </summary>
        public IReadOnlyList<SMBusCandidateModel> UnknownSMBusCandidates => _unknownSMBusCandidates;

        /// <summary>
        /// Gets the CPU model associated with the unknown SMBus candidates.
        /// </summary>
        public string CPUModel => _cpuModel;

        /// <summary>
        /// Gets the BlackSharp.Driver assembly version reported by the connected service.
        /// </summary>
        public string DriverAssemblyVersion => _driverAssemblyVersion;

        /// <summary>
        /// Gets the driver hash reported by the connected service.
        /// </summary>
        public string DriverHash => _driverHash;

        /// <summary>
        /// Gets the latest provider detection results for this connection.
        /// </summary>
        public IReadOnlyList<ProviderDetectionStatusViewModel> ProviderDetectionStatuses => _providerDetectionStatuses;

        /// <summary>
        /// Gets the number of provider initialization or discovery problems.
        /// </summary>
        public int DetectionWarningCount => _detectionWarningCount;

        /// <summary>
        /// Gets whether a registered provider supplied a detection result.
        /// </summary>
        public bool HasProviderDetectionData => _providerDiagnostics.Any(diagnostic => !diagnostic.IsDisabled);

        /// <summary>
        /// Gets whether at least one provider completed a successful discovery.
        /// </summary>
        public bool HasSuccessfulProviderDetection => _providerDiagnostics.Any(diagnostic =>
            diagnostic.DiscoverySucceeded == true);

        /// <summary>
        /// Gets the compact provider detection status.
        /// </summary>
        public string DetectionStatusText => GetDetectionStatusText();

        /// <summary>
        /// Gets the operating system description.
        /// </summary>
        public string OperatingSystemDescription =>
            Client is IHardwareMonitorServiceInformationClient serviceInformationClient
                ? serviceInformationClient.ServiceOperatingSystem ?? string.Empty
                : string.Empty;

        /// <summary>
        /// Gets a value indicating whether this instance has operating system description.
        /// </summary>
        public bool HasOperatingSystemDescription =>
            !string.IsNullOrWhiteSpace(OperatingSystemDescription);

        /// <summary>
        /// Gets a value indicating whether this session contains imported hardware data.
        /// </summary>
        public bool IsImported => SessionKind == HardwareMonitorSessionKind.Imported;

        /// <summary>
        /// Gets a value indicating whether this session uses a live service connection.
        /// </summary>
        public bool IsLive => SessionKind == HardwareMonitorSessionKind.Live;

        /// <summary>
        /// Gets or sets the connection attempt count.
        /// </summary>
        public int ConnectionAttemptCount
        {
            get => _connectionAttemptCount;
            private set => SetField(ref _connectionAttemptCount, value);
        }

        /// <summary>
        /// Gets whether this session's tab is selected.
        /// </summary>
        public bool IsActive
        {
            get => _isActive;
            private set => SetField(ref _isActive, value);
        }

        /// <summary>
        /// Gets whether the session is connected to its service.
        /// </summary>
        public bool IsConnected
        {
            get => _isConnected;
            private set
            {
                if (SetField(ref _isConnected, value))
                {
                    OnPropertyChanged(nameof(CanRestartService ));
                    OnPropertyChanged(nameof(CanShutdownService));
                }
            }
        }

        /// <summary>
        /// Gets whether a connection attempt is in progress.
        /// </summary>
        public bool IsConnecting
        {
            get => _isConnecting;
            private set => SetField(ref _isConnecting, value);
        }

        /// <summary>
        /// Gets whether connection progress is visible in this tab.
        /// </summary>
        public bool IsProgressVisible
        {
            get => _isProgressVisible;
            private set => SetField(ref _isProgressVisible, value);
        }

        /// <summary>
        /// Gets whether automatic reconnect attempts have reached their limit.
        /// </summary>
        public bool IsReconnectLimitReached
        {
            get => _isReconnectLimitReached;
            private set
            {
                if (SetField(ref _isReconnectLimitReached, value))
                {
                    RetryConnectionCommand.NotifyCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// Gets the maximum connection attempts.
        /// </summary>
        public int MaximumConnectionAttempts => Math.Max(
            1,
            Profile.ConnectionOptions?.MaximumConnectionAttempts ?? HardwareMonitorConnectionOptions.DefaultMaximumConnectionAttempts);

        /// <summary>
        /// Gets or sets the status text.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetField(ref _statusText, value);
        }

        /// <summary>
        /// Gets the access role.
        /// </summary>
        public HardwareMonitorAccessRole AccessRole =>
            Client is IAuthorizedHardwareMonitorClient authorized
                ? authorized.AccessRole
                : HardwareMonitorAccessRole.None;

        /// <summary>
        /// Gets the operations this session may request from the service.
        /// </summary>
        public HardwareMonitorPermissions Permissions =>
            Client is IAuthorizedHardwareMonitorClient authorized
                ? authorized.Permissions
                : HardwareMonitorPermissions.All;

        /// <summary>
        /// Gets the influence policy.
        /// </summary>
        public HardwareMonitorServiceInfluencePolicy InfluencePolicy =>
            Client is IHardwareMonitorCapabilitiesClient capabilitiesClient
                ? capabilitiesClient.Capabilities?.InfluencePolicy
                    ?? HardwareMonitorServiceInfluencePolicy.None
                : HardwareMonitorServiceInfluencePolicy.All;

        /// <summary>
        /// Gets the keep service running on exit.
        /// </summary>
        public bool KeepServiceRunningOnExit =>
            (Client as IHardwareMonitorCapabilitiesClient)?.Capabilities
                ?.KeepServiceRunningOnExit == true;

        /// <summary>
        /// Gets a value indicating whether the service starts with the operating system.
        /// </summary>
        public bool StartWithOperatingSystem =>
            (Client as IHardwareMonitorCapabilitiesClient)?.Capabilities
                ?.StartWithOperatingSystem == true;

        /// <summary>
        /// Gets the service autostart priority advertised by the connection.
        /// </summary>
        /// <value>The advertised priority. A null value indicates that the service does not expose this setting.</value>
        public HardwareMonitorServiceStartupPriority? ServiceStartupPriority =>
            (Client as IHardwareMonitorCapabilitiesClient)?.Capabilities
                ?.ServiceStartupPriority;

        /// <summary>
        /// Gets whether polling continues when the session has no subscribers.
        /// </summary>
        public bool UpdateWithoutSubscribers =>
            (Client as IHardwareMonitorCapabilitiesClient)?.Capabilities
                ?.UpdateWithoutSubscribers ?? true;

        /// <summary>
        /// Gets the service update interval.
        /// </summary>
        public TimeSpan ServiceUpdateInterval
        {
            get
            {
                if (Client is IAuthorizedHardwareMonitorClient authorized)
                {
                    return authorized.ServiceUpdateInterval;
                }

                return GetRequestedUpdateInterval();
            }
        }

        /// <summary>
        /// Gets an independent copy of the category-specific service update interval overrides.
        /// </summary>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals =>
            Client is IAuthorizedHardwareMonitorClient authorized
                ? authorized.HardwareCategoryUpdateIntervals?.Clone() ?? new HardwareCategoryUpdateIntervals()
                : new HardwareCategoryUpdateIntervals();

        /// <summary>
        /// Gets a value indicating whether configure hardware can be performed.
        /// </summary>
        public bool CanConfigureHardware =>
            (Permissions & HardwareMonitorPermissions.ConfigureHardwareMonitoring) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeHardwareMonitoring)
         && Client is IHardwareMonitorAdministrationClient;

        /// <summary>
        /// Gets a value indicating whether a new report can be requested from the session.
        /// </summary>
        public bool CanReadHardwareReport =>
            IsLive
         && (Permissions & HardwareMonitorPermissions.ReadHardwareReports) != 0;

        /// <summary>
        /// Gets whether the connected service exposes recorded sensor history.
        /// </summary>
        public bool CanReadRecordedHistory =>
            IsConnected
         && Client is IRecordedSensorHistoryClient
         && (Client as IHardwareMonitorCapabilitiesClient)?.Capabilities?.SupportsRecordedSensorHistory == true;

        /// <summary>
        /// Gets the newest imported observation timestamp, or <see langword="null"/> when unavailable.
        /// </summary>
        public DateTime? RecordedHistoryEndUtc => (Client as ImportedHardwareMonitorClient)?.RecordedHistoryEndUtc;

        /// <summary>
        /// Gets a value indicating whether configure service update can be performed.
        /// </summary>
        public bool CanConfigureServiceUpdate =>
            (Permissions & HardwareMonitorPermissions.ConfigureServiceUpdate) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeUpdateInterval);

        /// <summary>
        /// Gets a value indicating whether manage credentials can be performed.
        /// </summary>
        public bool CanManageCredentials =>
            (Permissions & HardwareMonitorPermissions.ManageCredentials) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeCredentials)
         && Client is IHardwareMonitorAdministrationClient;

        /// <summary>
        /// Gets a value indicating whether manage service configuration can be performed.
        /// </summary>
        public bool CanManageServiceConfiguration =>
            (Permissions & HardwareMonitorPermissions.ManageServiceConfiguration) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration)
         && Client is IHardwareMonitorAdministrationClient;

        /// <summary>
        /// Gets a value indicating whether manage application updates can be performed.
        /// </summary>
        public bool CanManageApplicationUpdates =>
            (Permissions & HardwareMonitorPermissions.ManageApplicationUpdates) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates);

        /// <summary>
        /// Gets a value indicating whether the authenticated user can restart the connected service.
        /// </summary>
        public bool CanRestartService =>
            IsLive
         && IsConnected
         && (Permissions & HardwareMonitorPermissions.RestartService) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.Restart)
         && Client is IHardwareMonitorAdministrationClient;

        /// <summary>
        /// Gets a value indicating whether the authenticated user can shut down the connected service.
        /// </summary>
        public bool CanShutdownService =>
            IsLive
         && IsConnected
         && (Permissions & HardwareMonitorPermissions.ShutdownService) != 0
         && HasInfluence(HardwareMonitorServiceInfluencePolicy.Shutdown)
         && Client is IHardwareMonitorAdministrationClient;

        /// <summary>
        /// Gets whether this session monitors the local service.
        /// </summary>
        public bool IsLocalConnection =>
            IsLive && HardwareMonitorHost.IsLoopback(Profile.ConnectionOptions?.Host);

        #endregion

        #region Public

        /// <summary>
        /// Loads sensor warning rules from the connected service.
        /// </summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A task that completes after the rules and indicators are updated.</returns>
        public async Task RefreshSensorWarningRulesAsync(CancellationToken cancellationToken)
        {
            if (!IsLive || Client is not IHardwareMonitorSensorWarningClient warningClient)
            {
                return;
            }

            var rules = await warningClient.GetSensorWarningRulesAsync(cancellationToken).ConfigureAwait(true);

            _sensorWarningRules    = rules.ToArray();
            SensorWarningLoadError = string.Empty;

            ApplySensorWarningStateToNodes();
        }

        /// <summary>
        /// Saves a sensor warning rule through the connected service.
        /// </summary>
        /// <param name="rule">The rule to create or update.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A task that completes after the service rules are reloaded.</returns>
        public async Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken)
        {
            if (!CanManageSensorWarnings || Client is not IHardwareMonitorSensorWarningClient warningClient)
            {
                throw new InvalidOperationException("Sensor warning configuration is not permitted.");
            }

            await warningClient.UpsertSensorWarningRuleAsync(rule, cancellationToken).ConfigureAwait(true);
            await RefreshSensorWarningRulesAsync(cancellationToken).ConfigureAwait(true);
        }

        /// <summary>
        /// Deletes a sensor warning rule through the connected service.
        /// </summary>
        /// <param name="ruleID">The identifier to remove.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A task that completes after the service rules are reloaded.</returns>
        public async Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken)
        {
            if (!CanManageSensorWarnings || Client is not IHardwareMonitorSensorWarningClient warningClient)
            {
                throw new InvalidOperationException("Sensor warning configuration is not permitted.");
            }

            await warningClient.RemoveSensorWarningRuleAsync(ruleID, cancellationToken).ConfigureAwait(true);
            await RefreshSensorWarningRulesAsync(cancellationToken).ConfigureAwait(true);
        }

        /// <summary>
        /// Starts hardware discovery and the session update loop.
        /// </summary>
        /// <returns>A task that completes after session startup.</returns>
        public async Task StartAsync()
        {
            if (_disposed || _started)
            {
                return;
            }

            _started = true;

            if (IsImported)
            {
                var snapshot = await Client
                    .DiscoverHardwareAsync(_cancellationTokenSource.Token)
                    .ConfigureAwait(true);

                ApplySnapshotToTree(snapshot);

                _lastSensorUpdateDurationMilliseconds = snapshot.SensorUpdateDurationMilliseconds;

                SetStatusMessage(nameof(LanguageResources.ImportedHardwareDataStatusFormat), snapshot.TimestampUtc.ToLocalTime());

                ConnectionAttemptCount  = 0;
                IsConnected             = true;
                IsConnecting            = false;
                IsProgressVisible       = false;
                IsReconnectLimitReached = false;

                NotifyServiceInformationChanged();

                return;
            }

            Client.UpdateInterval = GetDeliveryInterval();

            // Start connection-state timing before the first attempt, then keep the background loop alive for retries and
            // periodic refreshes.
            BeginConnectionAttempts();

            await TryConnectAsync().ConfigureAwait(true);

            if (!_disposed && _updateTask == null)
            {
                _updateTask = RunUpdateLoopAsync(_cancellationTokenSource.Token);
            }
        }

        /// <summary>
        /// Applies a changed local category order to the current hardware tree.
        /// </summary>
        public void ApplyHardwareDisplayOrder()
        {
            if (_disposed || Hardware.Count < 2)
            {
                return;
            }

            var orderedNodes = Hardware
                .OrderBy(node => HardwareKindDisplayOrder.GetRank(
                    node.HardwareKind ?? HardwareKind.Unknown,
                    _settings.HardwareDisplayOrder))
                .ToArray();

            // Reorder the collection in place to avoid losing the current selection and expanded state of the tree nodes.
            for (int targetIndex = 0; targetIndex < orderedNodes.Length; ++targetIndex)
            {
                var currentIndex = Hardware.IndexOf(orderedNodes[targetIndex]);

                if (currentIndex != targetIndex)
                {
                    Hardware.Move(currentIndex, targetIndex);
                }
            }
        }

        /// <summary>
        /// Sets the refresh cadence according to whether this tab is selected.
        /// </summary>
        /// <param name="active">Whether this is the selected connection tab.</param>
        public void SetActive(bool active)
        {
            // Ignore activation changes after disposal; active sessions use the normal delivery
            // interval and immediately apply any snapshot deferred while inactive.
            if (_disposed)
            {
                return;
            }

            IsActive = active;

            if (IsLive)
            {
                Client.UpdateInterval = GetDeliveryInterval();
            }

            if (active)
            {
                ApplyPendingHardwareTree();
            }

            lock (_delayLock)
            {
                _delayCancellationTokenSource?.Cancel();
            }

            if (IsLive && _started && IsConnected)
            {
                _ = RefreshAsync();
            }
        }

        /// <summary>
        /// Increments the history-viewer count and recalculates the client update interval.
        /// </summary>
        public void RegisterHistoryViewer()
        {
            if (_disposed || !IsLive)
            {
                return;
            }

            ++_historyViewerCount;

            Client.UpdateInterval = GetDeliveryInterval();
        }

        /// <summary>
        /// Decrements the history-viewer count and recalculates the client update interval.
        /// </summary>
        public void UnregisterHistoryViewer()
        {
            if (_disposed || _historyViewerCount == 0)
            {
                return;
            }

            --_historyViewerCount;

            Client.UpdateInterval = GetDeliveryInterval();
        }

        /// <summary>
        /// Registers a visible on-screen display for this connection.
        /// </summary>
        public void RegisterOnScreenDisplayViewer()
        {
            if (_disposed || !IsLive)
            {
                return;
            }

            ++_onScreenDisplayViewerCount;

            Client.UpdateInterval = GetDeliveryInterval();

            if (_pendingSnapshot != null)
            {
                ApplySnapshotToTree(_pendingSnapshot);
            }
        }

        /// <summary>
        /// Removes an on-screen display registration from this connection.
        /// </summary>
        public void UnregisterOnScreenDisplayViewer()
        {
            if (_disposed || _onScreenDisplayViewerCount == 0)
            {
                return;
            }

            --_onScreenDisplayViewerCount;

            Client.UpdateInterval = GetDeliveryInterval();
        }

        /// <summary>
        /// Applies edited transport and subscription settings to this session.
        /// </summary>
        /// <param name="profile">The connection profile to apply.</param>
        public void ApplyConnectionProfile(HardwareMonitorConnectionProfile profile)
        {
            if (IsImported)
            {
                throw new NotSupportedException("Imported hardware data is read-only.");
            }

            if (profile == null)
            {
                return;
            }

            // Clone mutable options because the editor model and active client must not share live collections.
            Profile.Name                = profile.Name;
            Profile.IsEnabled           = profile.IsEnabled;
            Profile.ConnectionOptions   = profile.ConnectionOptions?.Clone() ?? new HardwareMonitorConnectionOptions();
            Profile.SubscriptionOptions = profile.SubscriptionOptions?.Clone()
                ?? new HardwareMonitorSubscriptionOptions();

            Client.ApplyConnectionOptions(Profile.ConnectionOptions);

            Client.IncludeHiddenSensors = Profile.SubscriptionOptions.IncludeHiddenSensors;
            Client.HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(Profile.SubscriptionOptions.HardwareOptions);
            Client.UpdateInterval       = GetDeliveryInterval();
            Client.RediscoveryInterval  = Profile.SubscriptionOptions.RediscoveryInterval;

            LatestSnapshot = null;

            OnPropertyChanged(nameof(DisplayName              ));
            OnPropertyChanged(nameof(ConnectionSummary        ));
            OnPropertyChanged(nameof(MaximumConnectionAttempts));
            OnPropertyChanged(nameof(IsLocalConnection        ));

            IsConnected = false;

            // Connection identity changed, so discard topology and timing state before reconnecting.
            Hardware.Clear();
            _hardwareNodesByID.Clear();

            _synchronizedHardwareItems = Array.Empty<HardwareModel>();

            _pendingSnapshot                      = null;
            _lastPingDurationMilliseconds         = null;
            _lastSensorUpdateDurationMilliseconds = null;
            _pingCycleCount                       = 0;

            RestartConnectionAttempts();
        }

        /// <summary>
        /// Applies hardware discovery and hidden-sensor settings to this connection.
        /// </summary>
        /// <param name="includeHiddenSensors">Whether hidden sensors appear in the tree.</param>
        /// <param name="hardwareOptions">The hardware categories and discovery options.</param>
        public void ApplyHardwareSettings(bool includeHiddenSensors, HardwareMonitorHardwareOptions hardwareOptions)
        {
            if (!CanConfigureHardware)
            {
                return;
            }

            Client.IncludeHiddenSensors = includeHiddenSensors;
            Client.HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(hardwareOptions);

            var subscriptionOptions = Profile.SubscriptionOptions
                ?? new HardwareMonitorSubscriptionOptions();

            Profile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = subscriptionOptions.UpdateMode,
                UpdateInterval       = subscriptionOptions.UpdateInterval,
                RediscoveryInterval  = subscriptionOptions.RediscoveryInterval,
                IncludeHiddenSensors = includeHiddenSensors,
                HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(hardwareOptions),
            };

            // A hardware filter can change topology, so discard the current tree and pending delta baseline before the
            // next discovery.
            Hardware.Clear();
            _hardwareNodesByID.Clear();

            _synchronizedHardwareItems = Array.Empty<HardwareModel>();

            _pendingSnapshot                      = null;
            _lastPingDurationMilliseconds         = null;
            _lastSensorUpdateDurationMilliseconds = null;
            _pingCycleCount                       = 0;

            LatestSnapshot = null;
            OnPropertyChanged(nameof(LatestSnapshot));

            _ = ApplyHardwareSettingsAsync();
        }

        /// <summary>
        /// Applies a temperature unit to every currently displayed hardware node.
        /// </summary>
        /// <param name="temperatureUnit">The temperature unit to use for sensor-value presentation.</param>
        public void ApplyTemperatureUnit(TemperatureUnit temperatureUnit)
        {
            foreach (var hardware in Hardware)
            {
                hardware.ApplyTemperatureUnit(temperatureUnit);
            }
        }

        /// <summary>
        /// Requests a new hardware polling interval from the connected service.
        /// </summary>
        /// <param name="interval">The requested hardware polling interval.</param>
        /// <param name="cancellationToken">Cancels the service request.</param>
        /// <returns>A task that completes after the service responds.</returns>
        /// <exception cref="UnauthorizedAccessException">Thrown when the operation cannot be completed.</exception>
        public async Task SetServiceUpdateIntervalAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            if (!CanConfigureServiceUpdate
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException("The authenticated role cannot change the service update interval.");
            }

            await administrationClient.SetServiceUpdateIntervalAsync(interval, cancellationToken).ConfigureAwait(true);

            Client.UpdateInterval = GetDeliveryInterval();

            OnPropertyChanged(nameof(ServiceUpdateInterval));
        }

        /// <summary>
        /// Replaces the category-specific service update interval overrides.
        /// </summary>
        /// <param name="intervals">The interval overrides to apply.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="intervals"/> is <see langword="null"/>.</exception>
        /// <exception cref="UnauthorizedAccessException">Thrown when the operation cannot be completed.</exception>
        public async Task SetHardwareCategoryUpdateIntervalsAsync(
            HardwareCategoryUpdateIntervals intervals,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(intervals);

            if (!CanConfigureServiceUpdate
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException(
                    "The authenticated role cannot change the hardware-category update intervals.");
            }

            await administrationClient.SetHardwareCategoryUpdateIntervalsAsync(intervals, cancellationToken)
                .ConfigureAwait(true);

            Client.UpdateInterval = GetDeliveryInterval();

            OnPropertyChanged(nameof(HardwareCategoryUpdateIntervals));
        }

        /// <summary>
        /// Requests the current service configuration.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The service configuration returned by the client.</returns>
        /// <exception cref="UnauthorizedAccessException">Thrown when the operation cannot be completed.</exception>
        public async Task<HardwareMonitorServiceConfigurationResult> GetServiceConfigurationAsync(
            CancellationToken cancellationToken)
        {
            if (!CanManageServiceConfiguration
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException("The authenticated role cannot read the service configuration.");
            }

            return await administrationClient.GetServiceConfigurationAsync(cancellationToken).ConfigureAwait(true);
        }

        /// <summary>
        /// Reads recorded observations for one sensor and a requested time interval from the connected service.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="startUtc">The inclusive interval beginning.</param>
        /// <param name="endUtc">The inclusive interval end.</param>
        /// <param name="maximumSamples">The maximum number of returned observations.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Time-ordered recorded observations.</returns>
        public Task<IReadOnlyList<SensorHistoryPoint>> GetRecordedSensorHistoryAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            if (!CanReadRecordedHistory)
            {
                throw new InvalidOperationException("Recorded sensor history is unavailable for this session.");
            }

            return ((IRecordedSensorHistoryClient)Client).GetRecordedSensorHistoryAsync(
                hardwareID,
                sensorID,
                startUtc,
                endUtc,
                maximumSamples,
                cancellationToken);
        }

        /// <summary>
        /// Applies service settings through the current administrator connection.
        /// </summary>
        /// <param name="configuration">The requested service settings.</param>
        /// <param name="cancellationToken">Cancels the service request.</param>
        /// <returns>A task that completes after the service responds.</returns>
        /// <exception cref="UnauthorizedAccessException">Thrown when the operation cannot be completed.</exception>
        public async Task UpdateServiceConfigurationAsync(
            HardwareMonitorServiceConfiguration configuration,
            CancellationToken cancellationToken)
        {
            if (!CanManageServiceConfiguration
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException("The authenticated role cannot manage the service configuration.");
            }

            await administrationClient.UpdateServiceConfigurationAsync(configuration, cancellationToken).ConfigureAwait(true);

            Client.UpdateInterval = GetDeliveryInterval();

            OnPropertyChanged(nameof(ServiceUpdateInterval));
            OnPropertyChanged(nameof(HardwareCategoryUpdateIntervals));
        }

        /// <summary>
        /// Applies credential changes through the current administrator connection.
        /// </summary>
        /// <param name="credentials">The requested credential changes.</param>
        /// <param name="cancellationToken">Cancels the service request.</param>
        /// <returns>A task that completes after the service responds.</returns>
        /// <exception cref="UnauthorizedAccessException">Thrown when the operation cannot be completed.</exception>
        public async Task UpdateCredentialsAsync(
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken)
        {
            if (!CanManageCredentials
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException("The authenticated role cannot manage credentials.");
            }

            await administrationClient.UpdateCredentialsAsync(credentials, cancellationToken).ConfigureAwait(true);
        }

        /// <summary>
        /// Requests a service restart and resets the session's connection state.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The service command result.</returns>
        public async Task<HardwareMonitorCommandResult> RestartServiceAsync(CancellationToken cancellationToken)
        {
            if (!CanRestartService
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException("The authenticated role cannot restart the service.");
            }

            HardwareMonitorCommandResult result;

            try
            {
                result = await administrationClient.RestartServiceAsync(cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                result = HardwareMonitorCommandResult.Failed(exception.Message);
            }

            if (result.IsSuccess)
            {
                SetStatusMessage(nameof(LanguageResources.ServiceRestartRequestedStatus));
            }
            else
            {
                SetStatusMessage(nameof(LanguageResources.ServiceControlFailedFormat), result.Message);
            }

            return result;
        }

        /// <summary>
        /// Requests shutdown of the connected monitoring service and pauses automatic reconnects.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The service command result.</returns>
        public async Task<HardwareMonitorCommandResult> ShutdownServiceAsync(CancellationToken cancellationToken)
        {
            if (!CanShutdownService
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException("The authenticated role cannot shut down the service.");
            }

            HardwareMonitorCommandResult result;

            try
            {
                result = await administrationClient.ShutdownServiceAsync(cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                result = HardwareMonitorCommandResult.Failed(exception.Message);
            }

            if (result.IsSuccess)
            {
                IsConnected             = false;
                IsConnecting            = false;
                IsReconnectLimitReached = true;

                SetStatusMessage(nameof(LanguageResources.ServiceShutdownStatus));
            }
            else
            {
                SetStatusMessage(nameof(LanguageResources.ServiceControlFailedFormat), result.Message);
            }

            return result;
        }

        /// <summary>
        /// Applies service settings and credential changes as one administration request.
        /// </summary>
        /// <param name="configuration">The requested service settings.</param>
        /// <param name="credentials">The requested credential changes.</param>
        /// <param name="cancellationToken">Cancels the service request.</param>
        /// <returns>A task that completes after the service responds.</returns>
        /// <exception cref="UnauthorizedAccessException">Thrown when the operation cannot be completed.</exception>
        public async Task UpdateServiceConfigurationAndCredentialsAsync(
            HardwareMonitorServiceConfiguration configuration,
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken)
        {
            if (!CanManageServiceConfiguration
             || !CanManageCredentials
             || Client is not IHardwareMonitorAdministrationClient administrationClient)
            {
                throw new UnauthorizedAccessException(
                    "The authenticated role cannot manage the service configuration and credentials.");
            }

            await administrationClient.UpdateServiceConfigurationAndCredentialsAsync(
                configuration,
                credentials,
                cancellationToken).ConfigureAwait(true);

            Client.UpdateInterval = GetDeliveryInterval();

            OnPropertyChanged(nameof(ServiceUpdateInterval          ));
            OnPropertyChanged(nameof(HardwareCategoryUpdateIntervals));
        }

        /// <summary>
        /// Requests a hardware report from the session client.
        /// </summary>
        /// <param name="reportKind">The requested report detail level.</param>
        /// <param name="cancellationToken">Cancels report generation.</param>
        /// <returns>The requested hardware report.</returns>
        public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
            HardwareMonitorReportKind reportKind,
            CancellationToken cancellationToken)
        {
            return Client.GetHardwareReportAsync(reportKind, cancellationToken);
        }

        /// <summary>
        /// Requests ACPI tables from the session client.
        /// </summary>
        /// <param name="cancellationToken">A token used to cancel the read.</param>
        /// <returns>The captured ACPI tables and any read issues.</returns>
        public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            return Client.GetACPITablesAsync(cancellationToken);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cancellationTokenSource.Cancel();

            // Wait for any pending writer initialization and drain its recording queue.
            try
            {
                var recording = _sensorRecording ?? _sensorRecordingStart?.GetAwaiter().GetResult();
                recording?.StopAsync().GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Continue with client disposal after a recording error.
            }

            // Wake pending reconnect and refresh delays during disposal.
            lock (_delayLock)
            {
                _delayCancellationTokenSource?.Cancel();
                _delayCancellationTokenSource?.Dispose();
                _delayCancellationTokenSource = null;
            }

            Client.Dispose();

            SensorHistory?.Clear();

            _cancellationTokenSource.Dispose();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Refreshes the hardware tree's presentation text and the connection's status labels.
        /// </summary>
        internal void RefreshLocalization()
        {
            // Reformat the localized text of each displayed hardware branch.
            foreach (var hardware in Hardware)
            {
                hardware.RefreshLocalization();
            }

            RefreshProviderDetectionStatuses();

            if (_statusSnapshot != null)
            {
                UpdateStatusText(_statusSnapshot);
            }
            else if (_statusMessage != null)
            {
                StatusText = _statusMessage.Text;
            }

            if (_recordingStatusMessage != null)
            {
                SensorRecordingStatusText = _recordingStatusMessage.Text;
            }
            else if (_sensorRecording != null)
            {
                SensorRecordingStatusText = FormatRecordingElapsed(_sensorRecording);
            }

            LocalizationRefreshed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Starts snapshot capture for a connected live session that is idle.
        /// </summary>
        /// <param name="parentFolder">The existing directory in which to create the recording folder.</param>
        /// <returns>A task that completes after the recording starts, startup fails or the request is skipped.</returns>
        internal async Task StartSensorRecordingAsync(string parentFolder)
        {
            if (_disposed || !IsLive || !IsConnected || IsSensorRecording || IsSensorRecordingTransitioning)
            {
                return;
            }

            // Invalidate the previous notice timer and clear its message for the new recording.
            ++_recordingNoticeVersion;

            _recordingStatusMessage   = null;
            SensorRecordingStatusText = string.Empty;

            try
            {
                _sensorRecordingStart = SensorRecording.StartAsync(parentFolder, DisplayName, OperatingSystemDescription);
                NotifySensorRecordingState();

                var recording = await _sensorRecordingStart.ConfigureAwait(true);

                if (_disposed)
                {
                    return;
                }

                // Remember the current snapshot so a repeated update does not replay it into the recording.
                _sensorRecordingBaseline = Client.CurrentSnapshot ?? LatestSnapshot;
                _sensorRecording         = recording;

                SensorRecordingStatusText = FormatRecordingElapsed(recording);
                _sensorRecordingObserver = ObserveSensorRecordingAsync(recording);

                _ = UpdateSensorRecordingElapsedAsync(recording);
            }
            catch (Exception)
            {
                if (!_disposed)
                {
                    ShowRecordingNotice(new LocalizedMessage(nameof(LanguageResources.SensorRecordingFailed)));
                }
            }
            finally
            {
                _sensorRecordingStart = null;

                if (!_disposed)
                {
                    NotifySensorRecordingState();
                }
            }
        }

        /// <summary>
        /// Stops capture and completes the queue for the active recording.
        /// </summary>
        /// <returns>A task that waits for the writer result to be processed when a recording is active.</returns>
        internal async Task StopSensorRecordingAsync()
        {
            if (!IsSensorRecording)
            {
                return;
            }

            _isSensorRecordingStopping = true;
            _recordingStatusMessage    = new LocalizedMessage(nameof(LanguageResources.SensorRecordingSaving));

            SensorRecordingStatusText  = _recordingStatusMessage.Text;

            NotifySensorRecordingState();

            _ = _sensorRecording.StopAsync();
            await _sensorRecordingObserver.ConfigureAwait(true);
        }

        /// <summary>
        /// Applies the deferred snapshot to the hardware tree and clears the pending snapshot.
        /// </summary>
        internal void ApplyPendingHardwareTree()
        {
            var snapshot = _pendingSnapshot;

            if (snapshot == null)
            {
                return;
            }

            _pendingSnapshot = null;

            ApplySensorWarningStateToNodes(SynchronizeHardwareNodes(snapshot.Hardware));

            ++_hardwareTreeRevision;

            OnPropertyChanged(nameof(HardwareTreeRevision));
        }

        #endregion

        #region Private

        /// <inheritdoc/>
        async Task<HardwareReportExportRequest> IHardwareExportSource.CreateReportAsync(
            HardwareExportOptions options,
            CancellationToken cancellationToken)
        {
            var selection = options.ReportOptions;

            var report = await Client.GetHardwareReportAsync(selection, cancellationToken).ConfigureAwait(true);

            HashSet<string> hardwareIDs = null;

            if (options.IncludeSensorHistory && !selection.IncludesAllCategories)
            {
                hardwareIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                CollectHardwareIDs(report.Snapshot.Hardware, hardwareIDs);
            }

            return new HardwareReportExportRequest(
                report,
                options.IncludeComputerName ? DisplayName : string.Empty,
                OperatingSystemDescription,
                options.IncludeSensorHistory ? SensorHistory?.Capture(hardwareIDs) : null);
        }

        /// <summary>
        /// Collects the devices eligible for sensor history export.
        /// </summary>
        /// <param name="devices">The devices at the current level of the report.</param>
        /// <param name="hardwareIDs">The selected device IDs.</param>
        private static void CollectHardwareIDs(IReadOnlyList<HardwareModel> devices, HashSet<string> hardwareIDs)
        {
            // Include the owners of sensor series at each level.
            foreach (var device in devices)
            {
                hardwareIDs.Add(device.HardwareID);
                CollectHardwareIDs(device.SubHardware, hardwareIDs);
            }
        }

        /// <summary>
        /// Raises change notifications for <see cref="IsSensorRecording"/> and <see cref="IsSensorRecordingTransitioning"/>.
        /// </summary>
        private void NotifySensorRecordingState()
        {
            OnPropertyChanged(nameof(IsSensorRecording             ));
            OnPropertyChanged(nameof(IsSensorRecordingTransitioning));
        }

        /// <summary>
        /// Awaits the writer, clears recording state and sets the saved or failed status for an open session.
        /// </summary>
        /// <param name="recording">The recording whose writer task is awaited.</param>
        /// <returns>A task that completes once the writer result has been processed.</returns>
        private async Task ObserveSensorRecordingAsync(SensorRecording recording)
        {
            LocalizedMessage status;

            try
            {
                await recording.Completion.ConfigureAwait(true);
                status = new LocalizedMessage(nameof(LanguageResources.SensorRecordingSavedFormat), recording.OutputFolder);
            }
            catch (Exception)
            {
                status = new LocalizedMessage(nameof(LanguageResources.SensorRecordingFailed));
            }

            _sensorRecording           = null;
            _sensorRecordingBaseline   = null;
            _isSensorRecordingStopping = false;

            if (!_disposed)
            {
                ShowRecordingNotice(status);
                NotifySensorRecordingState();
            }
        }

        /// <summary>
        /// Sets the recording message and schedules its removal.
        /// </summary>
        /// <param name="message">The resource key and arguments for the recording result.</param>
        private void ShowRecordingNotice(LocalizedMessage message)
        {
            int version = ++_recordingNoticeVersion;

            _recordingStatusMessage   = message;
            SensorRecordingStatusText = message.Text;

            _ = ClearRecordingNoticeAsync(version);
        }

        /// <summary>
        /// Clears the recording message.
        /// </summary>
        /// <param name="version">The sequence number of the message to clear.</param>
        /// <returns>A task that completes after expiration or session cancellation.</returns>
        private async Task ClearRecordingNoticeAsync(int version)
        {
            try
            {
                await Task.Delay(s_recordingNoticeDuration, _cancellationTokenSource.Token).ConfigureAwait(true);

                if (!_disposed && _recordingNoticeVersion == version)
                {
                    _recordingStatusMessage   = null;
                    SensorRecordingStatusText = string.Empty;
                }
            }
            catch (OperationCanceledException) when (_disposed)
            {
            }
        }

        /// <summary>
        /// Updates the recording status with elapsed time on one-second timer ticks.
        /// </summary>
        /// <param name="recording">The recording whose duration is displayed.</param>
        /// <returns>A task that ends when capture stops or session disposal cancels the timer.</returns>
        private async Task UpdateSensorRecordingElapsedAsync(SensorRecording recording)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

            try
            {
                // Set the elapsed-time status on each timer tick for the current recording.
                while (await timer.WaitForNextTickAsync(_cancellationTokenSource.Token).ConfigureAwait(true)
                    && ReferenceEquals(recording, _sensorRecording) && IsSensorRecording)
                {
                    SensorRecordingStatusText = FormatRecordingElapsed(recording);
                }
            }
            catch (OperationCanceledException) when (_disposed)
            {
            }
        }

        /// <summary>
        /// Formats elapsed time since the recording's UTC start in whole seconds.
        /// </summary>
        /// <param name="recording">The recording whose start timestamp is used.</param>
        /// <returns>The localized status with the elapsed duration.</returns>
        private static string FormatRecordingElapsed(SensorRecording recording)
        {
            var seconds = Math.Max(0, Math.Floor((DateTime.UtcNow - recording.StartedUtc).TotalSeconds));
            var elapsed = TimeSpan.FromSeconds(seconds).ToString("c", CultureInfo.InvariantCulture);

            return string.Format(Culture.GetCurrent(), LanguageResources.SensorRecordingActiveFormat, elapsed);
        }

        /// <summary>
        /// Checks whether the service policy permits a configuration category.
        /// </summary>
        /// <param name="influence">The configuration category to check.</param>
        /// <returns>
        /// <see langword="true"/> when the category may be changed; otherwise, <see langword="false"/>.
        /// </returns>
        private bool HasInfluence(HardwareMonitorServiceInfluencePolicy influence)
        {
            return (InfluencePolicy & influence) == influence;
        }

        /// <summary>
        /// Sends updated hardware discovery settings to the connected service.
        /// </summary>
        /// <returns>A task that completes after the service applies the settings.</returns>
        private async Task ApplyHardwareSettingsAsync()
        {
            try
            {
                // Provider configuration changes require an administration-capable client.
                if (Client is not IHardwareMonitorAdministrationClient administrationClient)
                {
                    return;
                }

                await administrationClient.UpdateHardwareMonitoringAsync(
                    new HardwareMonitorSubscriptionOptions
                    {
                        IncludeHiddenSensors = Client.IncludeHiddenSensors,
                        HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(Client.HardwareOptions),
                        RediscoveryInterval  = Client.RediscoveryInterval,
                        UpdateInterval       = GetRequestedUpdateInterval(),
                    },
                    _cancellationTokenSource.Token).ConfigureAwait(true);

                // Rediscover after the server accepts options because enabled providers and topology may have changed.
                await RediscoverConnectedHardwareAsync().ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (_disposed)
            {
            }
            catch (Exception ex)
            {
                SetStatusMessage(nameof(LanguageResources.HardwareDiscoveryFailedFormat), ex.Message);
            }
        }

        /// <summary>
        /// Requests the latest hardware values and updates the visible tree.
        /// </summary>
        /// <returns>A task that completes after the hardware refresh.</returns>
        private async Task RefreshAsync()
        {
            if (_disposed || !await _refreshSemaphore.WaitAsync(0).ConfigureAwait(true))
            {
                return;
            }

            // Skip overlapping refreshes; one snapshot/delta request at a time keeps node reconciliation ordered.
            try
            {
                await ExecuteWithDelayedProgressAsync(async () =>
                {
                    Client.UpdateInterval = GetDeliveryInterval();

                    var snapshot = await Client.RefreshHardwareAsync(_cancellationTokenSource.Token).ConfigureAwait(true);

                    if (Client is not TcpHardwareMonitorClient)
                    {
                        SensorHistory?.AddSnapshot(snapshot);
                    }

                    ApplySnapshotToTree(snapshot);

                    _lastSensorUpdateDurationMilliseconds =
                        snapshot.SensorUpdateDurationMilliseconds;

                    await UpdatePingDurationAsync(false).ConfigureAwait(true);

                    UpdateStatusText(snapshot);

                    IsConnected = true;

                    NotifyServiceInformationChanged();

                    OnPropertyChanged(nameof(AccessRole                     ));
                    OnPropertyChanged(nameof(Permissions                    ));
                    OnPropertyChanged(nameof(ServiceUpdateInterval          ));
                    OnPropertyChanged(nameof(HardwareCategoryUpdateIntervals));
                    OnPropertyChanged(nameof(StartWithOperatingSystem       ));
                    OnPropertyChanged(nameof(ServiceStartupPriority         ));
                    OnPropertyChanged(nameof(CanConfigureHardware           ));
                    OnPropertyChanged(nameof(CanConfigureServiceUpdate      ));
                    OnPropertyChanged(nameof(CanManageCredentials           ));
                    OnPropertyChanged(nameof(CanManageServiceConfiguration  ));
                    OnPropertyChanged(nameof(CanRestartService              ));
                    OnPropertyChanged(nameof(CanShutdownService             ));
                }).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (_disposed)
            {
            }
            catch (ObjectDisposedException) when (_disposed)
            {
            }
            catch (Exception ex)
            {
                BeginConnectionAttempts();

                SetStatusMessage(nameof(LanguageResources.SensorUpdateFailedFormat), ex.Message);
            }
            finally
            {
                if (!_disposed)
                {
                    _refreshSemaphore.Release();
                }
            }
        }

        /// <summary>
        /// Resets reconnect state and starts connection attempts.
        /// </summary>
        private void BeginConnectionAttempts()
        {
            UpdateProviderDetectionStatuses(Array.Empty<ProviderDiscoveryStatusModel>());

            if (IsConnected)
            {
                SensorHistory?.MarkDisconnected();

                if (IsSensorRecording)
                {
                    // Clear the pre-start snapshot and queue a disconnection marker.
                    _sensorRecordingBaseline = null;
                    _sensorRecording.Capture(null);
                }
            }

            ConnectionAttemptCount  = 0;
            IsConnected             = false;
            IsConnecting            = true;
            IsReconnectLimitReached = false;

            NotifyServiceInformationChanged();
        }

        /// <summary>
        /// Discovers the connected service's hardware and initializes the tree.
        /// </summary>
        /// <returns>A task that completes after the initial hardware snapshot.</returns>
        private async Task DiscoverHardwareCoreAsync()
        {
            Client.UpdateInterval = GetDeliveryInterval();

            // Discovery supplies a complete baseline. Apply it before measuring latency and starting incremental updates.
            var snapshot = await Client.DiscoverHardwareAsync(_cancellationTokenSource.Token).ConfigureAwait(true);

            if (Client is not TcpHardwareMonitorClient)
            {
                SensorHistory?.AddSnapshot(snapshot);
            }

            ApplySnapshotToTree(snapshot);

            _lastSensorUpdateDurationMilliseconds = snapshot.SensorUpdateDurationMilliseconds;

            await UpdatePingDurationAsync(true).ConfigureAwait(true);

            UpdateStatusText(snapshot);

            ConnectionAttemptCount  = 0;
            IsConnected             = true;
            IsConnecting            = false;
            IsReconnectLimitReached = false;

            try
            {
                await RefreshSensorWarningRulesAsync(_cancellationTokenSource.Token).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                SensorWarningLoadError = ex.GetBaseException().Message;
            }

            NotifyServiceInformationChanged();

            OnPropertyChanged(nameof(AccessRole                     ));
            OnPropertyChanged(nameof(Permissions                    ));
            OnPropertyChanged(nameof(ServiceUpdateInterval          ));
            OnPropertyChanged(nameof(HardwareCategoryUpdateIntervals));
            OnPropertyChanged(nameof(StartWithOperatingSystem       ));
            OnPropertyChanged(nameof(ServiceStartupPriority         ));
            OnPropertyChanged(nameof(CanConfigureHardware           ));
            OnPropertyChanged(nameof(CanConfigureServiceUpdate      ));
            OnPropertyChanged(nameof(CanManageCredentials           ));
            OnPropertyChanged(nameof(CanManageServiceConfiguration  ));
            OnPropertyChanged(nameof(CanRestartService              ));
            OnPropertyChanged(nameof(CanShutdownService             ));
        }

        /// <summary>
        /// Runs hardware discovery with delayed progress and handles discovery errors.
        /// </summary>
        /// <returns>A task that completes after topology is refreshed.</returns>
        private async Task RediscoverConnectedHardwareAsync()
        {
            // Acquire exclusive refresh access or skip this discovery attempt.
            if (_disposed || !await _refreshSemaphore.WaitAsync(0).ConfigureAwait(true))
            {
                return;
            }

            SetStatusMessage(nameof(LanguageResources.DiscoveringHardware));

            try
            {
                await ExecuteWithDelayedProgressAsync(DiscoverHardwareCoreAsync).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (_disposed)
            {
            }
            catch (ObjectDisposedException) when (_disposed)
            {
            }
            catch (Exception ex)
            {
                BeginConnectionAttempts();

                SetStatusMessage(nameof(LanguageResources.HardwareDiscoveryFailedFormat), ex.Message);
            }
            finally
            {
                if (!_disposed)
                {
                    _refreshSemaphore.Release();
                }
            }
        }

        /// <summary>
        /// Resets connection attempts and interrupts a pending reconnect wait.
        /// </summary>
        private void RestartConnectionAttempts()
        {
            // Reset the retry budget, request an immediate attempt, and signal the retry wait.
            if (_disposed)
            {
                return;
            }

            var wasPaused = IsReconnectLimitReached;

            BeginConnectionAttempts();

            Interlocked.Exchange(ref _immediateConnectionRequested, 1);

            if (!_started)
            {
                return;
            }

            if (wasPaused)
            {
                try
                {
                    _reconnectSignal.Release();
                }
                catch (SemaphoreFullException)
                {
                }
            }
            else
            {
                lock (_delayLock)
                {
                    _delayCancellationTokenSource?.Cancel();
                }
            }
        }

        /// <summary>
        /// Connects to the monitoring service and updates session status.
        /// </summary>
        /// <returns>A task that completes after the connection attempt.</returns>
        private async Task TryConnectAsync()
        {
            if (_disposed
             || IsReconnectLimitReached
             || !await _refreshSemaphore.WaitAsync(0).ConfigureAwait(true))
            {
                return;
            }

            // Publish connection progress before dialing so the UI shows the new connection attempt immediately.
            ConnectionAttemptCount = Math.Min(MaximumConnectionAttempts, ConnectionAttemptCount + 1);
            IsConnected            = false;
            IsConnecting           = true;

            SetStatusMessage(nameof(LanguageResources.ConnectionAttemptStatusFormat), ConnectionAttemptCount, MaximumConnectionAttempts);

            try
            {
                await ExecuteWithDelayedProgressAsync(DiscoverHardwareCoreAsync).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (_disposed)
            {
            }
            catch (ObjectDisposedException) when (_disposed)
            {
            }
            catch (Exception ex)
            {
                IsConnected = false;

                var message = ex.GetBaseException().Message;

                if (ConnectionAttemptCount >= MaximumConnectionAttempts)
                {
                    IsConnecting            = false;
                    IsReconnectLimitReached = true;

                    SetStatusMessage(nameof(LanguageResources.ConnectionAttemptsExhaustedFormat), MaximumConnectionAttempts, message);
                }
                else
                {
                    SetStatusMessage(
                        nameof(LanguageResources.ConnectionAttemptFailedFormat),
                        ConnectionAttemptCount,
                        MaximumConnectionAttempts,
                        message);
                }
            }
            finally
            {
                if (!_disposed)
                {
                    _refreshSemaphore.Release();
                }
            }
        }

        /// <summary>
        /// Displays progress for a long-running session operation.
        /// </summary>
        /// <param name="operation">The asynchronous connection or discovery operation.</param>
        /// <returns>A task that completes after the operation.</returns>
        private async Task ExecuteWithDelayedProgressAsync(Func<Task> operation)
        {
            using var delaySource = new CancellationTokenSource();

            // Race the operation against a short delay to avoid flashing progress for fast requests.
            var operationTask = operation();
            var delayTask     = Task.Delay(_settings.ProgressIndicatorDelay, delaySource.Token);

            if (await Task.WhenAny(operationTask, delayTask).ConfigureAwait(true) == delayTask
             && !operationTask.IsCompleted)
            {
                IsProgressVisible = true;
            }

            try
            {
                await operationTask.ConfigureAwait(true);
            }
            finally
            {
                // Cancel the unused delay and always hide progress when the operation leaves the UI context.
                delaySource.Cancel();

                if (!_disposed)
                {
                    IsProgressVisible = false;
                }
            }
        }

        /// <summary>
        /// Refreshes hardware values and handles reconnect delays for this session.
        /// </summary>
        /// <param name="cancellationToken">Stops the session update loop.</param>
        /// <returns>A task that completes when updates stop.</returns>
        private async Task RunUpdateLoopAsync(CancellationToken cancellationToken)
        {
            // Pause after the configured reconnect limit until an explicit user action releases the signal.
            while (!cancellationToken.IsCancellationRequested)
            {
                if (IsReconnectLimitReached)
                {
                    try
                    {
                        await _reconnectSignal.WaitAsync(cancellationToken)
                            .ConfigureAwait(true);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    continue;
                }

                CancellationTokenSource delaySource;

                lock (_delayLock)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _delayCancellationTokenSource?.Dispose();
                    _delayCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                    delaySource = _delayCancellationTokenSource;
                }

                var connectImmediately = !IsConnected
                                      && Interlocked.Exchange(ref _immediateConnectionRequested, 0) != 0;

                try
                {
                    if (!connectImmediately)
                    {
                        var delay = IsConnected
                            ? GetDeliveryInterval()
                            : _settings.ServiceReconnectInterval;

                        await Task.Delay(delay, delaySource.Token).ConfigureAwait(true);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    continue;
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (IsConnected)
                {
                    await RefreshAsync().ConfigureAwait(true);
                }
                else
                {
                    await TryConnectAsync().ConfigureAwait(true);
                }
            }
        }

        /// <summary>
        /// Calculates the delivery interval from polling limits, tab activity, open viewers and recording state.
        /// </summary>
        /// <returns>The effective client delivery interval.</returns>
        private TimeSpan GetDeliveryInterval()
        {
            var requestedInterval = GetRequestedUpdateInterval();

            var minimumPollingInterval = HardwareCategoryUpdateIntervals.GetMinimumInterval(ServiceUpdateInterval);

            var normalInterval = requestedInterval > minimumPollingInterval
                ? requestedInterval
                : minimumPollingInterval;

            if (IsActive || _historyViewerCount > 0 || _onScreenDisplayViewerCount > 0 || IsSensorRecording)
            {
                return normalInterval;
            }

            var multiplier = Math.Clamp(
                _settings.InactiveTabUpdateIntervalMultiplier,
                1,
                HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier);

            var ticks = Math.Min(HardwareMonitorProtocolDefaults.MaximumDeliveryInterval.Ticks, normalInterval.Ticks * multiplier);

            return TimeSpan.FromTicks((long)ticks);
        }

        /// <summary>
        /// Returns the localized summary of the current provider detection results.
        /// </summary>
        /// <returns>The detection summary text.</returns>
        private string GetDetectionStatusText()
        {
            if (_providerDiagnostics.Count == 0
             || _providerDiagnostics.All(diagnostic => diagnostic.IsDisabled))
            {
                return LanguageResources.DetectionNoData;
            }
            else if (_detectionWarningCount > 0)
            {
                return string.Format(Culture.GetCurrent(), LanguageResources.DetectionWarningCount, _detectionWarningCount);
            }
            else if (_providerDiagnostics.All(diagnostic => diagnostic.IsDisabled
                  || diagnostic.DiscoverySucceeded == null))
            {
                return LanguageResources.DetectionPending;
            }
            else
            {
                return LanguageResources.DetectionAllClear;
            }
        }

        /// <summary>
        /// Returns the profile's update interval, falling back to the default for missing or nonpositive values.
        /// </summary>
        /// <returns>The configured update interval or its default.</returns>
        private TimeSpan GetRequestedUpdateInterval()
        {
            if (Profile.SubscriptionOptions == null
             || Profile.SubscriptionOptions.UpdateInterval <= TimeSpan.Zero)
            {
                return HardwareMonitorSettings.DefaultUpdateInterval;
            }

            return Profile.SubscriptionOptions.UpdateInterval;
        }

        /// <summary>
        /// Queues snapshots for recording and updates the hardware tree or its deferred snapshot.
        /// </summary>
        /// <param name="snapshot">The latest service hardware snapshot.</param>
        private void ApplySnapshotToTree(HardwareMonitorSnapshot snapshot)
        {
            // Compare the first recording update with the pre-start revision and timestamp.
            if (IsSensorRecording
             && (_sensorRecordingBaseline == null
              || snapshot.SnapshotRevision != _sensorRecordingBaseline.SnapshotRevision
              || snapshot.TimestampUtc != _sensorRecordingBaseline.TimestampUtc))
            {
                _sensorRecordingBaseline = null;
                _sensorRecording.Capture(snapshot);
            }

            LatestSnapshot = snapshot;
            OnPropertyChanged(nameof(LatestSnapshot));

            UpdateProviderDetectionStatuses(snapshot.ProviderDiagnostics);

            if (!IsActive && _onScreenDisplayViewerCount == 0)
            {
                _pendingSnapshot = snapshot;

                return;
            }

            _pendingSnapshot = null;

            _driverAssemblyVersion = snapshot.DriverAssemblyVersion ?? string.Empty;
            _driverHash            = snapshot.DriverHash ?? string.Empty;

            if (IsLive && !_unknownSMBusCandidatesNotified)
            {
                var unknownCandidates = (snapshot.SMBusCandidates ?? Array.Empty<SMBusCandidateModel>())
                    .Where(candidate => !candidate.IsVerified)
                    .ToArray();

                if (unknownCandidates.Length > 0)
                {
                    _unknownSMBusCandidatesNotified = true;

                    _cpuModel = snapshot.Hardware.FirstOrDefault(hardware => hardware.HardwareKind == HardwareKind.CPU)?.Name
                             ?? string.Empty;

                    _unknownSMBusCandidates = unknownCandidates;
                    OnPropertyChanged(nameof(UnknownSMBusCandidates));
                }
            }

            ApplySensorWarningStateToNodes(SynchronizeHardwareNodes(snapshot.Hardware));

            ++_hardwareTreeRevision;
            OnPropertyChanged(nameof(HardwareTreeRevision));
        }

        /// <summary>
        /// Updates the display rows when provider results change.
        /// </summary>
        /// <param name="diagnostics">The provider results in the latest service snapshot.</param>
        private void UpdateProviderDetectionStatuses(IReadOnlyList<ProviderDiscoveryStatusModel> diagnostics)
        {
            diagnostics ??= Array.Empty<ProviderDiscoveryStatusModel>();

            if (ReferenceEquals(_providerDiagnostics, diagnostics))
            {
                return;
            }

            if (diagnostics.Any(diagnostic => diagnostic == null))
            {
                diagnostics = diagnostics.Where(diagnostic => diagnostic != null).ToArray();
            }

            _providerDiagnostics = diagnostics;
            RefreshProviderDetectionStatuses();
        }

        /// <summary>
        /// Rebuilds the provider status rows with the current culture.
        /// </summary>
        private void RefreshProviderDetectionStatuses()
        {
            _providerDetectionStatuses = _providerDiagnostics
                .Select(diagnostic => new ProviderDetectionStatusViewModel(diagnostic))
                .OrderByDescending(status => status.IsWarning)
                .ThenBy(status => status.Name, StringComparer.Create(Culture.GetCurrent(), true))
                .ToArray();

            _detectionWarningCount = _providerDetectionStatuses.Count(status => status.IsWarning);

            OnPropertyChanged(nameof(ProviderDetectionStatuses     ));
            OnPropertyChanged(nameof(DetectionWarningCount         ));
            OnPropertyChanged(nameof(HasProviderDetectionData      ));
            OnPropertyChanged(nameof(HasSuccessfulProviderDetection));
            OnPropertyChanged(nameof(DetectionStatusText           ));
        }

        /// <summary>
        /// Applies the latest service warning state to displayed sensor nodes.
        /// </summary>
        /// <param name="treeStructureChanged">Whether the refresh changed a displayed child collection.</param>
        private void ApplySensorWarningStateToNodes(bool treeStructureChanged = false)
        {
            if (_sensorWarningRules.Count == 0 && _appliedSensorWarningRules.Count == 0)
            {
                return;
            }

            var active = ActiveSensorWarningRuleIDs;

            if (!treeStructureChanged && ReferenceEquals(_appliedSensorWarningRules, _sensorWarningRules)
             && _appliedActiveWarningRuleIDs.SetEquals(active))
            {
                return;
            }

            _appliedSensorWarningRules = _sensorWarningRules;
            _appliedActiveWarningRuleIDs.Clear();
            _appliedActiveWarningRuleIDs.UnionWith(active);

            // Update warning markers in each visible hardware branch.
            foreach (var node in Hardware)
            {
                node.ApplySensorWarningState(_sensorWarningRules, _appliedActiveWarningRuleIDs);
            }
        }

        /// <summary>
        /// Reconciles the displayed hardware nodes with a service snapshot.
        /// </summary>
        /// <param name="hardwareItems">The hardware hierarchy from the service.</param>
        /// <returns>Whether a displayed child collection changed.</returns>
        private bool SynchronizeHardwareNodes(IReadOnlyList<HardwareModel> hardwareItems)
        {
            hardwareItems ??= Array.Empty<HardwareModel>();

            if (ReferenceEquals(hardwareItems, _synchronizedHardwareItems))
            {
                return false;
            }

            if (HasSameHardwareLayout(hardwareItems))
            {
                bool structureChanged = false;

                // Refresh changed models by ID.
                for (int index = 0; index < hardwareItems.Count; ++index)
                {
                    var item = hardwareItems[index];

                    if (ReferenceEquals(item, _synchronizedHardwareItems[index]))
                    {
                        continue;
                    }

                    var node = _hardwareNodesByID[item.HardwareID ?? string.Empty];

                    if (node.UpdateHardware(item))
                    {
                        structureChanged |= node.RefreshTree();
                    }
                }

                _synchronizedHardwareItems = hardwareItems;
                return structureChanged;
            }

            int targetIndex = 0;

            var currentIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // Map each displayed hardware ID to its current row index.
            for (int index = 0; index < Hardware.Count; ++index)
            {
                currentIndices.TryAdd(Hardware[index].HardwareID ?? string.Empty, index);
            }

            // Keep established peers in place when the service changes their enumeration order.
            var orderedItems = hardwareItems
                .OrderBy(item => HardwareKindDisplayOrder.GetRank(item.HardwareKind, _settings.HardwareDisplayOrder))
                .ThenBy(item => currentIndices.TryGetValue(item.HardwareID ?? string.Empty, out var index)
                    ? index
                    : int.MaxValue);

            // Refresh or create each hardware node and place it at its display index.
            foreach (var item in orderedItems)
            {
                var hardwareID = item.HardwareID ?? string.Empty;

                _hardwareNodesByID.TryGetValue(hardwareID, out var node);

                if (node == null)
                {
                    node = HardwareTreeNodeViewModel.CreateHardwareNode(item, Client, _settings.TemperatureUnit);
                    _hardwareNodesByID[hardwareID] = node;
                }
                else if (node.UpdateHardware(item))
                {
                    node.Refresh();
                }

                if (targetIndex < Hardware.Count
                 && ReferenceEquals(Hardware[targetIndex], node))
                {
                    ++targetIndex;
                    continue;
                }

                var oldIndex = Hardware.IndexOf(node);

                if (oldIndex >= 0)
                {
                    Hardware.Move(oldIndex, targetIndex);
                }
                else
                {
                    Hardware.Insert(targetIndex, node);
                }

                ++targetIndex;
            }

            // Remove surplus hardware nodes from the display and ID cache.
            while (Hardware.Count > targetIndex)
            {
                _hardwareNodesByID.Remove(Hardware[^1].HardwareID);
                Hardware.RemoveAt(Hardware.Count - 1);
            }

            _synchronizedHardwareItems = hardwareItems;
            return true;
        }

        /// <summary>
        /// Compares top-level hardware IDs, categories and order with the previous snapshot.
        /// </summary>
        /// <param name="hardwareItems">The latest top-level hardware models.</param>
        /// <returns>Whether the displayed nodes can be updated without reordering them.</returns>
        private bool HasSameHardwareLayout(IReadOnlyList<HardwareModel> hardwareItems)
        {
            if (hardwareItems.Count != _synchronizedHardwareItems.Count || hardwareItems.Count != Hardware.Count)
            {
                return false;
            }

            // Compare each model with the model previously received at the same position.
            for (int index = 0; index < hardwareItems.Count; ++index)
            {
                var current  = hardwareItems[index];
                var previous = _synchronizedHardwareItems[index];

                if (!ReferenceEquals(current, previous)
                 && (current.HardwareKind != previous.HardwareKind
                  || !StringComparer.OrdinalIgnoreCase.Equals(current.HardwareID, previous.HardwareID)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Measures service round-trip time at the configured ping cadence.
        /// </summary>
        /// <param name="force">Requests a measurement on this cycle.</param>
        /// <returns>A task that completes after the ping measurement.</returns>
        private async Task UpdatePingDurationAsync(bool force)
        {
            var interval = Math.Clamp(_settings.PingCycleInterval, 1, HardwareMonitorSettings.MaximumPingCycleInterval);

            if (!force && ++_pingCycleCount < interval)
            {
                return;
            }

            _pingCycleCount = 0;
            _lastPingDurationMilliseconds = await MeasureRoundTripDurationAsync(_cancellationTokenSource.Token).ConfigureAwait(true);
        }

        /// <summary>
        /// Refreshes bindings for service version, permissions, and operating-system details.
        /// </summary>
        private void NotifyServiceInformationChanged()
        {
            OnPropertyChanged(nameof(OperatingSystemDescription   ));
            OnPropertyChanged(nameof(HasOperatingSystemDescription));
        }

        /// <summary>
        /// Counts sensors across the complete hardware hierarchy.
        /// </summary>
        /// <param name="hardware">The hardware nodes to traverse.</param>
        /// <returns>The total number of sensors.</returns>
        private static int CountSensors(IEnumerable<HardwareModel> hardware)
        {
            int count = 0;

            foreach (var item in hardware)
            {
                count += item.Sensors.Count;
                count += CountSensors(item.SubHardware);
            }

            return count;
        }

        /// <summary>
        /// Requests a round-trip measurement from a latency-capable client.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The duration in milliseconds, or <see langword="null"/> when latency measurement is unavailable.</returns>
        private async Task<long?> MeasureRoundTripDurationAsync(CancellationToken cancellationToken)
        {
            if (Client is not IHardwareMonitorLatencyClient latencyClient)
            {
                return null;
            }

            return await latencyClient.MeasureRoundTripDurationAsync(cancellationToken)
                .ConfigureAwait(true);
        }

        /// <summary>
        /// Formats the session status from its latest hardware snapshot.
        /// </summary>
        /// <param name="snapshot">The snapshot providing sensor and driver status.</param>
        private void UpdateStatusText(HardwareMonitorSnapshot snapshot)
        {
            _statusSnapshot = snapshot;
            _statusMessage  = null;

            var status = HardwareMonitorTranslation.Status(
                snapshot.Hardware.Count,
                CountSensors(snapshot.Hardware),
                snapshot.TimestampUtc.ToLocalTime().ToString("T", Culture.GetCurrent()),
                _lastSensorUpdateDurationMilliseconds,
                _lastPingDurationMilliseconds);

            if (!string.IsNullOrWhiteSpace(snapshot.DriverError))
            {
                status += $" - {HardwareMonitorTranslation.DriverStatus(snapshot.DriverError)}";
            }

            StatusText = status;
        }

        /// <summary>
        /// Stores and formats the current connection status message.
        /// </summary>
        /// <param name="resourceKey">The resource key for the status text.</param>
        /// <param name="arguments">The values substituted in the status message.</param>
        private void SetStatusMessage(string resourceKey, params object[] arguments)
        {
            _statusSnapshot = null;
            _statusMessage  = new LocalizedMessage(resourceKey, arguments);

            StatusText = _statusMessage.Text;
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when the session refreshes its localized text.
        /// </summary>
        internal event EventHandler LocalizationRefreshed;

        #endregion
    }
}
