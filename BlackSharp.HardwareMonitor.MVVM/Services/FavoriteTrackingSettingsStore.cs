// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Tracks favorite identities, order and aliases saved by the client settings store.
    /// </summary>
    public sealed class FavoriteTrackingSettingsStore : IHardwareMonitorSettingsStore
    {
        #region Constructor

        /// <summary>
        /// Captures the initial favorite state and wraps the settings store.
        /// </summary>
        /// <param name="store">The store that writes the client settings.</param>
        /// <param name="settings">The loaded client settings tracked by this wrapper.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="store"/> or <paramref name="settings"/> is <see langword="null"/>.
        /// </exception>
        public FavoriteTrackingSettingsStore(IHardwareMonitorSettingsStore store, HardwareMonitorSettings settings)
        {
            _store    = store    ?? throw new ArgumentNullException(nameof(store));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _savedEntries = ReadFavorites();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Contains the underlying client settings store.
        /// </summary>
        private readonly IHardwareMonitorSettingsStore _store;

        /// <summary>
        /// Contains the settings tracked by this wrapper.
        /// </summary>
        private readonly HardwareMonitorSettings _settings;

        /// <summary>
        /// Serializes settings writes and updates to the saved favorite entries.
        /// </summary>
        private readonly Lock _saveLock = new();

        /// <summary>
        /// Contains the initial favorite entries or the entries from the most recent save of the tracked settings.
        /// </summary>
        private FavoriteEntry[] _savedEntries;

        #endregion

        #region Public

        /// <summary>
        /// Saves the supplied settings and updates the saved favorites when the settings instance is tracked.
        /// </summary>
        /// <param name="settings">The client settings to save.</param>
        public void Save(HardwareMonitorSettings settings)
        {
            lock (_saveLock)
            {
                _store.Save(settings);

                if (ReferenceEquals(settings, _settings))
                {
                    _savedEntries = ReadFavorites();
                }
            }
        }

        /// <summary>
        /// Saves client settings if favorite identities, order or aliases changed.
        /// </summary>
        public void SaveChangedFavorites()
        {
            lock (_saveLock)
            {
                var entries = ReadFavorites();

                if (!entries.AsSpan().SequenceEqual(_savedEntries))
                {
                    _store.Save(_settings);
                    _savedEntries = entries;
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Copies configured favorite identities and aliases in settings order.
        /// </summary>
        /// <returns>The favorite entries with missing aliases represented by empty strings.</returns>
        private FavoriteEntry[] ReadFavorites() =>
            _settings.FavoriteSensors?
                .Where(reference => reference != null)
                .Select(reference => new FavoriteEntry(
                    reference.ConnectionID,
                    reference.HardwareID,
                    reference.SensorID,
                    reference.Alias ?? string.Empty))
                .ToArray() ?? Array.Empty<FavoriteEntry>();

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies a saved favorite and its alias.
        /// </summary>
        /// <param name="ConnectionID">The connection profile identifier.</param>
        /// <param name="HardwareID">The hardware identifier.</param>
        /// <param name="SensorID">The sensor identifier.</param>
        /// <param name="Alias">The user-defined label, or an empty string.</param>
        private readonly record struct FavoriteEntry(string ConnectionID, string HardwareID, string SensorID, string Alias);

        #endregion
    }
}
