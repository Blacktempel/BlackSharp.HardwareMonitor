// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.MVVM.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Represents a sensor that can contribute a series to a history graph.
    /// </summary>
    public sealed class SensorHistorySeriesViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a selectable sensor series.
        /// </summary>
        /// <param name="sensor">The sensor represented by this series.</param>
        /// <param name="displayName">The label assigned to the sensor entry.</param>
        /// <param name="isSelected">Whether the series is initially selected.</param>
        public SensorHistorySeriesViewModel(HardwareTreeNodeViewModel sensor, string displayName, bool isSelected)
        {
            Sensor      = sensor      ?? throw new ArgumentNullException(nameof(sensor     ));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));

            _isSelected = isSelected;
        }

        #endregion

        #region Fields

        private string _displayName;

        /// <summary>
        /// Stores whether this sensor entry is selected.
        /// </summary>
        private bool _isSelected;

        /// <summary>
        /// Stores whether the current filter matched after an allowed text edit.
        /// </summary>
        private bool _isSimilarMatch;

        /// <summary>
        /// Stores observations loaded from the service for this sensor.
        /// </summary>
        private IReadOnlyList<SensorHistorySample> _recordedSamples = Array.Empty<SensorHistorySample>();

        #endregion

        #region Properties

        /// <summary>
        /// Gets the sensor represented by this series.
        /// </summary>
        public HardwareTreeNodeViewModel Sensor { get; }

        /// <summary>
        /// Gets the label for this sensor entry.
        /// </summary>
        public string DisplayName
        {
            get => _displayName;
            internal set => SetField(ref _displayName, value);
        }

        /// <summary>
        /// Gets or sets whether this sensor entry is selected.
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }

        /// <summary>
        /// Gets whether the current filter matched after an allowed text edit.
        /// </summary>
        public bool IsSimilarMatch
        {
            get => _isSimilarMatch;
            internal set => SetField(ref _isSimilarMatch, value);
        }

        /// <summary>
        /// Gets the observations loaded from the service.
        /// </summary>
        public IReadOnlyList<SensorHistorySample> RecordedSamples
        {
            get => _recordedSamples;
            internal set => SetField(ref _recordedSamples, value ?? Array.Empty<SensorHistorySample>());
        }

        #endregion
    }
}
