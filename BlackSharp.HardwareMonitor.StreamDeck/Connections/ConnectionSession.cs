// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Security.Windows;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Diagnostics.CodeAnalysis;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Maintains one shared resilient service subscription for all actions using a profile.
    /// </summary>
    internal sealed class ConnectionSession : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionSession"/> class.
        /// </summary>
        /// <param name="profile">The connection profile.</param>
        /// <param name="logger">The plugin logger.</param>
        /// <param name="clientFactory">The factory for the worker's client.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="clientFactory"/> is <see langword="null"/>.</exception>
        internal ConnectionSession(
            ConnectionProfile profile,
            PluginLogger logger,
            IConnectionClientFactory clientFactory)
        {
            _profile       = profile.Clone();
            _logger        = logger;
            _clientFactory = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Synchronizes worker startup and disposal.
        /// </summary>
        readonly object _synchronizationRoot = new();

        readonly ConnectionProfile _profile;

        /// <summary>
        /// Records connection diagnostics through the plugin logger.
        /// </summary>
        readonly PluginLogger _logger;

        /// <summary>
        /// Stores the factory that creates each client from the profile's connection and subscription settings.
        /// </summary>
        private readonly IConnectionClientFactory _clientFactory;

        /// <summary>
        /// Stops the resilient connection worker.
        /// </summary>
        readonly CancellationTokenSource _cancellationTokenSource = new();

        ConnectionSnapshot _current = ConnectionSnapshot.Empty;

        /// <summary>
        /// Stores the single background worker task after startup.
        /// </summary>
        Task _worker;

        /// <summary>
        /// Tracks whether network work has been stopped permanently.
        /// </summary>
        bool _disposed;

        #endregion

        #region Properties

        /// <summary>
        /// Gets a detached copy of the associated connection profile.
        /// </summary>
        internal ConnectionProfile Profile => _profile.Clone();

        /// <summary>
        /// Gets the latest atomically published connection snapshot.
        /// </summary>
        internal ConnectionSnapshot Current => Volatile.Read(ref _current);

        #endregion

        #region Public

        /// <summary>
        /// Stops the worker and releases its network resources.
        /// </summary>
        public void Dispose()
        {
            lock (_synchronizationRoot)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _cancellationTokenSource.Cancel();
            }

            _cancellationTokenSource.Dispose();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Starts the connection worker once.
        /// </summary>
        internal void Start()
        {
            lock (_synchronizationRoot)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                var cancellationToken = _cancellationTokenSource.Token;

                _worker ??= Task.Run(() => RunAsync(cancellationToken));
            }
        }

        /// <summary>
        /// Publishes a new immutable connection snapshot.
        /// </summary>
        /// <param name="state">The connection state.</param>
        /// <param name="hardware">The hardware snapshot.</param>
        /// <param name="errorMessage">The sanitized failure message.</param>
        /// <param name="warningRules">The service warning rule definitions.</param>
        /// <param name="activeWarningRuleIDs">The active service warning rule identifiers.</param>
        internal void Publish(
            ConnectionState state,
            HardwareMonitorSnapshot hardware,
            string errorMessage,
            IReadOnlyList<SensorWarningRule> warningRules = null,
            IReadOnlyList<string> activeWarningRuleIDs = null)
        {
            var snapshot = new ConnectionSnapshot
            {
                State                      = state,
                Hardware                   = hardware ?? HardwareMonitorSnapshot.Empty,
                SensorWarningRules         = warningRules?.Select(rule => rule.Clone()).ToArray() ?? Array.Empty<SensorWarningRule>(),
                ActiveSensorWarningRuleIDs = activeWarningRuleIDs?.ToArray() ?? Array.Empty<string>(),
                ErrorMessage               = errorMessage ?? string.Empty,
                TimestampUtc               = DateTime.UtcNow,
            };

            Volatile.Write(ref _current, snapshot);

            SnapshotChanged?.Invoke(this, new ConnectionSnapshotEventArgs(_profile.ID, snapshot));
        }

        /// <summary>
        /// Removes line breaks and limits network failure text before display or logging.
        /// </summary>
        /// <param name="message">The source message.</param>
        /// <returns>The sanitized message.</returns>
        internal static string SanitizeError(string message)
        {
            var value = (message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();

            return value.Length <= 240 ? value : value[..240];
        }

        /// <summary>
        /// Compares two active warning identifier collections as sets.
        /// </summary>
        /// <param name="currentIDs">The published identifiers.</param>
        /// <param name="receivedIDs">The latest identifiers.</param>
        /// <returns><see langword="true"/> when both collections contain the same identifiers.</returns>
        internal static bool HaveSameActiveRuleIDs(IReadOnlyList<string> currentIDs, IReadOnlyList<string> receivedIDs)
        {
            if (currentIDs.Count != receivedIDs.Count)
            {
                return false;
            }

            return currentIDs.Count == 0
                || new HashSet<string>(currentIDs, StringComparer.OrdinalIgnoreCase).SetEquals(receivedIDs);
        }

        /// <summary>
        /// Checks whether active rule identifiers are absent from the cached definitions.
        /// </summary>
        /// <param name="activeIDs">The active identifiers received from the service.</param>
        /// <param name="rules">The cached service rule definitions.</param>
        /// <returns><see langword="true"/> when at least one active identifier has no definition.</returns>
        internal static bool HasUnknownActiveRuleIDs(IReadOnlyList<string> activeIDs, IReadOnlyList<SensorWarningRule> rules)
        {
            // Look up each active identifier in the cached rule definitions.
            foreach (var activeID in activeIDs)
            {
                if (!rules.Any(rule => string.Equals(rule.ID, activeID, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a client using the profile's connection settings and the plugin subscription settings.
        /// </summary>
        /// <returns>The client configured from the profile and plugin subscription settings.</returns>
        private IHardwareMonitorSensorWarningClient CreateClient()
        {
            var token = _profile.IsLocal
                ? string.Empty
                : WindowsDataProtector.Unprotect(_profile.ProtectedAuthenticationToken);

            var connectionOptions = new HardwareMonitorConnectionOptions
            {
                Host                            = _profile.Host,
                Port                            = _profile.Port,
                AuthenticationToken             = token,
                UseLocalTransport               = _profile.IsLocal,
                UseTLS                          = _profile.UseTLS,
                AllowUntrustedServerCertificate = _profile.AllowUntrustedServerCertificate,
                MaximumConnectionAttempts       = 1,
            };

            var subscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = HardwareMonitorUpdateMode.Delta,
                UpdateInterval       = StreamDeckPluginConstants.ServiceUpdateInterval,
                RediscoveryInterval  = TimeSpan.FromSeconds(5),
                IncludeHiddenSensors = true,
            };

            return _clientFactory.Create(connectionOptions, subscriptionOptions);
        }

        /// <summary>
        /// Connects, receives snapshots and retries transient failures until stopped.
        /// </summary>
        /// <param name="cancellationToken">A token that stops the worker.</param>
        /// <returns>A task representing the worker lifetime.</returns>
        [ExcludeFromCodeCoverage]
        private async Task RunAsync(CancellationToken cancellationToken)
        {
            var retryDelay = TimeSpan.FromSeconds(1);

            // Create and monitor a service client for each connection attempt.
            while (!cancellationToken.IsCancellationRequested)
            {
                Publish(ConnectionState.Connecting, HardwareMonitorSnapshot.Empty, string.Empty);

                try
                {
                    using var client = CreateClient();
                    long revision = -1L;

                    IReadOnlyList<SensorWarningRule> warningRules = Array.Empty<SensorWarningRule>();
                    var nextWarningRuleRefreshUtc = DateTime.MinValue;

                    // Receive hardware updates and the active warning state for this service connection.
                    while (!cancellationToken.IsCancellationRequested)
                    {
                        var snapshot = revision < 0
                            ? await client.DiscoverHardwareAsync(cancellationToken).ConfigureAwait(false)
                            : await client.RefreshHardwareAsync(cancellationToken).ConfigureAwait(false);

                        var activeWarningRuleIDs    = client .ActiveSensorWarningRuleIDs;
                        var publishedWarningRuleIDs = Current.ActiveSensorWarningRuleIDs;

                        var warningStateChanged = !HaveSameActiveRuleIDs(publishedWarningRuleIDs, activeWarningRuleIDs);

                        var refreshWarningRules = DateTime.UtcNow >= nextWarningRuleRefreshUtc
                            || (warningStateChanged && HasUnknownActiveRuleIDs(activeWarningRuleIDs, warningRules));

                        if (refreshWarningRules)
                        {
                            warningRules = await client.GetSensorWarningRulesAsync(cancellationToken).ConfigureAwait(false);
                            activeWarningRuleIDs = client.ActiveSensorWarningRuleIDs;

                            warningStateChanged = !HaveSameActiveRuleIDs(publishedWarningRuleIDs, activeWarningRuleIDs);
                            nextWarningRuleRefreshUtc = DateTime.UtcNow + StreamDeckPluginConstants.SensorWarningRuleRefreshInterval;
                        }

                        if (snapshot.SnapshotRevision != revision || warningStateChanged || refreshWarningRules)
                        {
                            revision = snapshot.SnapshotRevision;
                            retryDelay = TimeSpan.FromSeconds(1);

                            Publish(ConnectionState.Connected, snapshot, string.Empty, warningRules, activeWarningRuleIDs);
                        }

                        await Task.Delay(StreamDeckPluginConstants.ConnectionPollInterval, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    var message = SanitizeError(ex.Message);
                    _logger.Warning($"Connection profile '{_profile.Name}' failed: {message}");
                    Publish(ConnectionState.Error, HardwareMonitorSnapshot.Empty, message);

                    try
                    {
                        await Task.Delay(retryDelay, cancellationToken).ConfigureAwait(false);
                        retryDelay = TimeSpan.FromSeconds(Math.Min(retryDelay.TotalSeconds * 2, 15));
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }

            Publish(ConnectionState.Disconnected, HardwareMonitorSnapshot.Empty, string.Empty);
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when connection status or hardware data changes.
        /// </summary>
        internal event EventHandler<ConnectionSnapshotEventArgs> SnapshotChanged;

        #endregion
    }
}
