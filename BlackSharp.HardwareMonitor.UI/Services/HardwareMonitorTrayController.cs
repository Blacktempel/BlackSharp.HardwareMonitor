// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using BlackSharp.Core.Logging;
using BlackSharp.Core.Network;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.UI.Avalonia.Services;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Owns one unprivileged tray icon in a desktop session.
    /// </summary>
    internal sealed class HardwareMonitorTrayController : IDisposable, IAsyncDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes the tray companion for a single service endpoint.
        /// </summary>
        /// <param name="desktop">The desktop application lifetime.</param>
        /// <param name="trayIcon">The tray icon owned by the Avalonia application.</param>
        /// <param name="options">The non-secret service location.</param>
        /// <param name="connection">The connection source for the service status and the authenticated client.</param>
        /// <param name="confirmation">The dialog service for service-control confirmations.</param>
        /// <param name="messages">The dialog service for startup and command errors.</param>
        /// <param name="timeProvider">The clock for service polling and reconnect delays, or <see langword="null"/> to use system time.</param>
        public HardwareMonitorTrayController(
            IClassicDesktopStyleApplicationLifetime desktop,
            TrayIcon trayIcon,
            HardwareMonitorTrayLaunchOptions options,
            HardwareMonitorTrayConnection connection = null,
            IConfirmationDialogService confirmation = null,
            IMessageDialogService messages = null,
            TimeProvider timeProvider = null)
        {
            _desktop      = desktop      ?? throw new ArgumentNullException(nameof(desktop));
            _trayIcon     = trayIcon     ?? throw new ArgumentNullException(nameof(trayIcon));
            _options      = options      ?? throw new ArgumentNullException(nameof(options));
            _connection   = connection   ?? new HardwareMonitorTrayConnection();
            _timeProvider = timeProvider ?? TimeProvider.System;
            _confirmation = confirmation ?? new AvaloniaConfirmationDialogService();
            _messages     = messages     ?? new AvaloniaMessageDialogService();

            var configurationDirectory = Path.GetDirectoryName(_options.ConfigurationPath);

            _logWriter = new Logger(Path.Combine(
                HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory),
                Client.TrayLogFileName),
                HardwareMonitorTrayLogLevelReader.Read(_options.ConfigurationPath));

            _statusItem   = new NativeMenuItem { IsEnabled = false };
            _openItem     = new NativeMenuItem { Header = "MOSAIC" };
            _settingsItem = new NativeMenuItem { Header = LanguageResources.SettingsHeader       , IsEnabled = false };
            _startItem    = new NativeMenuItem { Header = LanguageResources.StartServiceHeader   , IsEnabled = false };
            _restartItem  = new NativeMenuItem { Header = LanguageResources.RestartServiceHeader , IsEnabled = false };
            _stopItem     = new NativeMenuItem { Header = LanguageResources.ShutdownServiceHeader, IsEnabled = false };
            _exitItem     = new NativeMenuItem { Header = LanguageResources.SettingsCloseHeader };

            _openItem    .Click   += OnOpenClicked;
            _settingsItem.Command  = new AsyncRelayCommand(OpenSettingsAsync);
            _startItem   .Click   += OnStartClicked;
            _restartItem .Command  = new AsyncRelayCommand(RestartServiceAsync);
            _stopItem    .Command  = new AsyncRelayCommand(StopServiceAsync);
            _exitItem    .Click   += OnExitClicked;
            _trayIcon    .Clicked += OnOpenClicked;

            _trayIcon.Menu = new NativeMenu
            {
                _statusItem,
                new NativeMenuItemSeparator(),
                _openItem,
                _settingsItem,
                _startItem,
                _restartItem,
                _stopItem,
                new NativeMenuItemSeparator(),
                _exitItem,
            };
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the interval between service reachability probes.
        /// </summary>
        private static readonly TimeSpan s_probeInterval = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Defines the maximum duration of an individual reachability probe.
        /// </summary>
        private static readonly TimeSpan s_probeTimeout = TimeSpan.FromSeconds(3);

        /// <summary>
        /// Stores the desktop application lifetime.
        /// </summary>
        private readonly IClassicDesktopStyleApplicationLifetime _desktop;

        /// <summary>
        /// Stores the tray icon shown in the current user session.
        /// </summary>
        private readonly TrayIcon _trayIcon;

        /// <summary>
        /// Stores the service location supplied when the tray was launched.
        /// </summary>
        private readonly HardwareMonitorTrayLaunchOptions _options;

        /// <summary>
        /// Creates the service status stream and authenticated protocol clients.
        /// </summary>
        private readonly HardwareMonitorTrayConnection _connection;

        /// <summary>
        /// Supplies time for probe deadlines and reconnect delays.
        /// </summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Requests confirmation before sending restart and shutdown commands.
        /// </summary>
        private readonly IConfirmationDialogService _confirmation;

        /// <summary>
        /// Presents tray startup and command errors.
        /// </summary>
        private readonly IMessageDialogService _messages;

        /// <summary>
        /// Records tray lifecycle and failure diagnostics in the current user's log directory.
        /// </summary>
        private readonly Logger _logWriter;

        /// <summary>
        /// Cancels asynchronous probes when the tray process exits.
        /// </summary>
        private readonly CancellationTokenSource _cancellationTokenSource = new();

        /// <summary>
        /// Stores the read-only service status menu entry.
        /// </summary>
        private readonly NativeMenuItem _statusItem;

        /// <summary>
        /// Stores the menu entry that opens the main monitoring application.
        /// </summary>
        private readonly NativeMenuItem _openItem;

        /// <summary>
        /// Stores the permission-gated service settings menu entry.
        /// </summary>
        private readonly NativeMenuItem _settingsItem;

        /// <summary>
        /// Stores the action that starts a stopped local service.
        /// </summary>
        private readonly NativeMenuItem _startItem;

        /// <summary>
        /// Stores the permission-gated service restart menu entry.
        /// </summary>
        private readonly NativeMenuItem _restartItem;

        /// <summary>
        /// Stores the permission-gated service shutdown menu entry.
        /// </summary>
        private readonly NativeMenuItem _stopItem;

        /// <summary>
        /// Stores the menu entry for exiting the tray process.
        /// </summary>
        private readonly NativeMenuItem _exitItem;

        /// <summary>
        /// Stores the authenticated service connection for the configuration owner, if available.
        /// </summary>
        private IConfigurableHardwareMonitorClient _administrationClient;

        /// <summary>
        /// Stores authorized connection settings resolved from the current user's protected profile.
        /// </summary>
        private HardwareMonitorConnectionOptions _authorizedConnectionOptions;

        /// <summary>
        /// Stores the last permissions confirmed by the service.
        /// </summary>
        private HardwareMonitorPermissions _permissions;

        /// <summary>
        /// Stores the last influence policy confirmed by the service.
        /// </summary>
        private HardwareMonitorServiceInfluencePolicy _influencePolicy;

        /// <summary>
        /// Stores the currently published local service port.
        /// </summary>
        private int _port;

        /// <summary>
        /// Stores the settings window opened from the tray.
        /// </summary>
        private ConnectionWindow _settingsWindow;

        /// <summary>
        /// Stores the session used by the shared service-settings window.
        /// </summary>
        private HardwareMonitorSessionViewModel _settingsSession;

        /// <summary>
        /// Stores the asynchronous service-monitor loop.
        /// </summary>
        private Task _monitorTask;

        /// <summary>
        /// Maintains a local status connection for service shutdown notifications.
        /// </summary>
        private Task _notificationTask;

        /// <summary>
        /// Signals the completion of monitor shutdown and resource disposal.
        /// </summary>
        private readonly TaskCompletionSource _monitoringShutdown = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Stores the user language currently applied to the tray resources.
        /// </summary>
        private string _language;

        /// <summary>
        /// Remembers whether the reachability probe has produced a result for the status menu entry.
        /// </summary>
        private bool _hasProbeResult;

        /// <summary>
        /// Remembers the latest service reachability result when menu text is retranslated.
        /// </summary>
        private bool _lastProbeReachable;

        /// <summary>
        /// Stores whether this controller was disposed.
        /// </summary>
        private volatile bool _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Displays the tray icon. Starts periodic service reachability and authorization checks.
        /// </summary>
        public void Start()
        {
            _port = _options.Port;

            var settings = LoadUserSettings();

            if (!settings.EnableTrayIcon)
            {
                // Settings may change after the preflight check; let Avalonia enter its loop before shutting down.
                _trayIcon.Dispatcher.Post(ShutdownTray);

                return;
            }

            ApplyUserLanguage(settings.Language);

            _statusItem.Header  = LanguageResources.InitializingHardwareMonitor;
            _trayIcon.IsVisible = true;

            _logWriter.Log(LogLevel.Info, "Tray startup", "The tray companion started.");

            _monitorTask      = MonitorAsync(_cancellationTokenSource.Token);
            _notificationTask = MonitorServiceNotificationsAsync(_cancellationTokenSource.Token);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                _logWriter.Log(LogLevel.Info, "Tray shutdown", "The tray companion stopped.");

                _cancellationTokenSource.Cancel();
                _trayIcon.IsVisible = false;

                _trayIcon    .Clicked -= OnOpenClicked;
                _openItem    .Click   -= OnOpenClicked;
                _settingsItem.Command  = null;
                _startItem   .Click   -= OnStartClicked;
                _restartItem .Command  = null;
                _stopItem    .Command  = null;
                _exitItem    .Click   -= OnExitClicked;

                _settingsWindow?.Close();

                _settingsSession?.Dispose();
            }
            finally
            {
                _ = StopMonitoringAsync();
            }
        }

        /// <summary>
        /// Disposes the tray controller and awaits the service-monitoring tasks.
        /// </summary>
        /// <returns>A task that completes when both monitoring tasks have finished.</returns>
        public ValueTask DisposeAsync()
        {
            Dispose();

            return new ValueTask(_monitoringShutdown.Task);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Reloads tray preferences, probes the local endpoint, and updates the menu.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the current probe.</param>
        /// <returns>Whether monitoring should continue.</returns>
        internal async Task<bool> RefreshServiceStatusAsync(CancellationToken cancellationToken)
        {
            _logWriter.LogLevel = HardwareMonitorTrayLogLevelReader.Read(_options.ConfigurationPath);

            var settings = LoadUserSettings();

            if (!settings.EnableTrayIcon)
            {
                _trayIcon.Dispatcher.Post(ShutdownTray);

                return false;
            }

            _trayIcon.Dispatcher.Post(() => ApplyUserLanguage(settings.Language));

            var port = TryReadServicePort() ?? _options.Port;

            // Discard the authenticated client when the local endpoint changes.
            if (_port != port)
            {
                _port = port;

                _administrationClient?.Dispose();

                _administrationClient        = null;
                _authorizedConnectionOptions = null;
                _permissions                 = HardwareMonitorPermissions.None;
                _influencePolicy             = HardwareMonitorServiceInfluencePolicy.None;
            }

            var reachable = await IsServiceReachableAsync(cancellationToken).ConfigureAwait(false);

            if (reachable)
            {
                await RefreshPermissionsAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                _permissions     = HardwareMonitorPermissions.None;
                _influencePolicy = HardwareMonitorServiceInfluencePolicy.None;
            }

            _trayIcon.Dispatcher.Post(() => UpdateMenu(reachable));

            return true;
        }

        #endregion

        #region Private

        /// <summary>
        /// Awaits both monitor tasks and releases the client and cancellation source.
        /// </summary>
        /// <returns>A task that completes after monitoring resources are released.</returns>
        private async Task StopMonitoringAsync()
        {
            try
            {
                try
                {
                    await Task.WhenAll(
                        _monitorTask ?? Task.CompletedTask,
                        _notificationTask ?? Task.CompletedTask).ConfigureAwait(false);
                }
                finally
                {
                    try
                    {
                        _administrationClient?.Dispose();
                    }
                    finally
                    {
                        _cancellationTokenSource.Dispose();
                    }
                }

                _monitoringShutdown.SetResult();
            }
            catch (Exception exception)
            {
                _monitoringShutdown.SetException(exception);
            }
        }

        /// <summary>
        /// Loads the current user's tray preferences from local settings.
        /// </summary>
        /// <returns>The saved preferences, or defaults before MOSAIC has been opened.</returns>
        private HardwareMonitorSettings LoadUserSettings()
        {
            var configurationDirectory = Path.GetDirectoryName(_options.ConfigurationPath);
            var settingsPath           = HardwareMonitorConfigurationPaths.GetSettingsPath(configurationDirectory);

            return new HardwareMonitorSettingsFileStore(settingsPath).TryLoad() ?? new HardwareMonitorSettings();
        }

        /// <summary>
        /// Reads and validates the service port from the JSON settings.
        /// </summary>
        /// <returns>The configured port, or <see langword="null"/> when unavailable or invalid.</returns>
        private int? TryReadServicePort()
        {
            try
            {
                if (!File.Exists(_options.ConfigurationPath))
                {
                    return null;
                }

                using var document = JsonDocument.Parse(File.ReadAllText(_options.ConfigurationPath));
                var root           = document.RootElement;
                var port           = root.GetProperty(nameof(HardwareMonitorServiceOptions.Port)).GetInt32();

                return PortValidation.IsValid(port) ? port : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                  or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                return null;
            }
        }

        /// <summary>
        /// Connects to the IPC status channel and handles the service's stop notification.
        /// </summary>
        /// <param name="cancellationToken">A token that signals tray shutdown.</param>
        /// <returns>A task that represents IPC notification monitoring.</returns>
        private async Task MonitorServiceNotificationsAsync(CancellationToken cancellationToken)
        {
            // Open the tray status channel, read the service notification and retry interrupted connections.
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    using var deadline = new CancellationTokenSource(s_probeTimeout, _timeProvider);
                    using var timeout  = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

                    using var stream = await _connection.ConnectStatusAsync(_port, timeout.Token).ConfigureAwait(false);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream,
                        new TrayHelloProtocolMessage(),
                        timeout.Token).ConfigureAwait(false);

                    var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeout.Token).ConfigureAwait(false);

                    if (response.Kind == HardwareMonitorProtocolMessageKind.TrayReady)
                    {
                        var notification = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

                        if (notification.Kind == HardwareMonitorProtocolMessageKind.ServiceStopping)
                        {
                            _logWriter.Log(LogLevel.Info, "Tray monitoring", "The service announced its shutdown.");

                            var settings = LoadUserSettings();

                            if (settings.CloseTrayOnServiceShutdown)
                            {
                                _trayIcon.Dispatcher.Post(ShutdownTray);
                                return;
                            }

                            _trayIcon.Dispatcher.Post(() => UpdateMenu(false));
                        }
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException
                    or System.Security.Authentication.AuthenticationException or InvalidDataException
                    or UnauthorizedAccessException or TimeoutException)
                {
                    _trayIcon.Dispatcher.Post(() => UpdateMenu(false));
                }

                try
                {
                    await Task.Delay(s_probeInterval, _timeProvider, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Shuts down the desktop lifetime if the tray is still active.
        /// </summary>
        private void ShutdownTray()
        {
            if (!_disposed)
            {
                _desktop.Shutdown();
            }
        }

        /// <summary>
        /// Applies the MOSAIC user's language to the tray menu on the UI thread.
        /// </summary>
        /// <param name="language">The user's language.</param>
        private void ApplyUserLanguage(string language)
        {
            if (_disposed)
            {
                return;
            }

            var normalizedLanguage = Culture.Normalize(language);

            if (string.Equals(_language, normalizedLanguage, StringComparison.Ordinal))
            {
                return;
            }

            _language = normalizedLanguage;

            Culture.SetCurrent(normalizedLanguage);

            _settingsItem.Header = LanguageResources.SettingsHeader;
            _startItem   .Header = LanguageResources.StartServiceHeader;
            _restartItem .Header = LanguageResources.RestartServiceHeader;
            _stopItem    .Header = LanguageResources.ShutdownServiceHeader;
            _exitItem    .Header = LanguageResources.SettingsCloseHeader;

            if (_hasProbeResult)
            {
                UpdateMenu(_lastProbeReachable);
            }
            else
            {
                _statusItem.Header = LanguageResources.InitializingHardwareMonitor;
            }
        }

        /// <summary>
        /// Checks local service reachability using the caller's authorized session.
        /// </summary>
        /// <param name="cancellationToken">A token that signals shutdown.</param>
        /// <returns>A task that ends when the service or tray exits.</returns>
        private async Task MonitorAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var timer = new PeriodicTimer(s_probeInterval, _timeProvider);

                // Refresh tray preferences and probe the service on each timer tick.
                do
                {
                    if (!await RefreshServiceStatusAsync(cancellationToken).ConfigureAwait(false))
                    {
                        return;
                    }
                }
                while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logWriter.Log(LogLevel.Error, "Tray monitoring", "The tray monitor failed.", ex);
                _trayIcon.Dispatcher.Post(() => UpdateMenu(false));
            }
        }

        /// <summary>
        /// Checks the local service's status handshake.
        /// </summary>
        /// <param name="cancellationToken">A token that signals shutdown.</param>
        /// <returns>Whether the local service accepted the read-only status handshake.</returns>
        private async Task<bool> IsServiceReachableAsync(CancellationToken cancellationToken)
        {
            using var deadline = new CancellationTokenSource(s_probeTimeout, _timeProvider);
            using var timeout  = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

            try
            {
                using var stream = await _connection.ConnectStatusAsync(_port, timeout.Token).ConfigureAwait(false);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream,
                    new TrayHelloProtocolMessage(),
                    timeout.Token).ConfigureAwait(false);

                var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeout.Token).ConfigureAwait(false);

                return response.Kind == HardwareMonitorProtocolMessageKind.TrayReady;
            }
            catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException
                                  or System.Security.Authentication.AuthenticationException or InvalidDataException
                                  or UnauthorizedAccessException or TimeoutException)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return false;
            }
        }

        /// <summary>
        /// Probes the service. Updates the cached permissions and influence policy.
        /// </summary>
        /// <param name="cancellationToken">A token that signals shutdown.</param>
        /// <returns>A task that represents the permission refresh.</returns>
        private async Task RefreshPermissionsAsync(CancellationToken cancellationToken)
        {
            if (_administrationClient == null || _authorizedConnectionOptions?.Port != _port)
            {
                _administrationClient?.Dispose();

                _authorizedConnectionOptions = CreateConnectionOptions();
                _administrationClient = _connection.CreateClient(_authorizedConnectionOptions);
            }

            try
            {
                if (_administrationClient is IHardwareMonitorLatencyClient latency)
                {
                    await latency.MeasureRoundTripDurationAsync(cancellationToken).ConfigureAwait(false);
                }

                var capabilities = (_administrationClient as IHardwareMonitorCapabilitiesClient)?.Capabilities;

                _permissions     = capabilities?.Permissions     ?? HardwareMonitorPermissions.None;
                _influencePolicy = capabilities?.InfluencePolicy ?? HardwareMonitorServiceInfluencePolicy.None;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                _administrationClient.Dispose();
                _administrationClient = null;

                _permissions     = HardwareMonitorPermissions.None;
                _influencePolicy = HardwareMonitorServiceInfluencePolicy.None;
            }
        }

        /// <summary>
        /// Creates IPC options for the current service port.
        /// </summary>
        /// <returns>Local connection options.</returns>
        private HardwareMonitorConnectionOptions CreateConnectionOptions()
        {
            return new HardwareMonitorConnectionOptions
            {
                Host                = IPAddress.Loopback.ToString(),
                Port                = _port,
                UseLocalTransport   = true,
            };
        }

        /// <summary>
        /// Updates menu availability from effective permissions returned by the service.
        /// </summary>
        /// <param name="reachable">Whether the service accepted the latest reachability probe.</param>
        private void UpdateMenu(bool reachable)
        {
            if (_disposed)
            {
                return;
            }

            _hasProbeResult     = true;
            _lastProbeReachable = reachable;

            var permissions = reachable ? _permissions : HardwareMonitorPermissions.None;
            var influence   = reachable ? _influencePolicy : HardwareMonitorServiceInfluencePolicy.None;

            _statusItem.Header       = reachable
                ? LanguageResources.TrayServiceOnlineHeader
                : LanguageResources.TrayServiceOfflineHeader;

            _startItem.IsEnabled = !reachable;

            _settingsItem.IsEnabled = (permissions & HardwareMonitorPermissions.ManageServiceConfiguration) != 0
                                   && (influence & HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration) != 0;

            _restartItem.IsEnabled  = (permissions & HardwareMonitorPermissions.RestartService) != 0
                                   && (influence & HardwareMonitorServiceInfluencePolicy.Restart) != 0;

            _stopItem.IsEnabled     = (permissions & HardwareMonitorPermissions.ShutdownService) != 0
                                   && (influence & HardwareMonitorServiceInfluencePolicy.Shutdown) != 0;
        }

        /// <summary>
        /// Opens the main monitoring application in the same unprivileged desktop session.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The event data.</param>
        private void OnOpenClicked(object sender, EventArgs e)
        {
            var executableName = PlatformOperatingSystem.IsWindows() ? "MOSAIC.exe" : "MOSAIC";
            var executablePath = Path.Combine(AppContext.BaseDirectory, executableName);

            if (File.Exists(executablePath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(executablePath) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    _logWriter.Log(LogLevel.Error, "Open MOSAIC", "The monitoring application could not be opened.", ex);

                    _messages.ShowError("MOSAIC", ex.Message);
                }
            }
        }

        /// <summary>
        /// Starts a stopped local service after obtaining operating-system authorization.
        /// </summary>
        /// <param name="sender">The menu item that raised the event.</param>
        /// <param name="e">The event data.</param>
        private void OnStartClicked(object sender, EventArgs e)
        {
            if (!_startItem.IsEnabled)
            {
                return;
            }

            try
            {
                HardwareMonitorTrayServiceStarter.Start(_options.ConfigurationPath);
            }
            catch (Exception ex)
            {
                _logWriter.Log(LogLevel.Error, "Service startup", "The local service could not be started from the tray.", ex);

                _messages.ShowError(
                    LanguageResources.StartServiceHeader,
                    HardwareMonitorTranslation.ServiceControlFailed(ex.GetBaseException().Message));
            }
        }

        /// <summary>
        /// Opens the shared service-settings editor.
        /// </summary>
        /// <returns>A task that completes when the connection has been checked.</returns>
        private async Task OpenSettingsAsync()
        {
            var connectionOptions = _authorizedConnectionOptions?.Clone();

            if (!_settingsItem.IsEnabled || _settingsWindow != null || connectionOptions == null)
            {
                return;
            }

            HardwareMonitorSessionViewModel    session = null;
            IConfigurableHardwareMonitorClient client  = null;

            try
            {
                client = _connection.CreateClient(connectionOptions);

                var profile = new HardwareMonitorConnectionProfile
                {
                    Name              = "MOSAIC",
                    ConnectionOptions = connectionOptions.Clone(),
                };

                session = new HardwareMonitorSessionViewModel(
                    profile,
                    client,
                    new HardwareMonitorSettings(),
                    HardwareMonitorSessionKind.Live,
                    new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                    new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

                await session.StartAsync();

                if (!session.CanManageServiceConfiguration)
                {
                    session.Dispose();

                    return;
                }

                _settingsSession = session;

                _settingsWindow = new ConnectionWindow(
                    profile,
                    false,
                    session,
                    serviceOnly: true);

                _settingsWindow.Closed += OnSettingsWindowClosed;
                _settingsWindow.Show();
            }
            catch (Exception ex)
            {
                session?.Dispose();

                if (session == null)
                {
                    client?.Dispose();
                }

                _logWriter.Log(LogLevel.Error, "Tray service settings", "The service settings window could not be opened.", ex);

                _messages.ShowError(
                    LanguageResources.SettingsHeader,
                    ex.GetBaseException().Message);
            }
        }

        /// <summary>
        /// Releases the temporary service-settings session when its window closes.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The event data.</param>
        private void OnSettingsWindowClosed(object sender, EventArgs e)
        {
            _settingsWindow.Closed -= OnSettingsWindowClosed;
            _settingsWindow = null;

            _settingsSession?.Dispose();
            _settingsSession = null;
        }

        /// <summary>
        /// Sends an authorized restart request to the local service.
        /// </summary>
        /// <returns>A task representing the restart request.</returns>
        private async Task RestartServiceAsync()
        {
            var connectionOptions = _authorizedConnectionOptions?.Clone();

            if (!_restartItem.IsEnabled || connectionOptions == null)
            {
                return;
            }

            if (!_confirmation.Confirm(
                    LanguageResources.RestartServiceHeader,
                    string.Format(LanguageResources.RestartServiceConfirmationFormat, "MOSAIC")))
            {
                return;
            }

            try
            {
                using var client = _connection.CreateClient(connectionOptions);

                if (client is not IHardwareMonitorAdministrationClient administration)
                {
                    return;
                }

                var result = await administration.RestartServiceAsync(_cancellationTokenSource.Token);

                if (!result.IsSuccess)
                {
                    _messages.ShowError(
                        LanguageResources.RestartServiceHeader,
                        HardwareMonitorTranslation.ServiceControlFailed(result.Message));
                }
            }
            catch (Exception ex)
            {
                UpdateMenu(false);

                _logWriter.Log(LogLevel.Error, "Service restart", "The restart request failed.", ex);

                _messages.ShowError(
                    LanguageResources.RestartServiceHeader,
                    HardwareMonitorTranslation.ServiceControlFailed(ex.Message));
            }
        }

        /// <summary>
        /// Sends an authorized shutdown request to the local service.
        /// </summary>
        /// <returns>A task representing the shutdown request.</returns>
        private async Task StopServiceAsync()
        {
            var connectionOptions = _authorizedConnectionOptions?.Clone();

            if (!_stopItem.IsEnabled || connectionOptions == null)
            {
                return;
            }

            if (!_confirmation.Confirm(
                    LanguageResources.ShutdownServiceHeader,
                    string.Format(LanguageResources.ShutdownServiceConfirmationFormat, "MOSAIC")))
            {
                return;
            }

            try
            {
                using var client = _connection.CreateClient(connectionOptions);

                if (client is not IHardwareMonitorAdministrationClient administration)
                {
                    return;
                }

                var result = await administration.ShutdownServiceAsync(_cancellationTokenSource.Token);

                if (!result.IsSuccess)
                {
                    _messages.ShowError(
                        LanguageResources.ShutdownServiceHeader,
                        HardwareMonitorTranslation.ServiceControlFailed(result.Message));

                    return;
                }

                UpdateMenu(false);
            }
            catch (Exception ex)
            {
                UpdateMenu(false);

                _logWriter.Log(LogLevel.Error, "Service shutdown", "The shutdown request failed.", ex);

                _messages.ShowError(
                    LanguageResources.ShutdownServiceHeader,
                    HardwareMonitorTranslation.ServiceControlFailed(ex.Message));
            }
        }

        /// <summary>
        /// Closes the tray companion and leaves the service running.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The event data.</param>
        private void OnExitClicked(object sender, EventArgs e)
        {
            _desktop.Shutdown();
        }

        #endregion
    }
}
