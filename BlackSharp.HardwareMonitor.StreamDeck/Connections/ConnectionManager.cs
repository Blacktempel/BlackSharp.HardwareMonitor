// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Network;
using BlackSharp.Core.Security.Windows;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Coordinates persisted profiles and one shared live session per active profile.
    /// </summary>
    internal sealed class ConnectionManager : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionManager"/> class.
        /// </summary>
        /// <param name="store">The profile configuration store.</param>
        /// <param name="logger">The plugin logger.</param>
        /// <param name="clientFactory">The client factory supplied to each connection session.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="clientFactory"/> is <see langword="null"/>.</exception>
        internal ConnectionManager(
            PluginConfigurationStore store,
            PluginLogger logger,
            IConnectionClientFactory clientFactory)
        {
            _store          = store;
            _logger         = logger;
            _clientFactory  = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
            _configuration  = store.Load();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Synchronizes profile configuration and active session ownership.
        /// </summary>
        readonly object _synchronizationRoot = new();

        /// <summary>
        /// Stores one active shared session per profile identifier.
        /// </summary>
        readonly Dictionary<string, ConnectionSession> _sessions = new(StringComparer.Ordinal);

        /// <summary>
        /// Persists profile configuration outside distributed plugin files.
        /// </summary>
        readonly PluginConfigurationStore _store;

        /// <summary>
        /// Records session management diagnostics.
        /// </summary>
        readonly PluginLogger _logger;

        /// <summary>
        /// Stores the factory for clients created by the managed sessions.
        /// </summary>
        private readonly IConnectionClientFactory _clientFactory;

        /// <summary>
        /// Stores the normalized mutable configuration under the manager lock.
        /// </summary>
        PluginConfiguration _configuration;

        /// <summary>
        /// Tracks whether all sessions have been permanently stopped.
        /// </summary>
        bool _disposed;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the selected global language setting.
        /// </summary>
        internal string Language
        {
            get
            {
                lock (_synchronizationRoot)
                {
                    return _configuration.Language;
                }
            }
        }

        #endregion

        #region Public

        /// <summary>
        /// Stops all active profile sessions.
        /// </summary>
        public void Dispose()
        {
            ConnectionSession[] sessions;

            lock (_synchronizationRoot)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                sessions  = _sessions.Values.ToArray();
                _sessions.Clear();
            }

            foreach (var session in sessions)
            {
                session.Dispose();
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Returns detached copies of all configured profiles.
        /// </summary>
        /// <returns>The configured profile list.</returns>
        internal IReadOnlyList<ConnectionProfile> GetProfiles()
        {
            lock (_synchronizationRoot)
            {
                return _configuration.Profiles.Select(profile => profile.Clone()).ToArray();
            }
        }

        /// <summary>
        /// Gets or starts the shared session for a profile.
        /// </summary>
        /// <param name="profileID">The profile identifier.</param>
        /// <returns>The shared session, or <see langword="null"/> when the profile does not exist.</returns>
        internal ConnectionSession GetSession(string profileID)
        {
            lock (_synchronizationRoot)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                var profile = _configuration.Profiles.FirstOrDefault(item =>
                    string.Equals(item.ID, profileID, StringComparison.Ordinal));

                if (profile == null)
                {
                    return null;
                }

                if (!_sessions.TryGetValue(profile.ID, out var session))
                {
                    session = new ConnectionSession(profile, _logger, _clientFactory);

                    session.SnapshotChanged += OnSessionSnapshotChanged;

                    _sessions.Add(profile.ID, session);

                    session.Start();
                }

                return session;
            }
        }

        /// <summary>
        /// Gets the latest snapshot from an active profile session.
        /// </summary>
        /// <param name="profileID">The profile identifier.</param>
        /// <returns>The current snapshot, or a disconnected snapshot for an inactive profile.</returns>
        internal ConnectionSnapshot GetCurrent(string profileID)
        {
            lock (_synchronizationRoot)
            {
                return _sessions.TryGetValue(profileID, out var session)
                    ? session.Current
                    : ConnectionSnapshot.Empty;
            }
        }

        /// <summary>
        /// Creates or updates a remote connection profile and protects its token.
        /// </summary>
        /// <param name="profile">The sanitized public profile values.</param>
        /// <param name="authenticationToken">A new plaintext token, or an empty string to retain the existing token.</param>
        /// <returns>The saved profile identifier.</returns>
        internal string SaveRemoteProfile(ConnectionProfile profile, string authenticationToken)
        {
            ArgumentNullException.ThrowIfNull(profile);

            if (profile.IsLocal)
            {
                throw new InvalidOperationException("The built-in local profile cannot be replaced.");
            }

            if (string.IsNullOrWhiteSpace(profile.Host) || !PortValidation.IsValid(profile.Port))
            {
                throw new ArgumentException("A valid host and port are required.", nameof(profile));
            }

            lock (_synchronizationRoot)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                var existing = _configuration.Profiles.FirstOrDefault(item =>
                    string.Equals(item.ID, profile.ID, StringComparison.Ordinal));

                profile.ID      = existing?.ID ?? Guid.NewGuid().ToString("N");
                profile.Name    = string.IsNullOrWhiteSpace(profile.Name) ? profile.Host.Trim() : profile.Name.Trim();
                profile.Host    = profile.Host.Trim();
                profile.IsLocal = false;

                profile.ProtectedAuthenticationToken = string.IsNullOrWhiteSpace(authenticationToken)
                    ? existing?.ProtectedAuthenticationToken ?? string.Empty
                    : WindowsDataProtector.Protect(authenticationToken.Trim());

                if (existing == null)
                {
                    _configuration.Profiles.Add(profile.Clone());
                }
                else
                {
                    var index = _configuration.Profiles.IndexOf(existing);

                    _configuration.Profiles[index] = profile.Clone();

                    RemoveSession(existing.ID);
                }

                _store.Save(_configuration);

                return profile.ID;
            }
        }

        /// <summary>
        /// Deletes a remote profile and stops its active session.
        /// </summary>
        /// <param name="profileID">The profile identifier.</param>
        /// <returns><see langword="true"/> when a profile was deleted.</returns>
        internal bool DeleteRemoteProfile(string profileID)
        {
            lock (_synchronizationRoot)
            {
                var profile = _configuration.Profiles.FirstOrDefault(item =>
                    !item.IsLocal && string.Equals(item.ID, profileID, StringComparison.Ordinal));

                if (profile == null)
                {
                    return false;
                }

                _configuration.Profiles.Remove(profile);

                RemoveSession(profile.ID);

                _store.Save(_configuration);

                return true;
            }
        }

        /// <summary>
        /// Updates the global language preference.
        /// </summary>
        /// <param name="language">A supported culture name, or <c>auto</c>.</param>
        internal void SetLanguage(string language)
        {
            lock (_synchronizationRoot)
            {
                _configuration.Language = string.IsNullOrWhiteSpace(language) ? "auto" : language.Trim();

                _store.Save(_configuration);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Removes and disposes an active session while holding the manager lock.
        /// </summary>
        /// <param name="profileID">The profile identifier.</param>
        private void RemoveSession(string profileID)
        {
            if (_sessions.Remove(profileID, out var session))
            {
                session.SnapshotChanged -= OnSessionSnapshotChanged;

                session.Dispose();
            }
        }

        /// <summary>
        /// Relays one session update to manager subscribers.
        /// </summary>
        /// <param name="sender">The publishing session.</param>
        /// <param name="e">The published snapshot details.</param>
        private void OnSessionSnapshotChanged(object sender, ConnectionSnapshotEventArgs e)
        {
            SnapshotChanged?.Invoke(this, e);
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when any active connection publishes a new snapshot.
        /// </summary>
        internal event EventHandler<ConnectionSnapshotEventArgs> SnapshotChanged;

        #endregion
    }
}
