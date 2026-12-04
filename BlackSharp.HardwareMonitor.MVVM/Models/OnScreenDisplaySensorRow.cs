// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.MVVM.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Holds the current presentation and short history of one pinned sensor.
    /// </summary>
    public sealed class OnScreenDisplaySensorRow : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Creates a row for a pinned sensor reference.
        /// </summary>
        /// <param name="reference">The pinned sensor identifiers.</param>
        public OnScreenDisplaySensorRow(OnScreenDisplaySensorReference reference)
        {
            Reference = reference ?? throw new ArgumentNullException(nameof(reference));

            _sensorName = reference.SensorName;
        }

        #endregion

        #region Fields

        private string _sensorName;
        private string _valueText = string.Empty;
        private bool _isAvailable;
        private bool _isStale;
        private bool _hasAboveWarning;
        private bool _hasBelowWarning;
        private IReadOnlyList<SensorHistorySample> _historySamples = Array.Empty<SensorHistorySample>();

        /// <summary>
        /// Records when this row last copied its short sensor history.
        /// </summary>
        private DateTime _lastHistoryRefreshUtc;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the pinned sensor identifiers.
        /// </summary>
        public OnScreenDisplaySensorReference Reference { get; }

        /// <summary>
        /// Gets the sensor label.
        /// </summary>
        public string SensorName => _sensorName;

        /// <summary>
        /// Gets the formatted reading or availability text.
        /// </summary>
        public string ValueText => _valueText;

        /// <summary>
        /// Gets whether the sensor is present in a connected session.
        /// </summary>
        public bool IsAvailable => _isAvailable;

        /// <summary>
        /// Gets whether the reading is marked stale.
        /// </summary>
        public bool IsStale => _isStale;

        /// <summary>
        /// Gets whether the sensor has an active upper-limit warning.
        /// </summary>
        public bool HasAboveWarning => _hasAboveWarning;

        /// <summary>
        /// Gets whether the sensor has an active lower-limit warning.
        /// </summary>
        public bool HasBelowWarning => _hasBelowWarning;

        /// <summary>
        /// Gets the active warning directions for accessibility clients.
        /// </summary>
        public string WarningStatusText
        {
            get
            {
                if (_hasAboveWarning && _hasBelowWarning)
                {
                    return $"{LanguageResources.SensorWarningAboveStatus}; {LanguageResources.SensorWarningBelowStatus}";
                }

                if (_hasAboveWarning)
                {
                    return LanguageResources.SensorWarningAboveStatus;
                }

                if (_hasBelowWarning)
                {
                    return LanguageResources.SensorWarningBelowStatus;
                }

                return string.Empty;
            }
        }

        /// <summary>
        /// Gets a snapshot of the sensor's in-memory history.
        /// </summary>
        public IReadOnlyList<SensorHistorySample> HistorySamples => _historySamples;

        #endregion

        #region Public

        /// <summary>
        /// Updates the current sensor presentation.
        /// </summary>
        /// <param name="sensorName">The current sensor name.</param>
        /// <param name="valueText">The formatted reading.</param>
        /// <param name="isAvailable">Whether the sensor is present in a connected session.</param>
        /// <param name="isStale">Whether the reading is stale.</param>
        /// <param name="hasAboveWarning">Whether an upper-limit warning is active.</param>
        /// <param name="hasBelowWarning">Whether a lower-limit warning is active.</param>
        public void Update(
            string sensorName,
            string valueText,
            bool isAvailable,
            bool isStale,
            bool hasAboveWarning,
            bool hasBelowWarning)
        {
            SetField(ref _sensorName     , sensorName ?? string.Empty, nameof(SensorName     ));
            SetField(ref _valueText      , valueText  ?? string.Empty, nameof(ValueText      ));
            SetField(ref _isAvailable    , isAvailable               , nameof(IsAvailable    ));
            SetField(ref _isStale        , isStale                   , nameof(IsStale        ));

            var aboveChanged = SetField(ref _hasAboveWarning, hasAboveWarning, nameof(HasAboveWarning));
            var belowChanged = SetField(ref _hasBelowWarning, hasBelowWarning, nameof(HasBelowWarning));

            if (aboveChanged || belowChanged)
            {
                OnPropertyChanged(nameof(WarningStatusText));
            }
        }

        /// <summary>
        /// Replaces the short history snapshot and records its refresh time.
        /// </summary>
        /// <param name="samples">The copied history samples.</param>
        /// <param name="refreshedUtc">The refresh time in UTC.</param>
        public void UpdateHistory(IReadOnlyList<SensorHistorySample> samples, DateTime refreshedUtc)
        {
            _historySamples = samples ?? Array.Empty<SensorHistorySample>();
            _lastHistoryRefreshUtc = refreshedUtc;

            OnPropertyChanged(nameof(HistorySamples));
        }

        /// <summary>
        /// Tests whether the short history copy is due for refresh.
        /// </summary>
        /// <param name="nowUtc">The current UTC time.</param>
        /// <param name="interval">The minimum time between copies.</param>
        /// <returns>Whether the history should be copied.</returns>
        public bool ShouldRefreshHistory(DateTime nowUtc, TimeSpan interval)
        {
            return nowUtc - _lastHistoryRefreshUtc >= interval;
        }

        #endregion
    }
}
