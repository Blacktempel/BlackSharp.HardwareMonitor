// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Presents a favorite's name, reading, availability and recent samples.
    /// </summary>
    public sealed class FavoriteSensorRowViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes the row from a saved favorite.
        /// </summary>
        /// <param name="reference">The favorite sensor reference.</param>
        internal FavoriteSensorRowViewModel(FavoriteSensorReference reference)
        {
            Reference    = reference;

            ConfirmAliasCommand = new RelayCommand(ConfirmAlias);

            Update(null, null, null, false, TemperatureUnit.Celsius);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the time span displayed by a favorite's mini graph.
        /// </summary>
        public static readonly TimeSpan HistoryDuration = TimeSpan.FromMinutes(5);

        private string _aliasDraft = string.Empty;
        private bool _hasLiveSensor;
        private string _valueText;
        private string _statusText;
        private IReadOnlyList<SensorHistorySample> _historySamples = Array.Empty<SensorHistorySample>();

        /// <summary>
        /// Stores the UTC time of the last history copy.
        /// </summary>
        private DateTime _lastHistoryRefreshUtc;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the persisted favorite.
        /// </summary>
        internal FavoriteSensorReference Reference { get; }

        /// <summary>
        /// Gets the current or last known connection name.
        /// </summary>
        public string ConnectionName => Reference.ConnectionName;

        /// <summary>
        /// Gets the current or last known hardware name.
        /// </summary>
        public string HardwareName => Reference.HardwareName;

        /// <summary>
        /// Gets the current or last known hardware category.
        /// </summary>
        public HardwareKind HardwareKind => Reference.HardwareKind;

        /// <summary>
        /// Gets the current or last known sensor name.
        /// </summary>
        public string SensorName => Reference.SensorName;

        /// <summary>
        /// Gets the user-defined label or the sensor name.
        /// </summary>
        public string DisplayName => string.IsNullOrEmpty(Reference.Alias) ? SensorName : Reference.Alias;

        /// <summary>
        /// Gets or sets the unconfirmed label in the rename editor.
        /// </summary>
        public string AliasDraft
        {
            get => _aliasDraft;
            set => SetField(ref _aliasDraft, value);
        }

        /// <summary>
        /// Gets the command that confirms the draft alias.
        /// </summary>
        public IRelayCommand ConfirmAliasCommand { get; }

        /// <summary>
        /// Gets whether the sensor exists in its connected session.
        /// </summary>
        public bool HasLiveSensor => _hasLiveSensor;

        /// <summary>
        /// Gets the formatted value or the missing-value placeholder.
        /// </summary>
        public string ValueText => _valueText;

        /// <summary>
        /// Gets the availability or stale-reading message, or an empty string.
        /// </summary>
        public string StatusText => _statusText;

        /// <summary>
        /// Gets whether there is a status message to display.
        /// </summary>
        public bool HasStatus => !string.IsNullOrEmpty(StatusText);

        /// <summary>
        /// Gets the copied sensor history.
        /// </summary>
        public IReadOnlyList<SensorHistorySample> HistorySamples => _historySamples;

        #endregion

        #region Public

        /// <summary>
        /// Copies the confirmed alias into the rename editor.
        /// </summary>
        public void ResetAliasDraft()
        {
            AliasDraft = Reference.Alias ?? string.Empty;
        }

        #endregion

        #region Internal

        /// <summary>
        /// Updates the labels, sensor data and value from the latest connection.
        /// </summary>
        /// <param name="connectionName">The current connection name, or <see langword="null"/>.</param>
        /// <param name="hardware">The sensor's hardware, or <see langword="null"/>.</param>
        /// <param name="sensor">The sensor, or <see langword="null"/>.</param>
        /// <param name="isConnected">Whether the session is connected.</param>
        /// <param name="temperatureUnit">The display unit for temperatures.</param>
        internal void Update(string connectionName, HardwareModel hardware, SensorModel sensor, bool isConnected, TemperatureUnit temperatureUnit)
        {
            SetField(ref _hasLiveSensor, isConnected && sensor != null, nameof(HasLiveSensor));

            if (!string.IsNullOrWhiteSpace(connectionName) && Reference.ConnectionName != connectionName)
            {
                Reference.ConnectionName = connectionName;
                OnPropertyChanged(nameof(ConnectionName));
            }

            if (!string.IsNullOrWhiteSpace(hardware?.Name) && Reference.HardwareName != hardware.Name)
            {
                Reference.HardwareName = hardware.Name;
                OnPropertyChanged(nameof(HardwareName));
            }

            if (hardware != null && Reference.HardwareKind != hardware.HardwareKind)
            {
                Reference.HardwareKind = hardware.HardwareKind;
                OnPropertyChanged(nameof(HardwareKind));
            }

            if (!string.IsNullOrWhiteSpace(sensor?.Name) && Reference.SensorName != sensor.Name)
            {
                Reference.SensorName = sensor.Name;

                OnPropertyChanged(nameof(SensorName ));
                OnPropertyChanged(nameof(DisplayName));
            }

            var status = string.Empty;

            if (!isConnected)
            {
                status = LanguageResources.FavoriteSensorDisconnected;
            }
            else if (sensor == null)
            {
                status = LanguageResources.FavoriteSensorUnavailable;
            }
            else if (sensor.IsStale && sensor.LastValidValue.HasValue)
            {
                status = LanguageResources.StaleSensorValue;
            }

            SetField(ref _valueText,
                sensor != null ? HardwareTreeNodeViewModel.FormatSensorValue(sensor, temperatureUnit) : LanguageResources.NoSensorValue,
                nameof(ValueText));

            if (SetField(ref _statusText, status, nameof(StatusText)))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }

        /// <summary>
        /// Copies samples once per refresh interval or clears them when the source is unavailable.
        /// </summary>
        /// <param name="history">The sensor history store, or <see langword="null"/>.</param>
        /// <param name="nowUtc">The UTC time of the refresh.</param>
        /// <param name="refreshInterval">The minimum interval between copies.</param>
        internal void UpdateHistory(SensorHistoryStore history, DateTime nowUtc, TimeSpan refreshInterval)
        {
            if (history == null)
            {
                _lastHistoryRefreshUtc = default;

                if (_historySamples.Count > 0)
                {
                    SetField(ref _historySamples, Array.Empty<SensorHistorySample>(), nameof(HistorySamples));
                }

                return;
            }

            if (nowUtc - _lastHistoryRefreshUtc >= refreshInterval)
            {
                _lastHistoryRefreshUtc = nowUtc;

                var samples = history.GetSamples(Reference.HardwareID, Reference.SensorID);
                var cutoff  = nowUtc - HistoryDuration;

                if (samples.Count > 0 && samples[0].TimestampUtc < cutoff)
                {
                    samples = samples.SkipWhile(sample => sample.TimestampUtc < cutoff).ToArray();
                }

                SetField(ref _historySamples, samples, nameof(HistorySamples));
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Commits the trimmed alias and requests a save when it changes.
        /// </summary>
        private void ConfirmAlias()
        {
            var alias = AliasDraft?.Trim() ?? string.Empty;

            if (!string.Equals(Reference.Alias ?? string.Empty, alias, StringComparison.Ordinal))
            {
                Reference.Alias = alias;
                OnPropertyChanged(nameof(DisplayName));

                AliasChanged?.Invoke(this, EventArgs.Empty);
            }

            AliasConfirmed?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when the user confirms the alias editor.
        /// </summary>
        public event EventHandler AliasConfirmed;

        /// <summary>
        /// Occurs when the stored alias changes.
        /// </summary>
        internal event EventHandler AliasChanged;

        #endregion
    }
}
