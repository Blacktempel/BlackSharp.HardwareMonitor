// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.Core.Logging;
using BlackSharp.Core.Network;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Models;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides presentation state and commands for connection window.
    /// </summary>
    public sealed class ConnectionWindowViewModel : ViewModelBase, IDisposable, ILocalizedViewModel
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionWindowViewModel"/> class.
        /// </summary>
        /// <param name="profile">The connection profile being edited.</param>
        /// <param name="isNew">Whether the dialog creates a new profile.</param>
        /// <param name="session">The live session associated with an existing profile.</param>
        /// <param name="clientFactory">Creates the temporary client for a connection test, if supported.</param>
        /// <param name="localConnectionOptions">The current local service connection options.</param>
        /// <param name="serviceOnly">Whether to edit only shared service settings.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="profile"/> is <see langword="null"/>.
        /// </exception>
        public ConnectionWindowViewModel(
            HardwareMonitorConnectionProfile profile,
            bool isNew,
            HardwareMonitorSessionViewModel session,
            IHardwareMonitorClientFactory clientFactory = null,
            HardwareMonitorConnectionOptions localConnectionOptions = null,
            bool serviceOnly = false)
        {
            // Copy the profile's mutable options into the editor state.
            profile = profile?.Clone() ?? throw new ArgumentNullException(nameof(profile));

            _profileID              = profile.ID;
            _session                = session;
            _clientFactory          = clientFactory;
            _localConnectionOptions = localConnectionOptions?.Clone();

            _isNew        = isNew;
            IsServiceOnly = serviceOnly;

            var connectionOptions   = profile.ConnectionOptions   ?? new HardwareMonitorConnectionOptions();
            var subscriptionOptions = profile.SubscriptionOptions ?? new HardwareMonitorSubscriptionOptions();

            var hardwareOptions = HardwareMonitorHardwareOptions.CloneOrDefault(subscriptionOptions.HardwareOptions);

            // Initialize bindable values from the profile's protocol options.
            SelectedUpdateMode = UpdateModes.Find(item => item.Value == subscriptionOptions.UpdateMode) ?? UpdateModes[0];

            SelectedConnectionCategory = ConnectionCategories[0];
            SelectedHardwareCategory   = HardwareCategories[0];
            SelectedServerCategory     = ServerCategories[0];

            HardwareCategories.First(item => item.Value == HardwareSettingsCategory.Storage).IsEnabled = CanConfigureHardware;
            HardwareCategories.First(item => item.Value == HardwareSettingsCategory.Memory ).IsEnabled = CanConfigureHardware;
            HardwareCategories.First(item => item.Value == HardwareSettingsCategory.Display).IsEnabled = CanConfigureHardware;
            HardwareCategories.First(item => item.Value == HardwareSettingsCategory.Network).IsEnabled = CanConfigureHardware;

            ServerCategories.First(item => item.Value == ServerSettingsCategory.Network    ).IsEnabled = CanManageServiceConfiguration;
            ServerCategories.First(item => item.Value == ServerSettingsCategory.Credentials).IsEnabled = CanManageCredentials;

            _offersApplicationLanguage = connectionOptions.UseLocalTransport;
            SelectedServiceLanguage    = _offersApplicationLanguage ? s_applicationLanguage : SupportedLanguages[0];

            Name                       = profile.Name;
            Host                       = connectionOptions.Host;
            Port                       = connectionOptions.Port;
            AuthenticationToken        = connectionOptions.AuthenticationToken;
            MaximumConnectionAttempts  = Math.Max(1, connectionOptions.MaximumConnectionAttempts);
            UpdateIntervalMilliseconds = (decimal)subscriptionOptions.UpdateInterval.TotalMilliseconds;

            RediscoveryIntervalMilliseconds = subscriptionOptions.RediscoveryInterval.HasValue
                ? (decimal)subscriptionOptions.RediscoveryInterval.Value.TotalMilliseconds
                : 0;

            ShowHiddenSensors = subscriptionOptions.IncludeHiddenSensors;

            ApplyHardwareOptions(hardwareOptions);
            ServiceUpdateIntervalMilliseconds =
                (decimal)(_session?.ServiceUpdateInterval
                    ?? HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval).TotalMilliseconds;

            ApplyHardwareCategorySettings(
                hardwareOptions,
                _session?.HardwareCategoryUpdateIntervals ?? new HardwareCategoryUpdateIntervals());

            _keepServiceRunningOnExit = _session?.KeepServiceRunningOnExit == true;
            _startWithOperatingSystem = _session?.StartWithOperatingSystem == true;
            _updateWithoutSubscribers = _session?.UpdateWithoutSubscribers ?? true;

            var startupPriority = _session?.ServiceStartupPriority;

            IsServiceStartupPriorityAvailable = startupPriority.HasValue;
            SelectedServiceStartupPriority    = FindServiceStartupPriority(startupPriority);

            _recordingIntervalSeconds = (decimal)SensorHistoryRecordingOptions.DefaultSamplingInterval.TotalSeconds;
            _recordingRetentionDays   = (decimal)SensorHistoryRecordingOptions.DefaultRetention.TotalDays;

            SelectedLogLevel = LogLevels.First(item => item.Value == LogLevel.Error);

            _influencePolicy = _session?.InfluencePolicy ?? HardwareMonitorServiceInfluencePolicy.All;

            // Represent TLS and certificate validation as one UI selection while retaining both protocol flags in the
            // persisted connection options.
            var securityMode = !connectionOptions.UseTLS
                ? ConnectionSecurityMode.Unencrypted
                : connectionOptions.AllowUntrustedServerCertificate
                    ? ConnectionSecurityMode.TLSAllowUntrustedCertificate
                    : ConnectionSecurityMode.TLS;

            SelectedSecurityMode = SecurityModes.First(item => item.Value == securityMode);

            AcceptCommand                              = new AsyncRelayCommand(AcceptAsync, () => !IsBusy && (!IsServiceOnly || _serviceConfigurationLoaded));
            AddCredentialCommand                       = new RelayCommand(AddCredential, () => CanManageCredentials && !IsBusy);
            CancelCommand                              = new RelayCommand(Cancel, () => !IsBusy);
            TestConnectionCommand                      = new AsyncRelayCommand(TestConnectionAsync, () => !IsBusy && _clientFactory != null);
            ToggleAuthenticationTokenVisibilityCommand = new RelayCommand(ToggleAuthenticationTokenVisibility);

            LocalizedViewModelSubscriptions.Register(this);

            // Load service capabilities after commands exist so their availability updates as capabilities arrive.
            _ = LoadServiceConfigurationAsync();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the application-managed local hardware backend.
        /// </summary>
        private const string ProductBackendID = "BlackSharp";

        /// <summary>
        /// Preserves the identifier of the profile being edited.
        /// </summary>
        private readonly string                           _profileID;

        /// <summary>
        /// Stores the local service connection defaults captured when the editor opens.
        /// </summary>
        private readonly HardwareMonitorConnectionOptions _localConnectionOptions;

        /// <summary>
        /// Supplies live service configuration for the edited connection.
        /// </summary>
        private readonly HardwareMonitorSessionViewModel  _session;

        /// <summary>
        /// Creates the temporary client used to test the edited profile.
        /// </summary>
        private readonly IHardwareMonitorClientFactory    _clientFactory;

        /// <summary>
        /// Records whether the editor is creating a profile.
        /// </summary>
        private readonly bool _isNew;

        /// <summary>
        /// Cancels connection probes when the editor closes.
        /// </summary>
        private readonly CancellationTokenSource _cancellationTokenSource = new();

        /// <summary>
        /// Represents the inherited service language selection.
        /// </summary>
        private static readonly CultureItem s_applicationLanguage = new(CultureInfo.InvariantCulture);

        /// <summary>
        /// Lists the inherited option followed by the supported cultures.
        /// </summary>
        private static readonly IReadOnlyList<CultureItem> s_serviceLanguagesWithApplicationLanguage =
            Array.AsReadOnly(new[] { s_applicationLanguage }.Concat(Culture.SupportedCultures).ToArray());

        /// <summary>
        /// Records whether the service editor offers the inherited language selection.
        /// </summary>
        private bool _offersApplicationLanguage;

        /// <summary>
        /// Stores the last editor status backed by a translation resource.
        /// </summary>
        private LocalizedMessage _statusMessage;

        private bool        _allowRemoteConnections;
        private string      _authenticationToken = string.Empty;

        /// <summary>
        /// Tracks the last persisted credential edits for change detection.
        /// </summary>
        private string      _credentialFingerprint = string.Empty;
        private bool        _excludeInactiveNetworkAdapters;
        private bool        _excludeVirtualNetworkAdapters;
        private bool        _excludeHiddenOrFilterNetworkAdapters;
        private string      _host = string.Empty;
        private bool        _isAuthenticationTokenVisible;
        private bool        _isBusy;
        private bool        _keepServiceRunningOnExit;
        private bool        _enableIoctlLogging;
        private bool        _startWithOperatingSystem;
        private bool        _updateWithoutSubscribers = true;

        /// <summary>
        /// Stores whether the service records long-term sensor history.
        /// </summary>
        private bool        _recordSensorHistory;

        /// <summary>
        /// Stores whether recording follows the normal service update interval.
        /// </summary>
        private bool        _followServiceUpdateInterval = true;

        /// <summary>
        /// Stores the service-local storage provider identifier.
        /// </summary>
        private string      _historyProviderID = SensorHistoryRecordingOptions.SQLiteProviderID;

        /// <summary>
        /// Stores the optional SQLite path from service configuration.
        /// </summary>
        private string      _historySQLiteDatabasePath = string.Empty;

        /// <summary>
        /// Stores the number of seconds between recorded snapshots.
        /// </summary>
        private decimal     _recordingIntervalSeconds;

        /// <summary>
        /// Stores how many days recorded observations remain available.
        /// </summary>
        private decimal     _recordingRetentionDays;

        /// <summary>
        /// Holds the service settings the current administrator may change.
        /// </summary>
        private HardwareMonitorServiceInfluencePolicy     _influencePolicy = HardwareMonitorServiceInfluencePolicy.All;
        private decimal                                   _maximumConnectionAttempts;
        private decimal                                   _missingSensorValueRemovalThreshold;
        private decimal                                   _missingSensorValueStaleThreshold;
        private string                                    _name = string.Empty;
        private decimal                                   _port;
        private decimal                                   _rediscoveryIntervalMilliseconds;
        private string                                    _serverCertificatePassword = string.Empty;
        private string                                    _serverCertificatePath = string.Empty;
        private bool                                      _serverUseTLS;
        private SelectionItem<ConnectionSecurityMode>     _selectedSecurityMode;
        private SelectionItem<ConnectionSettingsCategory> _selectedConnectionCategory;
        private SelectionItem<HardwareSettingsCategory>   _selectedHardwareCategory;
        private SelectionItem<LogLevel>                   _selectedLogLevel;
        private CultureItem                               _selectedServiceLanguage;
        private SelectionItem<ServerSettingsCategory>     _selectedServerCategory;

        private bool                                                 _isServiceStartupPriorityAvailable;
        private SelectionItem<HardwareMonitorServiceStartupPriority> _selectedServiceStartupPriority;

        /// <summary>
        /// Tracks completion of the service configuration request.
        /// </summary>
        private bool _serviceConfigurationLoaded;

        /// <summary>
        /// Tracks the last loaded service settings for change detection.
        /// </summary>
        private string                                   _serviceConfigurationFingerprint = string.Empty;
        private string                                   _serviceHost = string.Empty;
        private decimal                                  _servicePort = HardwareMonitorProtocolDefaults.Port;
        private decimal                                  _serviceUpdateIntervalMilliseconds;
        private bool                                     _showHiddenSensors;
        private decimal                                  _smartUpdateCycleInterval;
        private bool                                     _forceStorageWakeup;
        private bool                                     _includeStorageSpaces;
        private bool                                     _excludeUsbDevices = false;
        private bool                                     _probeUnknownMemorySMBusControllers;
        private bool                                     _includeDisplayVCPValues;
        private string                                   _statusText = string.Empty;
        private decimal                                  _updateIntervalMilliseconds;
        private SelectionItem<HardwareMonitorUpdateMode> _selectedUpdateMode;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the accept command.
        /// </summary>
        public IAsyncRelayCommand AcceptCommand { get; }

        /// <summary>
        /// Gets the add credential command.
        /// </summary>
        public IRelayCommand AddCredentialCommand { get; }

        /// <summary>
        /// Gets the command that cancels editing.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        /// <summary>
        /// Gets the test connection command.
        /// </summary>
        public IAsyncRelayCommand TestConnectionCommand { get; }

        /// <summary>
        /// Gets the toggle authentication token visibility command.
        /// </summary>
        public IRelayCommand ToggleAuthenticationTokenVisibilityCommand { get; }

        /// <summary>
        /// Gets the service credentials available for administrator editing.
        /// </summary>
        public ObservableCollectionEx<HardwareMonitorCredentialEditorViewModel> ServiceCredentials { get; } = new();

        /// <summary>
        /// Gets the editable hardware category rows.
        /// </summary>
        public ObservableCollectionEx<HardwareCategorySettingsViewModel> HardwareCategorySettings { get; } = new();

        /// <summary>
        /// Gets the connection setting categories available for selection.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<ConnectionSettingsCategory>> ConnectionCategories { get; } = new(CreateConnectionCategories());

        /// <summary>
        /// Gets the hardware setting categories available for selection.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<HardwareSettingsCategory>> HardwareCategories { get; } = new(CreateHardwareCategories());

        /// <summary>
        /// Gets the connection security modes available for selection.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<ConnectionSecurityMode>> SecurityModes { get; } = new(CreateSecurityModes());

        /// <summary>
        /// Gets the server setting categories available for selection.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<ServerSettingsCategory>> ServerCategories { get; } = new(CreateServerCategories());

        /// <summary>
        /// Gets the translated diagnostic severities available for service, driver, and hardware logging.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<LogLevel>> LogLevels { get; } = new(CreateLogLevels());

        /// <summary>
        /// Gets the priority levels available for service autostart.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<HardwareMonitorServiceStartupPriority>> ServiceStartupPriorities { get; } = new(CreateServiceStartupPriorities());

        /// <summary>
        /// Gets the hardware monitor update modes available for selection.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<HardwareMonitorUpdateMode>> UpdateModes { get; } = new(CreateUpdateModes());

        /// <summary>
        /// Gets the primary action header.
        /// </summary>
        public string PrimaryActionHeader => _isNew && !IsServiceOnly
            ? LanguageResources.ConnectHeader
            : LanguageResources.SettingsSaveHeader;

        /// <summary>
        /// Gets the heading shown in the connection editor.
        /// </summary>
        public string Title
        {
            get
            {
                if (IsServiceOnly)
                {
                    return LanguageResources.SettingsServerTabHeader;
                }

                return _isNew ? LanguageResources.AddConnectionTitle : LanguageResources.EditConnectionTitle;
            }
        }

        /// <summary>
        /// Gets whether the dialog edits shared service settings from the tray.
        /// </summary>
        public bool IsServiceOnly { get; }

        /// <summary>
        /// Gets a value indicating whether connection-profile controls are available.
        /// </summary>
        public bool IsFullConnectionEditor => !IsServiceOnly;

        /// <summary>
        /// Gets the access role.
        /// </summary>
        public string AccessRole => HardwareMonitorTranslation.GetAccessRoleName(_session?.AccessRole ?? HardwareMonitorAccessRole.None);

        /// <summary>
        /// Gets whether hardware monitoring settings can be edited.
        /// </summary>
        public bool CanConfigureHardware =>
            _session == null
         || _session.AccessRole == HardwareMonitorAccessRole.None
         || _session.CanConfigureHardware;

        /// <summary>
        /// Gets a value indicating whether at least one hardware-category setting can be changed.
        /// </summary>
        public bool CanConfigureHardwareSettings => CanConfigureHardware || CanConfigureServiceUpdate;

        /// <summary>
        /// Gets whether the service update interval can be edited.
        /// </summary>
        public bool CanConfigureServiceUpdate => _session?.CanConfigureServiceUpdate == true;

        /// <summary>
        /// Gets whether service credentials can be edited.
        /// </summary>
        public bool CanManageCredentials => _session?.CanManageCredentials == true;

        /// <summary>
        /// Gets whether general service settings can be edited.
        /// </summary>
        public bool CanManageServiceConfiguration =>
            _session?.CanManageServiceConfiguration == true;

        /// <summary>
        /// Gets whether a custom recording interval can be edited.
        /// </summary>
        public bool CanSetRecordingInterval => CanManageServiceConfiguration && !FollowServiceUpdateInterval;

        /// <summary>
        /// Gets whether remote connection access can be changed.
        /// </summary>
        public bool CanConfigureRemoteConnections =>
            CanManageServiceConfiguration
         && _session?.IsLocalConnection == true;

        /// <summary>
        /// Gets whether service settings are available for the current connection.
        /// </summary>
        public bool IsServerSettingsAvailable => _session != null;

        /// <summary>
        /// Gets whether the service exposes an autostart priority.
        /// </summary>
        public bool IsServiceStartupPriorityAvailable
        {
            get => _isServiceStartupPriorityAvailable;
            private set => SetField(ref _isServiceStartupPriorityAvailable, value);
        }

        /// <summary>
        /// Gets the languages available for the connection editor.
        /// </summary>
        public IReadOnlyList<CultureItem> SupportedLanguages => Culture.SupportedCultures;

        /// <summary>
        /// Gets the language choices for the service settings.
        /// </summary>
        public IReadOnlyList<CultureItem> ServiceLanguages => _offersApplicationLanguage
            ? s_serviceLanguagesWithApplicationLanguage
            : SupportedLanguages;

        /// <summary>
        /// Controls whether the service accepts connections from remote hosts.
        /// </summary>
        public bool AllowRemoteConnections
        {
            get => _allowRemoteConnections;
            set => SetField(ref _allowRemoteConnections, value);
        }

        /// <summary>
        /// Gets or sets the authentication token.
        /// </summary>
        public string AuthenticationToken
        {
            get => _authenticationToken;
            set => SetField(ref _authenticationToken, value ?? string.Empty);
        }

        /// <summary>
        /// Gets the authentication token visibility header.
        /// </summary>
        public string AuthenticationTokenVisibilityHeader =>
            IsAuthenticationTokenVisible
                ? LanguageResources.ConnectionHideTokenHeader
                : LanguageResources.ConnectionShowTokenHeader;

        /// <summary>
        /// Gets or sets whether inactive network adapters are excluded.
        /// </summary>
        public bool ExcludeInactiveNetworkAdapters
        {
            get => _excludeInactiveNetworkAdapters;
            set => SetField(ref _excludeInactiveNetworkAdapters, value);
        }

        /// <summary>
        /// Gets or sets whether virtual network adapters are excluded.
        /// </summary>
        public bool ExcludeVirtualNetworkAdapters
        {
            get => _excludeVirtualNetworkAdapters;
            set => SetField(ref _excludeVirtualNetworkAdapters, value);
        }

        /// <summary>
        /// Gets or sets whether hidden network adapters and filter interfaces are excluded.
        /// </summary>
        public bool ExcludeHiddenOrFilterNetworkAdapters
        {
            get => _excludeHiddenOrFilterNetworkAdapters;
            set => SetField(ref _excludeHiddenOrFilterNetworkAdapters, value);
        }

        /// <summary>
        /// Gets or sets the service host entered for this connection.
        /// </summary>
        public string Host
        {
            get => _host;
            set => SetField(ref _host, value ?? string.Empty);
        }

        /// <summary>
        /// Gets whether network adapter filters can be edited.
        /// </summary>
        public bool CanConfigureNetworkFilters => CanConfigureHardware && IsHardwareCategoryEnabled(HardwareKind.Network);

        /// <summary>
        /// Gets or sets whether the authentication token is visible in the editor.
        /// </summary>
        public bool IsAuthenticationTokenVisible
        {
            get => _isAuthenticationTokenVisible;
            set
            {
                if (SetField(ref _isAuthenticationTokenVisible, value))
                {
                    OnPropertyChanged(nameof(AuthenticationTokenVisibilityHeader));
                }
            }
        }

        /// <summary>
        /// Gets or sets whether the editor is processing a connection or service request.
        /// </summary>
        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (SetField(ref _isBusy, value))
                {
                    AcceptCommand        .NotifyCanExecuteChanged();
                    AddCredentialCommand .NotifyCanExecuteChanged();
                    CancelCommand        .NotifyCanExecuteChanged();
                    TestConnectionCommand.NotifyCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// Gets whether the connection category is selected.
        /// </summary>
        public bool IsConnectionCategorySelected => SelectedConnectionCategory?.Value == ConnectionSettingsCategory.Connection;

        /// <summary>
        /// Gets whether the security category is selected.
        /// </summary>
        public bool IsSecurityCategorySelected => SelectedConnectionCategory?.Value == ConnectionSettingsCategory.Security;

        /// <summary>
        /// Gets whether the advanced category is selected.
        /// </summary>
        public bool IsAdvancedCategorySelected => SelectedConnectionCategory?.Value == ConnectionSettingsCategory.Advanced;

        /// <summary>
        /// Gets whether the sensor category is selected.
        /// </summary>
        public bool IsSensorCategorySelected => SelectedHardwareCategory?.Value == HardwareSettingsCategory.Sensors;

        /// <summary>
        /// Gets whether hardware category selection and intervals are selected.
        /// </summary>
        public bool IsHardwareCategoriesCategorySelected => SelectedHardwareCategory?.Value == HardwareSettingsCategory.HardwareCategories;

        /// <summary>
        /// Gets whether memory-specific settings are selected.
        /// </summary>
        public bool IsMemoryCategorySelected => SelectedHardwareCategory?.Value == HardwareSettingsCategory.Memory;

        /// <summary>
        /// Gets whether the storage category is selected.
        /// </summary>
        public bool IsStorageCategorySelected => SelectedHardwareCategory?.Value == HardwareSettingsCategory.Storage;

        /// <summary>
        /// Gets whether display-specific settings are selected.
        /// </summary>
        public bool IsDisplayCategorySelected => SelectedHardwareCategory?.Value == HardwareSettingsCategory.Display;

        /// <summary>
        /// Gets whether the network category is selected.
        /// </summary>
        public bool IsNetworkCategorySelected => SelectedHardwareCategory?.Value == HardwareSettingsCategory.Network;

        /// <summary>
        /// Gets whether general service settings are selected.
        /// </summary>
        public bool IsServerGeneralCategorySelected => SelectedServerCategory?.Value == ServerSettingsCategory.General;

        /// <summary>
        /// Gets whether sensor-history recording settings are selected.
        /// </summary>
        public bool IsServerSensorHistoryCategorySelected => SelectedServerCategory?.Value == ServerSettingsCategory.SensorHistory;

        /// <summary>
        /// Gets whether server diagnostics are selected.
        /// </summary>
        public bool IsServerDiagnosticsCategorySelected => SelectedServerCategory?.Value == ServerSettingsCategory.Diagnostics;

        /// <summary>
        /// Gets whether service permissions are selected.
        /// </summary>
        public bool IsServerServicePermissionsCategorySelected => SelectedServerCategory?.Value == ServerSettingsCategory.ServicePermissions;

        /// <summary>
        /// Gets whether service network settings are selected.
        /// </summary>
        public bool IsServerNetworkCategorySelected => SelectedServerCategory?.Value == ServerSettingsCategory.Network;

        /// <summary>
        /// Gets whether service credentials are selected.
        /// </summary>
        public bool IsServerCredentialsCategorySelected => SelectedServerCategory?.Value == ServerSettingsCategory.Credentials;

        /// <summary>
        /// Gets whether TLS configuration is visible in service settings.
        /// </summary>
        public bool IsServerTLSConfigurationVisible => ServerUseTLS;

        /// <summary>
        /// Gets whether the certificate trust warning is visible.
        /// </summary>
        public bool IsUntrustedCertificateWarningVisible => SelectedSecurityMode?.Value == ConnectionSecurityMode.TLSAllowUntrustedCertificate;

        /// <summary>
        /// Controls whether the service continues running after the client exits.
        /// </summary>
        public bool KeepServiceRunningOnExit
        {
            get => _keepServiceRunningOnExit;
            set => SetField(ref _keepServiceRunningOnExit, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the service starts with the operating system.
        /// </summary>
        public bool StartWithOperatingSystem
        {
            get => _startWithOperatingSystem;
            set => SetField(ref _startWithOperatingSystem, value);
        }

        /// <summary>
        /// Gets or sets whether polling continues when the connection has no subscribers.
        /// </summary>
        public bool UpdateWithoutSubscribers
        {
            get => _updateWithoutSubscribers;
            set => SetField(ref _updateWithoutSubscribers, value);
        }

        /// <summary>
        /// Gets or sets whether the service records sensor values persistently.
        /// </summary>
        public bool RecordSensorHistory
        {
            get => _recordSensorHistory;
            set => SetField(ref _recordSensorHistory, value);
        }

        /// <summary>
        /// Gets or sets whether recording follows the normal service update interval.
        /// </summary>
        public bool FollowServiceUpdateInterval
        {
            get => _followServiceUpdateInterval;
            set
            {
                if (SetField(ref _followServiceUpdateInterval, value))
                {
                    OnPropertyChanged(nameof(CanSetRecordingInterval));
                }
            }
        }

        /// <summary>
        /// Gets or sets the custom interval in seconds between recorded snapshots.
        /// </summary>
        public decimal RecordingIntervalSeconds
        {
            get => _recordingIntervalSeconds;
            set => SetField(ref _recordingIntervalSeconds, value);
        }

        /// <summary>
        /// Gets or sets the age limit in days for recorded observations.
        /// </summary>
        public decimal RecordingRetentionDays
        {
            get => _recordingRetentionDays;
            set => SetField(ref _recordingRetentionDays, value);
        }

        /// <summary>
        /// Gets or sets whether failed driver I/O control requests are written to their own log file.
        /// </summary>
        public bool EnableIoctlLogging
        {
            get => _enableIoctlLogging;
            set => SetField(ref _enableIoctlLogging, value);
        }

        /// <summary>
        /// Grants administrators permission to change the service polling interval.
        /// </summary>
        public bool AllowServiceUpdateIntervalChanges
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeUpdateInterval);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.ChangeUpdateInterval, value);
        }

        /// <summary>
        /// Grants administrators permission to change hardware monitoring options.
        /// </summary>
        public bool AllowHardwareMonitoringChanges
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeHardwareMonitoring);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.ChangeHardwareMonitoring, value);
        }

        /// <summary>
        /// Grants administrators permission to change general service settings.
        /// </summary>
        public bool AllowServiceConfigurationChanges
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration, value);
        }

        /// <summary>
        /// Grants administrators permission to manage service credentials.
        /// </summary>
        public bool AllowCredentialChanges
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.ChangeCredentials);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.ChangeCredentials, value);
        }

        /// <summary>
        /// Grants administrators permission to restart the service.
        /// </summary>
        public bool AllowServiceRestart
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.Restart);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.Restart, value);
        }

        /// <summary>
        /// Grants administrators permission to stop the service.
        /// </summary>
        public bool AllowServiceShutdown
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.Shutdown);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.Shutdown, value);
        }

        /// <summary>
        /// Grants administrators permission to manage application updates.
        /// </summary>
        public bool AllowApplicationUpdates
        {
            get => HasInfluence(HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates);
            set => SetInfluence(HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates, value);
        }

        /// <summary>
        /// Gets or sets the maximum connection attempts.
        /// </summary>
        public decimal MaximumConnectionAttempts
        {
            get => _maximumConnectionAttempts;
            set => SetField(ref _maximumConnectionAttempts, value);
        }

        /// <summary>
        /// Gets or sets the missing sensor value removal threshold.
        /// </summary>
        public decimal MissingSensorValueRemovalThreshold
        {
            get => _missingSensorValueRemovalThreshold;
            set => SetField(ref _missingSensorValueRemovalThreshold, value);
        }

        /// <summary>
        /// Gets or sets the missing sensor value stale threshold.
        /// </summary>
        public decimal MissingSensorValueStaleThreshold
        {
            get => _missingSensorValueStaleThreshold;
            set => SetField(ref _missingSensorValueStaleThreshold, value);
        }

        /// <summary>
        /// Gets or sets the connection name shown on its tab.
        /// </summary>
        public string Name
        {
            get => _name;
            set => SetField(ref _name, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the port used by this connection profile to reach the service.
        /// </summary>
        public decimal Port
        {
            get => _port;
            set => SetField(ref _port, value);
        }

        /// <summary>
        /// Gets or sets the rediscovery interval milliseconds.
        /// </summary>
        public decimal RediscoveryIntervalMilliseconds
        {
            get => _rediscoveryIntervalMilliseconds;
            set
            {
                if (SetField(ref _rediscoveryIntervalMilliseconds, value))
                {
                    UpdateDefaultProviderRediscoveryIntervals();
                }
            }
        }

        /// <summary>
        /// Gets or sets the server certificate password.
        /// </summary>
        public string ServerCertificatePassword
        {
            get => _serverCertificatePassword;
            set => SetField(ref _serverCertificatePassword, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the server certificate path.
        /// </summary>
        public string ServerCertificatePath
        {
            get => _serverCertificatePath;
            set => SetField(ref _serverCertificatePath, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets whether the service listener uses TLS.
        /// </summary>
        public bool ServerUseTLS
        {
            get => _serverUseTLS;
            set
            {
                if (SetField(ref _serverUseTLS, value))
                {
                    OnPropertyChanged(nameof(IsServerTLSConfigurationVisible));

                    if (CanConfigureRemoteConnections
                     && (SelectedSecurityMode?.Value != ConnectionSecurityMode.Unencrypted) != value)
                    {
                        var securityMode = value
                            ? ConnectionSecurityMode.TLS
                            : ConnectionSecurityMode.Unencrypted;

                        SelectedSecurityMode = SecurityModes.First(item => item.Value == securityMode);
                    }
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected connection security mode.
        /// </summary>
        public SelectionItem<ConnectionSecurityMode> SelectedSecurityMode
        {
            get => _selectedSecurityMode;
            set
            {
                if (SetField(ref _selectedSecurityMode, value ?? SecurityModes[0]))
                {
                    OnPropertyChanged(nameof(IsUntrustedCertificateWarningVisible));
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected connection setting category.
        /// </summary>
        public SelectionItem<ConnectionSettingsCategory> SelectedConnectionCategory
        {
            get => _selectedConnectionCategory;
            set
            {
                if (SetField(ref _selectedConnectionCategory, value ?? ConnectionCategories[0]))
                {
                    OnPropertyChanged(nameof(IsConnectionCategorySelected));
                    OnPropertyChanged(nameof(IsSecurityCategorySelected));
                    OnPropertyChanged(nameof(IsAdvancedCategorySelected));
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected hardware setting category.
        /// </summary>
        public SelectionItem<HardwareSettingsCategory> SelectedHardwareCategory
        {
            get => _selectedHardwareCategory;
            set
            {
                if (SetField(ref _selectedHardwareCategory, value ?? HardwareCategories[0]))
                {
                    OnPropertyChanged(nameof(IsSensorCategorySelected            ));
                    OnPropertyChanged(nameof(IsHardwareCategoriesCategorySelected));
                    OnPropertyChanged(nameof(IsMemoryCategorySelected            ));
                    OnPropertyChanged(nameof(IsStorageCategorySelected           ));
                    OnPropertyChanged(nameof(IsDisplayCategorySelected           ));
                    OnPropertyChanged(nameof(IsNetworkCategorySelected           ));
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected service language.
        /// </summary>
        public CultureItem SelectedServiceLanguage
        {
            get => _selectedServiceLanguage;
            set => SetField(ref _selectedServiceLanguage, value);
        }

        /// <summary>
        /// Gets or sets the selected priority level for service autostart.
        /// </summary>
        public SelectionItem<HardwareMonitorServiceStartupPriority> SelectedServiceStartupPriority
        {
            get => _selectedServiceStartupPriority;
            set => SetField(ref _selectedServiceStartupPriority, value ?? FindServiceStartupPriority(null));
        }

        /// <summary>
        /// Gets or sets the selected minimum diagnostic severity.
        /// </summary>
        public SelectionItem<LogLevel> SelectedLogLevel
        {
            get => _selectedLogLevel;
            set => SetField(ref _selectedLogLevel, value);
        }

        /// <summary>
        /// Gets or sets the selected server setting category.
        /// </summary>
        public SelectionItem<ServerSettingsCategory> SelectedServerCategory
        {
            get => _selectedServerCategory;
            set
            {
                if (SetField(ref _selectedServerCategory, value ?? ServerCategories[0]))
                {
                    OnPropertyChanged(nameof(IsServerGeneralCategorySelected           ));
                    OnPropertyChanged(nameof(IsServerSensorHistoryCategorySelected     ));
                    OnPropertyChanged(nameof(IsServerDiagnosticsCategorySelected       ));
                    OnPropertyChanged(nameof(IsServerServicePermissionsCategorySelected));
                    OnPropertyChanged(nameof(IsServerNetworkCategorySelected           ));
                    OnPropertyChanged(nameof(IsServerCredentialsCategorySelected       ));
                }
            }
        }

        /// <summary>
        /// Gets or sets the service host.
        /// </summary>
        public string ServiceHost
        {
            get => _serviceHost;
            set => SetField(ref _serviceHost, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the port on which the service listens for connections.
        /// </summary>
        public decimal ServicePort
        {
            get => _servicePort;
            set => SetField(ref _servicePort, value);
        }

        /// <summary>
        /// Gets or sets the service update interval milliseconds.
        /// </summary>
        public decimal ServiceUpdateIntervalMilliseconds
        {
            get => _serviceUpdateIntervalMilliseconds;
            set
            {
                if (SetField(ref _serviceUpdateIntervalMilliseconds, value))
                {
                    var defaultInterval = TimeSpan.FromMilliseconds(decimal.ToDouble(value));

                    // Set the inherited polling interval for every category.
                    foreach (var item in HardwareCategorySettings)
                    {
                        item.Polling.UpdateDefaultInterval(defaultInterval);
                    }
                }
            }
        }

        /// <summary>
        /// Gets or sets whether hidden sensors are included.
        /// </summary>
        public bool ShowHiddenSensors
        {
            get => _showHiddenSensors;
            set => SetField(ref _showHiddenSensors, value);
        }

        /// <summary>
        /// Gets or sets the SMART update cycle interval.
        /// </summary>
        public decimal SmartUpdateCycleInterval
        {
            get => _smartUpdateCycleInterval;
            set => SetField(ref _smartUpdateCycleInterval, value);
        }

        /// <summary>
        /// Gets or sets whether storage polling may wake sleeping drives.
        /// </summary>
        public bool ForceStorageWakeup
        {
            get => _forceStorageWakeup;
            set => SetField(ref _forceStorageWakeup, value);
        }

        /// <summary>
        /// Gets or sets whether Microsoft Storage Spaces pools and virtual disks are monitored.
        /// </summary>
        public bool IncludeStorageSpaces
        {
            get => _includeStorageSpaces;
            set => SetField(ref _includeStorageSpaces, value);
        }

        /// <summary>
        /// Gets or sets whether USB storage devices are excluded from monitoring and wake-up.
        /// </summary>
        public bool ExcludeUsbDevices
        {
            get => _excludeUsbDevices;
            set => SetField(ref _excludeUsbDevices, value);
        }

        /// <summary>
        /// Gets or sets whether unknown SMBus controllers may be probed for memory modules.
        /// </summary>
        public bool ProbeUnknownMemorySMBusControllers
        {
            get => _probeUnknownMemorySMBusControllers;
            set => SetField(ref _probeUnknownMemorySMBusControllers, value);
        }

        /// <summary>
        /// Gets or sets whether DDC/CI VCP display values are queried.
        /// </summary>
        public bool IncludeDisplayVCPValues
        {
            get => _includeDisplayVCPValues;
            set => SetField(ref _includeDisplayVCPValues, value);
        }

        /// <summary>
        /// Gets or sets the status text.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set
            {
                _statusMessage = null;
                SetField(ref _statusText, value ?? string.Empty);
            }
        }

        /// <summary>
        /// Gets or sets the update interval milliseconds.
        /// </summary>
        public decimal UpdateIntervalMilliseconds
        {
            get => _updateIntervalMilliseconds;
            set => SetField(ref _updateIntervalMilliseconds, value);
        }

        /// <summary>
        /// Gets or sets the selected hardware monitor update mode.
        /// </summary>
        public SelectionItem<HardwareMonitorUpdateMode> SelectedUpdateMode
        {
            get => _selectedUpdateMode;
            set => SetField(ref _selectedUpdateMode, value ?? UpdateModes[0]);
        }

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            LocalizedViewModelSubscriptions.Unregister(this);

            _cancellationTokenSource.Cancel();

            foreach (var item in HardwareCategorySettings)
            {
                item.PropertyChanged -= OnHardwareCategorySettingChanged;
            }

            ClearCredentialEditors();
            _cancellationTokenSource.Dispose();
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates the available connection setting categories with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<ConnectionSettingsCategory>[] CreateConnectionCategories() =>
        [
            new(ConnectionSettingsCategory.Connection, LanguageResources.ConnectionHeader        ),
            new(ConnectionSettingsCategory.Security  , LanguageResources.ConnectionSecurityHeader),
            new(ConnectionSettingsCategory.Advanced  , LanguageResources.ConnectionAdvancedHeader),
        ];

        /// <summary>
        /// Creates the available hardware setting categories with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<HardwareSettingsCategory>[] CreateHardwareCategories() =>
        [
            new(HardwareSettingsCategory.HardwareCategories, LanguageResources.SettingsHardwareCategoriesHeader    ),
            new(HardwareSettingsCategory.Sensors           , LanguageResources.SettingsSensorsCategoryHeader       ),
            new(HardwareSettingsCategory.Memory            , LanguageResources.HardwareSelectionMemoryHeader       ),
            new(HardwareSettingsCategory.Storage           , LanguageResources.HardwareSelectionStorageHeader      ),
            new(HardwareSettingsCategory.Display           , LanguageResources.HardwareSelectionDisplayHeader      ),
            new(HardwareSettingsCategory.Network           , LanguageResources.SettingsNetworkSensorsCategoryHeader),
        ];

        /// <summary>
        /// Creates the available connection security modes with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<ConnectionSecurityMode>[] CreateSecurityModes() =>
        [
            new(ConnectionSecurityMode.Unencrypted                 , LanguageResources.ConnectionSecurityUnencrypted ),
            new(ConnectionSecurityMode.TLS                         , LanguageResources.ConnectionSecurityTLS         ),
            new(ConnectionSecurityMode.TLSAllowUntrustedCertificate, LanguageResources.ConnectionSecurityTLSUntrusted),
        ];

        /// <summary>
        /// Creates the available server setting categories with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<ServerSettingsCategory>[] CreateServerCategories() =>
        [
            new(ServerSettingsCategory.General           , LanguageResources.SettingsGeneralTabHeader                ),
            new(ServerSettingsCategory.SensorHistory     , LanguageResources.SensorHistoryHeader                     ),
            new(ServerSettingsCategory.Diagnostics       , LanguageResources.SettingsDiagnosticsCategoryHeader       ),
            new(ServerSettingsCategory.ServicePermissions, LanguageResources.SettingsServicePermissionsCategoryHeader),
            new(ServerSettingsCategory.Network           , LanguageResources.HardwareSelectionNetworkHeader          ),
            new(ServerSettingsCategory.Credentials       , LanguageResources.CredentialsHeader                       ),
        ];

        /// <summary>
        /// Creates the available log severities with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<LogLevel>[] CreateLogLevels() =>
        [
            new(LogLevel.Disabled, LanguageResources.LogLevelDisabled),
            new(LogLevel.Trace   , LanguageResources.LogLevelTrace   ),
            new(LogLevel.Debug   , LanguageResources.LogLevelDebug   ),
            new(LogLevel.Info    , LanguageResources.LogLevelInfo    ),
            new(LogLevel.Warn    , LanguageResources.LogLevelWarn    ),
            new(LogLevel.Error   , LanguageResources.LogLevelError   ),
            new(LogLevel.Fatal   , LanguageResources.LogLevelFatal   ),
        ];

        /// <summary>
        /// Creates the available service startup priorities with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<HardwareMonitorServiceStartupPriority>[] CreateServiceStartupPriorities() =>
        [
            new(HardwareMonitorServiceStartupPriority.Low   , LanguageResources.ServiceStartupPriorityLow   ),
            new(HardwareMonitorServiceStartupPriority.Normal, LanguageResources.ServiceStartupPriorityNormal),
            new(HardwareMonitorServiceStartupPriority.High  , LanguageResources.ServiceStartupPriorityHigh  ),
        ];

        /// <summary>
        /// Creates the available update transmission modes with the current labels.
        /// </summary>
        /// <returns>The translated choices.</returns>
        private static SelectionItem<HardwareMonitorUpdateMode>[] CreateUpdateModes() =>
        [
            new(HardwareMonitorUpdateMode.Delta,
                LanguageResources.UpdateModeDeltaHeader,
                LanguageResources.UpdateModeDeltaToolTip),
            new(HardwareMonitorUpdateMode.FullSnapshot,
                LanguageResources.UpdateModeFullSnapshotHeader,
                LanguageResources.UpdateModeFullSnapshotToolTip),
        ];

        /// <summary>
        /// Updates editor labels and retains the current option selections.
        /// </summary>
        void ILocalizedViewModel.RefreshLocalization()
        {
            SelectedConnectionCategory     = LocalizedChoices.Refresh(ConnectionCategories    , SelectedConnectionCategory    , CreateConnectionCategories    ());
            SelectedHardwareCategory       = LocalizedChoices.Refresh(HardwareCategories      , SelectedHardwareCategory      , CreateHardwareCategories      ());
            SelectedSecurityMode           = LocalizedChoices.Refresh(SecurityModes           , SelectedSecurityMode          , CreateSecurityModes           ());
            SelectedServerCategory         = LocalizedChoices.Refresh(ServerCategories        , SelectedServerCategory        , CreateServerCategories        ());
            SelectedLogLevel               = LocalizedChoices.Refresh(LogLevels               , SelectedLogLevel              , CreateLogLevels               ());
            SelectedServiceStartupPriority = LocalizedChoices.Refresh(ServiceStartupPriorities, SelectedServiceStartupPriority, CreateServiceStartupPriorities());
            SelectedUpdateMode             = LocalizedChoices.Refresh(UpdateModes             , SelectedUpdateMode            , CreateUpdateModes             ());

            // Update the hardware rows without replacing their editable settings.
            foreach (var category in HardwareCategorySettings)
            {
                category.RefreshLocalization(HardwareMonitorTranslation.GetHardwareKindName(category.HardwareKind));
            }

            if (_statusMessage is not null)
            {
                SetField(ref _statusText, _statusMessage.Text, nameof(StatusText));
            }

            OnPropertyChanged(nameof(AccessRole                         ));
            OnPropertyChanged(nameof(AuthenticationTokenVisibilityHeader));
            OnPropertyChanged(nameof(PrimaryActionHeader                ));
            OnPropertyChanged(nameof(Title                              ));
        }

        /// <summary>
        /// Updates the editor status from a translation resource.
        /// </summary>
        /// <param name="resourceKey">The message resource key.</param>
        /// <param name="arguments">The values placed into the message.</param>
        private void SetStatusMessage(string resourceKey, params object[] arguments)
        {
            _statusMessage = new LocalizedMessage(resourceKey, arguments);

            SetField(ref _statusText, _statusMessage.Text, nameof(StatusText));
        }

        /// <summary>
        /// Validates the edited profile and applies authorized service changes.
        /// </summary>
        /// <returns>A task that completes after the profile is accepted or validation fails.</returns>
        private async Task AcceptAsync()
        {
            if (IsServiceOnly)
            {
                if (!_serviceConfigurationLoaded
                 || !CanManageServiceConfiguration
                 || !ValidateServerSettings())
                {
                    return;
                }

                IsBusy = true;

                try
                {
                    if (await ApplyServerSettingsAsync().ConfigureAwait(true))
                    {
                        CloseRequested?.Invoke(this, null);
                    }
                }
                finally
                {
                    IsBusy = false;
                }

                return;
            }

            if (!TryCreateProfile(out var profile)
             || !ValidateServerSettings())
            {
                return;
            }

            IsBusy = true;

            try
            {
                if (!await ApplyServerSettingsAsync().ConfigureAwait(true))
                {
                    return;
                }

                CloseRequested?.Invoke(this, profile);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Adds a credential editor when credential management is permitted.
        /// </summary>
        private void AddCredential()
        {
            if (CanManageCredentials)
            {
                AddCredentialEditor(HardwareMonitorCredentialEditorViewModel.CreateNew());
            }
        }

        /// <summary>
        /// Loads hardware-category settings into the connection editor.
        /// </summary>
        /// <param name="hardwareOptions">The selected hardware discovery settings.</param>
        private void ApplyHardwareOptions(HardwareMonitorHardwareOptions hardwareOptions)
        {
            hardwareOptions = HardwareMonitorHardwareOptions.CloneOrDefault(hardwareOptions);

            ExcludeInactiveNetworkAdapters       = hardwareOptions.ExcludeInactiveNetworkAdapters;
            ExcludeVirtualNetworkAdapters        = hardwareOptions.ExcludeVirtualNetworkAdapters;
            ExcludeHiddenOrFilterNetworkAdapters = hardwareOptions.ExcludeHiddenOrFilterNetworkAdapters;
            MissingSensorValueRemovalThreshold   = hardwareOptions.MissingSensorValueRemovalThreshold;
            MissingSensorValueStaleThreshold     = hardwareOptions.MissingSensorValueStaleThreshold;
            SmartUpdateCycleInterval             = hardwareOptions.SmartUpdateCycleInterval;
            ForceStorageWakeup                   = hardwareOptions.ForceStorageWakeup;
            IncludeStorageSpaces                 = hardwareOptions.IncludeStorageSpaces;
            ExcludeUsbDevices                    = hardwareOptions.ExcludeUsbDevices;
            ProbeUnknownMemorySMBusControllers   = hardwareOptions.ProbeUnknownMemorySMBusControllers;
            IncludeDisplayVCPValues              = hardwareOptions.IncludeDisplayVCPValues;
        }

        /// <summary>
        /// Rebuilds the hardware category rows and their interval editors.
        /// </summary>
        /// <param name="hardwareOptions">The hardware selection and rediscovery overrides to display.</param>
        /// <param name="intervals">The polling overrides to display.</param>
        private void ApplyHardwareCategorySettings(
            HardwareMonitorHardwareOptions hardwareOptions,
            HardwareCategoryUpdateIntervals intervals)
        {
            hardwareOptions = HardwareMonitorHardwareOptions.CloneOrDefault(hardwareOptions);
            intervals = HardwareCategoryUpdateIntervals.CloneOrDefault(intervals);

            // Unsubscribe from changes to the current category rows.
            foreach (var item in HardwareCategorySettings)
            {
                item.PropertyChanged -= OnHardwareCategorySettingChanged;
            }

            HardwareCategorySettings.Clear();

            var defaultInterval = TimeSpan.FromMilliseconds(decimal.ToDouble(ServiceUpdateIntervalMilliseconds));

            var hardwareCategories = HardwareCategoryUpdateIntervals.HardwareKinds
                .OrderBy(HardwareMonitorTranslation.GetHardwareKindName, StringComparer.Create(Culture.GetCurrent(), true))
                .ThenBy(hardwareKind => hardwareKind);

            // Add a row with a polling editor for each hardware category.
            // Include a rediscovery editor for periodic providers.
            foreach (var hardwareKind in hardwareCategories)
            {
                var displayName = HardwareMonitorTranslation.GetHardwareKindName(hardwareKind);

                var polling = new HardwareCategoryIntervalSettingsViewModel(
                    intervals.GetInterval(hardwareKind),
                    defaultInterval,
                    HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval,
                    HardwareMonitorProtocolDefaults.MaximumServiceUpdateInterval,
                    CanConfigureServiceUpdate,
                    LanguageResources.UseDefaultUpdateIntervalToolTip,
                    LanguageResources.HardwareCategoryUpdateIntervalToolTip);

                var rediscovery = HardwareProviderRediscoveryIntervals.HardwareKinds.Contains(hardwareKind)
                    ? new HardwareCategoryIntervalSettingsViewModel(
                        hardwareOptions.ProviderRediscoveryIntervals.GetInterval(hardwareKind),
                        GetDefaultProviderRediscoveryInterval(hardwareKind),
                        HardwareProviderRediscoveryIntervals.MinimumInterval,
                        HardwareProviderRediscoveryIntervals.MaximumInterval,
                        CanConfigureHardware || CanManageServiceConfiguration,
                        LanguageResources.HardwareProviderRediscoveryIntervalToolTip,
                        LanguageResources.HardwareProviderRediscoveryIntervalToolTip)
                    : null;

                var item = new HardwareCategorySettingsViewModel(
                    hardwareKind,
                    displayName,
                    GetHardwareCategoryEnabled(hardwareOptions, hardwareKind),
                    CanConfigureHardware,
                    polling,
                    rediscovery);

                item.PropertyChanged += OnHardwareCategorySettingChanged;

                HardwareCategorySettings.Add(item);
            }

            OnPropertyChanged(nameof(CanConfigureNetworkFilters));
        }

        /// <summary>
        /// Resolves the inherited provider interval shown by the editor.
        /// </summary>
        /// <param name="hardwareKind">The hardware kind associated with the provider.</param>
        /// <returns>The configured global interval or the provider-specific default.</returns>
        private TimeSpan GetDefaultProviderRediscoveryInterval(HardwareKind hardwareKind)
        {
            var minimum = (decimal)HardwareProviderRediscoveryIntervals.MinimumInterval.TotalMilliseconds;
            var maximum = (decimal)HardwareProviderRediscoveryIntervals.MaximumInterval.TotalMilliseconds;

            if (RediscoveryIntervalMilliseconds > 0)
            {
                return TimeSpan.FromMilliseconds(decimal.ToDouble(
                    Math.Clamp(RediscoveryIntervalMilliseconds, minimum, maximum)));
            }

            return HardwareProviderRediscoveryIntervals.GetDefaultInterval(hardwareKind);
        }

        /// <summary>
        /// Updates the displayed interval for rows that inherit the rediscovery default.
        /// </summary>
        private void UpdateDefaultProviderRediscoveryIntervals()
        {
            // Set the inherited rediscovery interval for categories that expose this editor.
            foreach (var item in HardwareCategorySettings)
            {
                item.Rediscovery?.UpdateDefaultInterval(GetDefaultProviderRediscoveryInterval(item.HardwareKind));
            }
        }

        /// <summary>
        /// Finds the selection item for the requested service autostart priority.
        /// </summary>
        /// <param name="priority">The requested priority. A null or unknown value selects Normal.</param>
        /// <returns>The matching selection item.</returns>
        private SelectionItem<HardwareMonitorServiceStartupPriority> FindServiceStartupPriority(
            HardwareMonitorServiceStartupPriority? priority)
        {
            return ServiceStartupPriorities.Find(item => item.Value == priority)
                ?? ServiceStartupPriorities.First(item => item.Value == HardwareMonitorServiceStartupPriority.Normal);
        }

        /// <summary>
        /// Loads editable values from the running service configuration.
        /// </summary>
        /// <param name="configuration">The service settings returned by the connection.</param>
        private void ApplyServiceConfiguration(HardwareMonitorServiceConfiguration configuration)
        {
            ServiceHost                       = configuration.Host;
            ServicePort                       = configuration.Port;
            ServiceUpdateIntervalMilliseconds = (decimal)configuration.ServiceUpdateInterval.TotalMilliseconds;
            RediscoveryIntervalMilliseconds   = configuration.RediscoveryInterval.HasValue ? (decimal)configuration.RediscoveryInterval.Value.TotalMilliseconds : 0;
            ShowHiddenSensors                 = configuration.IncludeHiddenSensors;
            KeepServiceRunningOnExit          = configuration.KeepServiceRunningOnExit;
            StartWithOperatingSystem          = configuration.StartWithOperatingSystem;
            IsServiceStartupPriorityAvailable = configuration.ServiceStartupPriority.HasValue;
            SelectedServiceStartupPriority    = FindServiceStartupPriority(configuration.ServiceStartupPriority);
            SelectedLogLevel                  = LogLevels.Find(item => item.Value == configuration.LogLevel)
                                             ?? LogLevels.First(item => item.Value == LogLevel.Error);
            EnableIoctlLogging                = configuration.EnableIoctlLogging;
            UpdateWithoutSubscribers          = configuration.UpdateWithoutSubscribers;
            RecordSensorHistory               = configuration.SensorHistoryRecording.Enabled;
            FollowServiceUpdateInterval       = configuration.SensorHistoryRecording.FollowServiceUpdateInterval;
            RecordingIntervalSeconds          = (decimal)configuration.SensorHistoryRecording.SamplingInterval.TotalSeconds;
            RecordingRetentionDays            = (decimal)configuration.SensorHistoryRecording.Retention.TotalDays;

            _historyProviderID                = configuration.SensorHistoryRecording.ProviderID;
            _historySQLiteDatabasePath        = configuration.SensorHistoryRecording.SQLiteDatabasePath;
            _influencePolicy                  = configuration.InfluencePolicy;

            NotifyInfluenceProperties();

            AllowRemoteConnections            = configuration.AllowRemoteConnections;
            ServerUseTLS                      = configuration.UseTLS;
            ServerCertificatePath             = configuration.ServerCertificatePath;
            ServerCertificatePassword         = string.Empty;

            ApplyHardwareOptions(configuration.HardwareOptions);

            ApplyHardwareCategorySettings(
                configuration.HardwareOptions,
                configuration.HardwareCategoryUpdateIntervals);

            if (string.IsNullOrWhiteSpace(configuration.Language))
            {
                if (!_offersApplicationLanguage)
                {
                    // Retain a remote service's existing inherited preference when editing other settings.
                    _offersApplicationLanguage = true;
                    OnPropertyChanged(nameof(ServiceLanguages));
                }

                SelectedServiceLanguage = s_applicationLanguage;
            }
            else
            {
                var serviceLanguage = Culture.Normalize(configuration.Language);
                SelectedServiceLanguage = SupportedLanguages.FirstOrDefault(language =>
                    string.Equals(language.Name, serviceLanguage, StringComparison.OrdinalIgnoreCase)) ?? SupportedLanguages[0];
            }
        }

        /// <summary>
        /// Sends edited service settings and credentials to the connected service.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the settings are accepted; otherwise, <see langword="false"/>.
        /// </returns>
        private async Task<bool> ApplyServerSettingsAsync()
        {
            if (_session == null)
            {
                return true;
            }

            // Create a fingerprint of the current credentials to determine if they have changed since the last persistence operation.
            var credentialFingerprint = CreateCredentialFingerprint();

            // Fingerprints avoid sending privileged updates when the editable values did not
            // change. Credentials are combined with configuration when both need persistence.
            var credentialsChanged = CanManageCredentials
                                  && _serviceConfigurationLoaded
                                  && !string.Equals(
                                         _credentialFingerprint,
                                         credentialFingerprint,
                                         StringComparison.Ordinal);

            if (CanManageServiceConfiguration && _serviceConfigurationLoaded)
            {
                var serviceConfiguration = CreateServiceConfiguration();
                var fingerprint          = CreateServiceConfigurationFingerprint(serviceConfiguration);

                // Check if the service configuration has changed since the last persistence operation.
                if (!string.Equals(_serviceConfigurationFingerprint, fingerprint, StringComparison.Ordinal))
                {
                    try
                    {
                        if (credentialsChanged)
                        {
                            await _session.UpdateServiceConfigurationAndCredentialsAsync(
                                serviceConfiguration,
                                ServiceCredentials.Select(item => item.CreateUpdate()).ToArray(),
                                _cancellationTokenSource.Token).ConfigureAwait(true);
                            MarkCredentialsPersisted(credentialFingerprint);
                            credentialsChanged = false;
                        }
                        else
                        {
                            await _session.UpdateServiceConfigurationAsync(
                                serviceConfiguration,
                                _cancellationTokenSource.Token).ConfigureAwait(true);
                        }

                        _serviceConfigurationFingerprint = fingerprint;
                    }
                    catch (Exception ex)
                    {
                        StatusText = ex.GetBaseException().Message;

                        return false;
                    }
                }
            }
            // Check if the service update interval has changed since the last persistence operation.
            else if (CanConfigureServiceUpdate)
            {
                // Restricted sessions expose polling configuration as their editable service settings.
                var serviceInterval   = TimeSpan.FromMilliseconds(decimal.ToDouble(ServiceUpdateIntervalMilliseconds));
                var categoryIntervals = CreateHardwareCategoryUpdateIntervals();

                try
                {
                    if (serviceInterval != _session.ServiceUpdateInterval)
                    {
                        await _session.SetServiceUpdateIntervalAsync(serviceInterval, _cancellationTokenSource.Token).ConfigureAwait(true);
                    }

                    if (!HardwareCategoryUpdateIntervals.AreEquivalent(
                            categoryIntervals,
                            _session.HardwareCategoryUpdateIntervals))
                    {
                        await _session.SetHardwareCategoryUpdateIntervalsAsync(
                            categoryIntervals,
                            _cancellationTokenSource.Token).ConfigureAwait(true);
                    }
                }
                catch (Exception ex)
                {
                    StatusText = ex.GetBaseException().Message;

                    return false;
                }
            }

            if (!credentialsChanged)
            {
                return true;
            }

            // Configuration was unchanged, so credentials can be updated independently here.
            try
            {
                await _session.UpdateCredentialsAsync(
                    ServiceCredentials.Select(item => item.CreateUpdate()).ToArray(),
                    _cancellationTokenSource.Token).ConfigureAwait(true);

                MarkCredentialsPersisted(credentialFingerprint);
            }
            catch (Exception ex)
            {
                StatusText = ex.GetBaseException().Message;

                return false;
            }

            return true;
        }

        /// <summary>
        /// Marks the credential editors as persisted and stores their fingerprint.
        /// </summary>
        /// <param name="fingerprint">The fingerprint of the persisted credential set.</param>
        private void MarkCredentialsPersisted(string fingerprint)
        {
            foreach (var credential in ServiceCredentials)
            {
                credential.MarkPersisted();
            }

            _credentialFingerprint = fingerprint;
        }

        /// <summary>
        /// Invokes the editor's cancellation callback.
        /// </summary>
        private void Cancel()
        {
            CloseRequested?.Invoke(this, null);
        }

        /// <summary>
        /// Builds transport and authentication options from the editor values.
        /// </summary>
        /// <returns>The edited connection options.</returns>
        private HardwareMonitorConnectionOptions CreateConnectionOptions()
        {
            var securityMode = SelectedSecurityMode?.Value ?? ConnectionSecurityMode.Unencrypted;

            return new HardwareMonitorConnectionOptions
            {
                Host                            = Host.Trim(),
                Port                            = decimal.ToInt32(decimal.Truncate(Port)),
                AuthenticationToken             = AuthenticationToken.Trim(),
                UseLocalTransport               = UsesLocalTransport(),
                UseTLS                          = securityMode != ConnectionSecurityMode.Unencrypted,
                AllowUntrustedServerCertificate = securityMode == ConnectionSecurityMode.TLSAllowUntrustedCertificate,
                MaximumConnectionAttempts       = decimal.ToInt32(decimal.Truncate(MaximumConnectionAttempts)),
            };
        }

        /// <summary>
        /// Builds service configuration from the editable server settings.
        /// </summary>
        /// <returns>The requested service configuration.</returns>
        private HardwareMonitorServiceConfiguration CreateServiceConfiguration()
        {
            TimeSpan? rediscoveryInterval = null;

            if (RediscoveryIntervalMilliseconds > 0)
            {
                rediscoveryInterval = TimeSpan.FromMilliseconds(decimal.ToDouble(RediscoveryIntervalMilliseconds));
            }

            var applicationLanguage = _offersApplicationLanguage ? string.Empty : Culture.DefaultName;

            return new HardwareMonitorServiceConfiguration
            {
                Language                        = SelectedServiceLanguage?.Name ?? applicationLanguage,
                Host                            = ServiceHost.Trim(),
                Port                            = decimal.ToInt32(decimal.Truncate(ServicePort)),
                ServiceUpdateInterval           = TimeSpan.FromMilliseconds(decimal.ToDouble(ServiceUpdateIntervalMilliseconds)),
                HardwareCategoryUpdateIntervals = CreateHardwareCategoryUpdateIntervals(),
                RediscoveryInterval             = rediscoveryInterval,
                BackendID                       = ProductBackendID,
                UpdateWithoutSubscribers        = UpdateWithoutSubscribers,
                SensorHistoryRecording          = new SensorHistoryRecordingOptions
                {
                    Enabled                     = RecordSensorHistory,
                    ProviderID                  = _historyProviderID,
                    FollowServiceUpdateInterval = FollowServiceUpdateInterval,
                    SamplingInterval            = TimeSpan.FromSeconds(decimal.ToDouble(RecordingIntervalSeconds)),
                    Retention                   = TimeSpan.FromDays(decimal.ToDouble(RecordingRetentionDays)),
                    SQLiteDatabasePath          = _historySQLiteDatabasePath,
                },
                IncludeHiddenSensors            = ShowHiddenSensors,
                HardwareOptions                 = CreateHardwareOptions(),
                KeepServiceRunningOnExit        = KeepServiceRunningOnExit,
                StartWithOperatingSystem        = StartWithOperatingSystem,
                ServiceStartupPriority          = IsServiceStartupPriorityAvailable
                    ? SelectedServiceStartupPriority.Value
                    : null,
                LogLevel                        = SelectedLogLevel?.Value ?? LogLevel.Error,
                EnableIoctlLogging              = EnableIoctlLogging,
                InfluencePolicy                 = _influencePolicy,
                AllowRemoteConnections          = AllowRemoteConnections,
                UseTLS                          = ServerUseTLS,
                ServerCertificatePath           = ServerCertificatePath.Trim(),
                ServerCertificatePassword       = ServerCertificatePassword,
            };
        }

        /// <summary>
        /// Summarizes editable service settings for change detection.
        /// </summary>
        /// <param name="configuration">The service settings to compare.</param>
        /// <returns>A fingerprint of the editable configuration.</returns>
        private static string CreateServiceConfigurationFingerprint(HardwareMonitorServiceConfiguration configuration)
        {
            return JsonSerializer.Serialize(configuration);
        }

        /// <summary>
        /// Creates a category-specific service update interval configuration from the editable rows.
        /// </summary>
        /// <returns>The configured category interval overrides.</returns>
        private HardwareCategoryUpdateIntervals CreateHardwareCategoryUpdateIntervals()
        {
            var intervals = new HardwareCategoryUpdateIntervals();

            // Copy each category's polling override.
            foreach (var item in HardwareCategorySettings)
            {
                intervals.SetInterval(item.HardwareKind, item.Polling.GetInterval());
            }

            return intervals;
        }

        /// <summary>
        /// Checks whether the service policy permits a configuration category.
        /// </summary>
        /// <param name="policy">The configuration category to check.</param>
        /// <returns>
        /// <see langword="true"/> when the policy grants this category; otherwise, <see langword="false"/>.
        /// </returns>
        private bool HasInfluence(HardwareMonitorServiceInfluencePolicy policy)
        {
            return (_influencePolicy & policy) == policy;
        }

        /// <summary>
        /// Enables or disables a service configuration category in the editor.
        /// </summary>
        /// <param name="policy">The configuration category to update.</param>
        /// <param name="enabled">Whether the category may be changed.</param>
        private void SetInfluence(HardwareMonitorServiceInfluencePolicy policy, bool enabled)
        {
            var next = enabled ? _influencePolicy | policy : _influencePolicy & ~policy;

            if (_influencePolicy == next)
            {
                return;
            }

            _influencePolicy = next;
            NotifyInfluenceProperties();
        }

        /// <summary>
        /// Refreshes bindings that depend on the service influence policy.
        /// </summary>
        private void NotifyInfluenceProperties()
        {
            OnPropertyChanged(nameof(AllowServiceUpdateIntervalChanges));
            OnPropertyChanged(nameof(AllowHardwareMonitoringChanges   ));
            OnPropertyChanged(nameof(AllowServiceConfigurationChanges ));
            OnPropertyChanged(nameof(AllowCredentialChanges           ));
            OnPropertyChanged(nameof(AllowServiceRestart              ));
            OnPropertyChanged(nameof(AllowServiceShutdown             ));
            OnPropertyChanged(nameof(AllowApplicationUpdates          ));
        }

        /// <summary>
        /// Computes a fingerprint of pending credential edits.
        /// </summary>
        /// <returns>The credential edit fingerprint.</returns>
        private string CreateCredentialFingerprint()
        {
            return string.Join("\n", ServiceCredentials.Select(item => item.CreateFingerprint()));
        }

        /// <summary>
        /// Returns the persisted discovery selection for one hardware category.
        /// </summary>
        /// <param name="hardwareOptions">The hardware options to inspect.</param>
        /// <param name="hardwareKind">The category whose selection is requested.</param>
        /// <returns><see langword="true"/> when the category is enabled; otherwise, <see langword="false"/>.</returns>
        private static bool GetHardwareCategoryEnabled(
            HardwareMonitorHardwareOptions hardwareOptions,
            HardwareKind hardwareKind)
        {
            return hardwareKind switch
            {
                HardwareKind.ACPI                => hardwareOptions.IncludeACPI,
                HardwareKind.AuxiliaryController => hardwareOptions.IncludeAuxiliaryControllers,
                HardwareKind.Battery             => hardwareOptions.IncludeBattery,
                HardwareKind.Chipset             => hardwareOptions.IncludeChipset,
                HardwareKind.Cooling             => hardwareOptions.IncludeCooler,
                HardwareKind.CPU                 => hardwareOptions.IncludeCPU,
                HardwareKind.Display             => hardwareOptions.IncludeDisplay,
                HardwareKind.EmbeddedController  => hardwareOptions.IncludeEmbeddedController,
                HardwareKind.Firmware            => hardwareOptions.IncludeSMBIOS,
                HardwareKind.GPU                 => hardwareOptions.IncludeGPU,
                HardwareKind.Memory              => hardwareOptions.IncludeMemory,
                HardwareKind.Network             => hardwareOptions.IncludeNetwork,
                HardwareKind.PowerMonitor        => hardwareOptions.IncludePowerMonitor,
                HardwareKind.PSU                 => hardwareOptions.IncludePSU,
                HardwareKind.Storage             => hardwareOptions.IncludeStorage,
                HardwareKind.SuperIO             => hardwareOptions.IncludeSuperIO,
                HardwareKind.UPS                 => hardwareOptions.IncludeUPS,
                HardwareKind.Other               => hardwareOptions.IncludeOther,
                _                                => false,
            };
        }

        /// <summary>
        /// Returns the editable discovery selection for one hardware category.
        /// </summary>
        /// <param name="hardwareKind">The category whose selection is requested.</param>
        /// <returns><see langword="true"/> when the category is enabled; otherwise, <see langword="false"/>.</returns>
        private bool IsHardwareCategoryEnabled(HardwareKind hardwareKind)
        {
            return HardwareCategorySettings.Find(item => item.HardwareKind == hardwareKind)?.IsHardwareEnabled == true;
        }

        /// <summary>
        /// Updates settings whose availability depends on a hardware-category selection.
        /// </summary>
        /// <param name="sender">The category row that changed.</param>
        /// <param name="e">The property change details.</param>
        private void OnHardwareCategorySettingChanged(object sender, PropertyChangedEventArgs e)
        {
            if (sender is HardwareCategorySettingsViewModel
                {
                    HardwareKind: HardwareKind.Network,
                }
             && string.Equals(e.PropertyName, nameof(HardwareCategorySettingsViewModel.IsHardwareEnabled), StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(CanConfigureNetworkFilters));
            }
        }

        /// <summary>
        /// Builds hardware discovery options from the category controls.
        /// </summary>
        /// <returns>The selected hardware discovery options.</returns>
        private HardwareMonitorHardwareOptions CreateHardwareOptions()
        {
            var rediscoveryIntervals = new HardwareProviderRediscoveryIntervals();

            // Copy the rediscovery overrides from the categories with periodic providers.
            foreach (var item in HardwareCategorySettings)
            {
                if (item.Rediscovery != null)
                {
                    rediscoveryIntervals.SetInterval(item.HardwareKind, item.Rediscovery.GetInterval());
                }
            }

            return new HardwareMonitorHardwareOptions
            {
                IncludeACPI                          = IsHardwareCategoryEnabled(HardwareKind.ACPI               ),
                IncludeAuxiliaryControllers          = IsHardwareCategoryEnabled(HardwareKind.AuxiliaryController),
                IncludeBattery                       = IsHardwareCategoryEnabled(HardwareKind.Battery            ),
                IncludeChipset                       = IsHardwareCategoryEnabled(HardwareKind.Chipset            ),
                IncludeCooler                        = IsHardwareCategoryEnabled(HardwareKind.Cooling            ),
                IncludeCPU                           = IsHardwareCategoryEnabled(HardwareKind.CPU                ),
                IncludeDisplay                       = IsHardwareCategoryEnabled(HardwareKind.Display            ),
                IncludeEmbeddedController            = IsHardwareCategoryEnabled(HardwareKind.EmbeddedController ),
                IncludeGPU                           = IsHardwareCategoryEnabled(HardwareKind.GPU                ),
                IncludeMemory                        = IsHardwareCategoryEnabled(HardwareKind.Memory             ),
                IncludeStorage                       = IsHardwareCategoryEnabled(HardwareKind.Storage            ),
                IncludeNetwork                       = IsHardwareCategoryEnabled(HardwareKind.Network            ),
                IncludeOther                         = IsHardwareCategoryEnabled(HardwareKind.Other              ),
                IncludePowerMonitor                  = IsHardwareCategoryEnabled(HardwareKind.PowerMonitor       ),
                IncludePSU                           = IsHardwareCategoryEnabled(HardwareKind.PSU                ),
                IncludeSMBIOS                        = IsHardwareCategoryEnabled(HardwareKind.Firmware           ),
                IncludeSuperIO                       = IsHardwareCategoryEnabled(HardwareKind.SuperIO            ),
                IncludeUPS                           = IsHardwareCategoryEnabled(HardwareKind.UPS                ),
                ExcludeInactiveNetworkAdapters       = ExcludeInactiveNetworkAdapters,
                ExcludeVirtualNetworkAdapters        = ExcludeVirtualNetworkAdapters,
                ExcludeHiddenOrFilterNetworkAdapters = ExcludeHiddenOrFilterNetworkAdapters,
                MissingSensorValueRemovalThreshold   = decimal.ToInt32(decimal.Truncate(MissingSensorValueRemovalThreshold)),
                MissingSensorValueStaleThreshold     = decimal.ToInt32(decimal.Truncate(MissingSensorValueStaleThreshold)),
                SmartUpdateCycleInterval             = decimal.ToInt32(decimal.Truncate(SmartUpdateCycleInterval)),
                ForceStorageWakeup                   = ForceStorageWakeup,
                IncludeStorageSpaces                 = IncludeStorageSpaces,
                ExcludeUsbDevices                    = ExcludeUsbDevices,
                ProbeUnknownMemorySMBusControllers   = ProbeUnknownMemorySMBusControllers,
                IncludeDisplayVCPValues              = IncludeDisplayVCPValues,
                ProviderRediscoveryIntervals         = rediscoveryIntervals,
            };
        }

        /// <summary>
        /// Builds sensor subscription options from the connection editor.
        /// </summary>
        /// <returns>The selected sensor update options.</returns>
        private HardwareMonitorSubscriptionOptions CreateSubscriptionOptions()
        {
            TimeSpan? rediscoveryInterval = null;

            if (RediscoveryIntervalMilliseconds > 0)
            {
                rediscoveryInterval = TimeSpan.FromMilliseconds(decimal.ToDouble(RediscoveryIntervalMilliseconds));
            }

            return new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = SelectedUpdateMode?.Value ?? HardwareMonitorUpdateMode.Delta,
                UpdateInterval       = TimeSpan.FromMilliseconds(decimal.ToDouble(UpdateIntervalMilliseconds)),
                RediscoveryInterval  = rediscoveryInterval,
                IncludeHiddenSensors = ShowHiddenSensors,
                HardwareOptions      = CreateHardwareOptions(),
            };
        }

        /// <summary>
        /// Loads service settings and credential metadata for authorized editing.
        /// </summary>
        /// <returns>A task that completes after service settings are loaded.</returns>
        private async Task LoadServiceConfigurationAsync()
        {
            // Preserve local editable values when the session lacks authorization or the service configuration request fails.
            if (!CanManageServiceConfiguration)
            {
                return;
            }

            try
            {
                var result = await _session.GetServiceConfigurationAsync(_cancellationTokenSource.Token).ConfigureAwait(true);

                if (result?.Configuration != null)
                {
                    ApplyServiceConfiguration(result.Configuration);
                }

                if (CanManageCredentials)
                {
                    ClearCredentialEditors();

                    // Add an editor for each credential returned by the service.
                    foreach (var credential in result?.Credentials
                        ?? Array.Empty<HardwareMonitorCredentialInfo>())
                    {
                        AddCredentialEditor(new HardwareMonitorCredentialEditorViewModel(credential));
                    }
                }

                _serviceConfigurationLoaded = true;

                AcceptCommand.NotifyCanExecuteChanged();

                _serviceConfigurationFingerprint = CreateServiceConfigurationFingerprint(CreateServiceConfiguration());
                _credentialFingerprint           = CreateCredentialFingerprint();
            }
            catch (OperationCanceledException) when (_cancellationTokenSource.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                StatusText = ex.GetBaseException().Message;
            }
        }

        /// <summary>
        /// Adds a credential editor and observes its removal command.
        /// </summary>
        /// <param name="editor">The credential editor to add.</param>
        private void AddCredentialEditor(HardwareMonitorCredentialEditorViewModel editor)
        {
            editor.RemoveRequested += OnCredentialRemoveRequested;
            ServiceCredentials.Add(editor);
        }

        /// <summary>
        /// Clears the credential editors and their removal subscriptions.
        /// </summary>
        private void ClearCredentialEditors()
        {
            // Disconnect editor notifications before replacing the collection contents.
            foreach (var editor in ServiceCredentials)
            {
                editor.RemoveRequested -= OnCredentialRemoveRequested;
            }

            ServiceCredentials.Clear();
        }

        /// <summary>
        /// Removes a credential from the pending service changes if editing is permitted.
        /// </summary>
        /// <param name="sender">The credential editor that requested removal.</param>
        /// <param name="e">The removal request event.</param>
        private void OnCredentialRemoveRequested(object sender, EventArgs e)
        {
            if (CanManageCredentials
             && sender is HardwareMonitorCredentialEditorViewModel editor
             && ServiceCredentials.Remove(editor))
            {
                editor.RemoveRequested -= OnCredentialRemoveRequested;
            }
        }

        /// <summary>
        /// Tests the normalized profile currently shown in the editor.
        /// </summary>
        /// <returns>A task that completes after the connection probe.</returns>
        private async Task TestConnectionAsync()
        {
            // Exercise the same normalized profile that would be saved by the dialog.
            if (_clientFactory == null || !TryCreateProfile(out var profile))
            {
                return;
            }

            IsBusy = true;
            SetStatusMessage(nameof(LanguageResources.ConnectionTestInProgress));

            try
            {
                using var client = _clientFactory.Create(
                    profile.ConnectionOptions,
                    HardwareMonitorConnectionProfileNormalizer.GetSubscriptionOptions(profile));

                await client.DiscoverHardwareAsync(_cancellationTokenSource.Token).ConfigureAwait(true);

                SetStatusMessage(nameof(LanguageResources.ConnectionTestSucceeded));
            }
            catch (OperationCanceledException) when (_cancellationTokenSource.IsCancellationRequested)
            {
                // Ignore cancellation requested through the editor's lifetime token.
            }
            catch (Exception ex)
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionTestFailedFormat), ex.GetBaseException().Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Toggles visibility of the authentication token in the editor.
        /// </summary>
        private void ToggleAuthenticationTokenVisibility()
        {
            IsAuthenticationTokenVisible = !IsAuthenticationTokenVisible;
        }

        /// <summary>
        /// Builds a connection profile after validating the editor values.
        /// </summary>
        /// <param name="profile">Receives the validated connection profile.</param>
        /// <returns><see langword="true"/> when the editor values form a valid profile; otherwise, <see langword="false"/>.</returns>
        private bool TryCreateProfile(out HardwareMonitorConnectionProfile profile)
        {
            profile = null;

            if (!ValidateProfileSettings())
            {
                return false;
            }

            profile = new HardwareMonitorConnectionProfile
            {
                ID                  = _profileID,
                Name                = Name.Trim(),
                IsEnabled           = true,
                ConnectionOptions   = CreateConnectionOptions(),
                SubscriptionOptions = CreateSubscriptionOptions(),
            };

            return true;
        }

        /// <summary>
        /// Validates the connection endpoint and sensor update preferences.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the connection profile can be saved; otherwise, <see langword="false"/>.
        /// </returns>
        private bool ValidateProfileSettings()
        {
            // Validate in UI order so the first reported error points to the first field the user can correct.
            if (string.IsNullOrWhiteSpace(Name))
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionNameRequired));

                return false;
            }

            if (string.IsNullOrWhiteSpace(Host))
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionHostRequired));

                return false;
            }

            ApplyLocalConnectionDefaults();

            if (!PortValidation.IsValid(Port))
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionPortInvalid));

                return false;
            }

            if (string.IsNullOrWhiteSpace(AuthenticationToken) && !UsesLocalTransport())
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionAuthenticationTokenRequired));

                return false;
            }

            if (MaximumConnectionAttempts < 1
             || MaximumConnectionAttempts > int.MaxValue)
            {
                SetStatusMessage(nameof(LanguageResources.MaximumConnectionAttemptsInvalid));

                return false;
            }

            var maximumDeliveryInterval    = (decimal)HardwareMonitorProtocolDefaults.MaximumDeliveryInterval.TotalMilliseconds;
            var maximumRediscoveryInterval = (decimal)HardwareMonitorConnectionProfileNormalizer.MaximumRediscoveryInterval.TotalMilliseconds;

            var minimumRediscoveryInterval =
                Math.Max(
                    UpdateIntervalMilliseconds,
                    (decimal)HardwareMonitorConnectionProfileNormalizer.MinimumRediscoveryInterval.TotalMilliseconds);

            var minimumUpdateInterval      = (decimal)HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval.TotalMilliseconds;

            if (UpdateIntervalMilliseconds < minimumUpdateInterval
             || UpdateIntervalMilliseconds > maximumDeliveryInterval)
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionUpdateIntervalInvalid));

                return false;
            }

            if (RediscoveryIntervalMilliseconds < 0
             || (RediscoveryIntervalMilliseconds > 0
              && RediscoveryIntervalMilliseconds < minimumRediscoveryInterval)
             || RediscoveryIntervalMilliseconds > maximumRediscoveryInterval)
            {
                SetStatusMessage(nameof(LanguageResources.ConnectionRediscoveryIntervalInvalid));

                return false;
            }

            if (!ValidateProviderRediscoveryIntervals())
            {
                return false;
            }

            if (MissingSensorValueRemovalThreshold < 0)
            {
                SetStatusMessage(nameof(LanguageResources.MissingSensorValueRemovalThresholdInvalid));

                return false;
            }

            if (MissingSensorValueStaleThreshold < 0)
            {
                SetStatusMessage(nameof(LanguageResources.MissingSensorValueStaleThresholdInvalid));

                return false;
            }

            if (SmartUpdateCycleInterval < 1)
            {
                SetStatusMessage(nameof(LanguageResources.SmartUpdateCycleIntervalInvalid));

                return false;
            }

            return true;
        }

        /// <summary>
        /// Applies local service options to a loopback connection with an empty authentication token.
        /// </summary>
        private void ApplyLocalConnectionDefaults()
        {
            if (!string.IsNullOrWhiteSpace(AuthenticationToken)
             || !HardwareMonitorHost.IsLoopback(Host)
             || _localConnectionOptions is not HardwareMonitorConnectionOptions localOptions)
            {
                return;
            }

            Port                = localOptions.Port;
            AuthenticationToken = localOptions.AuthenticationToken;

            var securityMode = !localOptions.UseTLS
                ? ConnectionSecurityMode.Unencrypted
                : localOptions.AllowUntrustedServerCertificate
                    ? ConnectionSecurityMode.TLSAllowUntrustedCertificate
                    : ConnectionSecurityMode.TLS;

            SelectedSecurityMode = SecurityModes.First(item => item.Value == securityMode);
        }

        /// <summary>
        /// Checks for a token-free loopback profile that matches the managed IPC port.
        /// </summary>
        /// <returns>Whether the profile matches the managed IPC endpoint.</returns>
        private bool UsesLocalTransport()
            => string.IsNullOrWhiteSpace(AuthenticationToken)
            && HardwareMonitorHost.IsLoopback(Host)
            && _localConnectionOptions is { UseLocalTransport: true } options
            && options.Port == Port;

        /// <summary>
        /// Validates the edited listener, polling, and service startup settings.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when service settings can be submitted; otherwise, <see langword="false"/>.
        /// </returns>
        private bool ValidateServerSettings()
        {
            if (IsServiceOnly && !ValidateProviderRediscoveryIntervals())
            {
                return false;
            }

            // Validate the service address, port, and transport settings.
            if (CanManageServiceConfiguration && _serviceConfigurationLoaded)
            {
                var minimumRecordingIntervalSeconds = (decimal)SensorHistoryRecordingOptions.MinimumSamplingInterval.TotalSeconds;
                var maximumRecordingIntervalSeconds = (decimal)SensorHistoryRecordingOptions.MaximumSamplingInterval.TotalSeconds;
                var minimumRecordingRetentionDays   = (decimal)SensorHistoryRecordingOptions.MinimumRetention.TotalDays;
                var maximumRecordingRetentionDays   = (decimal)SensorHistoryRecordingOptions.MaximumRetention.TotalDays;

                if ((!FollowServiceUpdateInterval
                  && (RecordingIntervalSeconds < minimumRecordingIntervalSeconds
                   || RecordingIntervalSeconds > maximumRecordingIntervalSeconds))
                 || RecordingRetentionDays < minimumRecordingRetentionDays
                 || RecordingRetentionDays > maximumRecordingRetentionDays)
                {
                    SetStatusMessage(nameof(LanguageResources.SensorHistoryRecordingSettingsInvalid));

                    return false;
                }

                if (string.IsNullOrWhiteSpace(ServiceHost))
                {
                    SetStatusMessage(nameof(LanguageResources.ServerHostRequired));

                    return false;
                }

                if (!PortValidation.IsValid(ServicePort))
                {
                    SetStatusMessage(nameof(LanguageResources.ConnectionPortInvalid));

                    return false;
                }

                if (ServerUseTLS
                 && string.IsNullOrWhiteSpace(ServerCertificatePath))
                {
                    SetStatusMessage(nameof(LanguageResources.ServerCertificatePathRequired));

                    return false;
                }
            }

            if (CanConfigureServiceUpdate)
            {
                var minimumServiceInterval = (decimal)HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval.TotalMilliseconds;
                var maximumServiceInterval = (decimal)HardwareMonitorProtocolDefaults.MaximumServiceUpdateInterval.TotalMilliseconds;

                if (ServiceUpdateIntervalMilliseconds < minimumServiceInterval
                 || ServiceUpdateIntervalMilliseconds > maximumServiceInterval)
                {
                    SetStatusMessage(nameof(LanguageResources.ServiceUpdateIntervalInvalid));

                    return false;
                }

                if (HardwareCategorySettings.Contains(item => !item.Polling.IsIntervalValid))
                {
                    SetStatusMessage(nameof(LanguageResources.HardwareCategoryUpdateIntervalInvalid));

                    return false;
                }
            }

            return ValidateCredentialSettings();
        }

        /// <summary>
        /// Checks the entered provider intervals and reports an out-of-range value.
        /// </summary>
        /// <returns>Whether all custom intervals are within the supported range.</returns>
        private bool ValidateProviderRediscoveryIntervals()
        {
            if (HardwareCategorySettings.Contains(item => item.Rediscovery is { IsIntervalValid: false }))
            {
                SetStatusMessage(nameof(LanguageResources.HardwareProviderRediscoveryIntervalInvalid));

                return false;
            }

            return true;
        }

        /// <summary>
        /// Validates credential identifiers, names and new token lengths.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when credential changes can be submitted; otherwise, <see langword="false"/>.
        /// </returns>
        private bool ValidateCredentialSettings()
        {
            if (!CanManageCredentials || !_serviceConfigurationLoaded)
            {
                return true;
            }

            var updates = ServiceCredentials.Select(item => item.CreateUpdate()).ToArray();

            if (updates.Any(item =>
                    string.IsNullOrWhiteSpace(item.ID)
                 || string.IsNullOrWhiteSpace(item.Name))
             || updates.Select(item => item.ID)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count() != updates.Length)
            {
                SetStatusMessage(nameof(LanguageResources.CredentialConfigurationInvalid));

                return false;
            }

            if (ServiceCredentials.Contains(item =>
                    item.IsNew && item.AuthenticationToken.Trim().Length < 32))
            {
                SetStatusMessage(nameof(LanguageResources.CredentialTokenInvalid));

                return false;
            }

            return true;
        }

        #endregion

        #region Events

        /// <summary>
        /// Requests closure with the saved profile, or with no profile when editing is canceled.
        /// </summary>
        public event EventHandler<HardwareMonitorConnectionProfile> CloseRequested;

        #endregion
    }
}
