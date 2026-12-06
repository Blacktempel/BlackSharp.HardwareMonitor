// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Coordinates live and service-recorded observations for selected sensors in one history window.
    /// </summary>
    public sealed class SensorHistoryWindowViewModel : ViewModelBase, IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes the history state for the selected sensor.
        /// </summary>
        /// <param name="session">The owning connection or imported capture.</param>
        /// <param name="sensor">The sensor selected in the hardware grid.</param>
        public SensorHistoryWindowViewModel(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _sensor  = sensor  ?? throw new ArgumentNullException(nameof(sensor));

            HistoryRanges = CreateHistoryRanges();

            _selectedHistoryRange      = HistoryRanges[1];
            _canReadRecordedHistory    = session.CanReadRecordedHistory;
            _isRecordedHistorySelected = session.IsImported && _canReadRecordedHistory;

            RefreshAvailableSensors();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Determines when the selected recorded period is queried again.
        /// </summary>
        private static readonly TimeSpan RecordedRefreshInterval = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Identifies the connection whose history is displayed.
        /// </summary>
        private readonly HardwareMonitorSessionViewModel _session;

        /// <summary>
        /// Identifies the sensor whose history is displayed.
        /// </summary>
        private readonly HardwareTreeNodeViewModel _sensor;

        /// <summary>
        /// Cancels a superseded or closed recorded-history query.
        /// </summary>
        private CancellationTokenSource _recordedLoadCancellation;

        /// <summary>
        /// Contains the UTC timestamp of the last recorded-history load attempt.
        /// </summary>
        private DateTime _lastRecordedLoadUtc;

        /// <summary>
        /// Tracks whether live updates are requested by this window.
        /// </summary>
        private bool _viewerRegistered;

        /// <summary>
        /// Indicates whether history tracking has started.
        /// </summary>
        private bool _started;

        /// <summary>
        /// Indicates whether this view model has been disposed.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Stores the available recorded-history capability.
        /// </summary>
        private bool _canReadRecordedHistory;

        /// <summary>
        /// Stores the selected history source.
        /// </summary>
        private bool _isRecordedHistorySelected;

        /// <summary>
        /// Stores the selected recorded-history range.
        /// </summary>
        private SelectionItem<SensorHistoryRange> _selectedHistoryRange;

        /// <summary>
        /// Stores the current loading or result message.
        /// </summary>
        private string _statusText = string.Empty;

        /// <summary>
        /// Holds the resource key for the current recorded-history message.
        /// </summary>
        private LocalizedMessage _statusMessage;

        /// <summary>
        /// Guards history range selection against writes during translation refresh.
        /// </summary>
        private bool _refreshingHistoryRanges;

        /// <summary>
        /// Stores the text used to filter available sensors.
        /// </summary>
        private string _sensorFilter = string.Empty;

        /// <summary>
        /// Stores sensor choices matched directly by the current filter.
        /// </summary>
        private IReadOnlyList<SensorHistorySeriesViewModel> _directSensorMatches = Array.Empty<SensorHistorySeriesViewModel>();

        /// <summary>
        /// Stores sensor choices matched by typo-tolerant search.
        /// </summary>
        private IReadOnlyList<SensorHistorySeriesViewModel> _similarSensorMatches = Array.Empty<SensorHistorySeriesViewModel>();

        /// <summary>
        /// Stores whether the sensor selector is expanded.
        /// </summary>
        private bool _isSensorSelectorOpen;

        /// <summary>
        /// Stores the hardware-tree revision represented by the sensor list.
        /// </summary>
        private int _sensorTreeRevision = -1;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the displayed sensor name.
        /// </summary>
        public string SensorName => _sensor.Name;

        /// <summary>
        /// Gets all sensors that can be displayed in the graph.
        /// </summary>
        public ObservableCollection<SensorHistorySeriesViewModel> AvailableSensors { get; } = new();

        /// <summary>
        /// Gets the sensor series marked as selected.
        /// </summary>
        public IReadOnlyList<SensorHistorySeriesViewModel> SelectedSensors => AvailableSensors.Where(sensor => sensor.IsSelected).ToArray();

        /// <summary>
        /// Gets sensors whose name or path directly matches the filter.
        /// </summary>
        public IReadOnlyList<SensorHistorySeriesViewModel> DirectSensorMatches
        {
            get => _directSensorMatches;
            private set => SetField(ref _directSensorMatches, value);
        }

        /// <summary>
        /// Gets sensors whose name or path matches after an allowed text edit.
        /// </summary>
        public IReadOnlyList<SensorHistorySeriesViewModel> SimilarSensorMatches
        {
            get => _similarSensorMatches;
            private set
            {
                if (SetField(ref _similarSensorMatches, value))
                {
                    OnPropertyChanged(nameof(HasSimilarSensorMatches));
                }
            }
        }

        /// <summary>
        /// Gets whether typo-tolerant sensor matches are available.
        /// </summary>
        public bool HasSimilarSensorMatches => SimilarSensorMatches.Count > 0;

        /// <summary>
        /// Gets whether the active filter has no matching sensors.
        /// </summary>
        public bool HasNoSensorMatches => !string.IsNullOrWhiteSpace(SensorFilter)
            && DirectSensorMatches .Count == 0
            && SimilarSensorMatches.Count == 0;

        /// <summary>
        /// Gets or sets the text used to filter the sensor selector.
        /// </summary>
        public string SensorFilter
        {
            get => _sensorFilter;
            set
            {
                if (SetField(ref _sensorFilter, value ?? string.Empty))
                {
                    UpdateSensorMatches();
                }
            }
        }

        /// <summary>
        /// Gets or sets whether the sensor selector is expanded.
        /// </summary>
        public bool IsSensorSelectorOpen
        {
            get => _isSensorSelectorOpen;
            set => SetField(ref _isSensorSelectorOpen, value);
        }

        /// <summary>
        /// Gets whether the owning connection has been disposed.
        /// </summary>
        public bool IsSessionDisposed => _session.IsDisposed;

        /// <summary>
        /// Gets whether the service supports recorded history.
        /// </summary>
        public bool CanReadRecordedHistory
        {
            get => _canReadRecordedHistory;
            private set => SetField(ref _canReadRecordedHistory, value);
        }

        /// <summary>
        /// Gets or sets whether service-recorded observations are displayed.
        /// </summary>
        public bool IsRecordedHistorySelected
        {
            get => _isRecordedHistorySelected;
            set
            {
                if (!SetField(ref _isRecordedHistorySelected, value && CanReadRecordedHistory))
                {
                    return;
                }

                _recordedLoadCancellation?.Cancel();

                SetStatusMessage(null);

                UpdateViewerRegistration();

                OnPropertyChanged(nameof(SelectedSensors));

                if (_isRecordedHistorySelected)
                {
                    _ = LoadRecordedHistoryAsync();
                }
            }
        }

        /// <summary>
        /// Gets the translated choices for the recorded-history period.
        /// </summary>
        public IReadOnlyList<SelectionItem<SensorHistoryRange>> HistoryRanges { get; private set; }

        /// <summary>
        /// Gets or sets the selected recorded-history period.
        /// </summary>
        public SelectionItem<SensorHistoryRange> SelectedHistoryRange
        {
            get => _selectedHistoryRange;
            set
            {
                if (!_refreshingHistoryRanges
                 && SetField(ref _selectedHistoryRange, value ?? HistoryRanges[1])
                 && IsRecordedHistorySelected)
                {
                    _ = LoadRecordedHistoryAsync();
                }
            }
        }

        /// <summary>
        /// Gets the loading or result message for recorded history.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set
            {
                if (SetField(ref _statusText, value))
                {
                    OnPropertyChanged(nameof(HasStatusText));
                }
            }
        }

        /// <summary>
        /// Gets whether the recorded-history message should be shown.
        /// </summary>
        public bool HasStatusText => !string.IsNullOrEmpty(StatusText);

        #endregion

        #region Public

        /// <summary>
        /// Gets the live or recorded observations for a sensor series.
        /// </summary>
        /// <param name="series">The sensor series to read.</param>
        /// <returns>The available observations, or an empty list when <paramref name="series"/> is <see langword="null"/>.</returns>
        public IReadOnlyList<SensorHistorySample> GetSamples(SensorHistorySeriesViewModel series)
        {
            if (series == null)
            {
                return Array.Empty<SensorHistorySample>();
            }

            return IsRecordedHistorySelected
                 ? series.RecordedSamples
                 : _session.SensorHistory?.GetSamples(series.Sensor.SensorHardwareID, series.Sensor.SensorID)
                     ?? Array.Empty<SensorHistorySample>();
        }

        /// <summary>
        /// Updates history capabilities and viewer registration, then loads recorded history when selected.
        /// </summary>
        public void Start()
        {
            if (_disposed || _started)
            {
                return;
            }

            _started = true;

            _session.LocalizationRefreshed += OnSessionLocalizationRefreshed;
            _sensor.PropertyChanged += OnSensorPropertyChanged;

            CanReadRecordedHistory = _session.CanReadRecordedHistory;
            UpdateViewerRegistration();

            if (IsRecordedHistorySelected)
            {
                _ = LoadRecordedHistoryAsync();
            }
        }

        /// <summary>
        /// Updates recorded-history capability, available sensors, and due recorded observations.
        /// </summary>
        public void Refresh()
        {
            if (_disposed || _session.IsDisposed)
            {
                return;
            }

            CanReadRecordedHistory = _session.CanReadRecordedHistory;

            if (_sensorTreeRevision != _session.HardwareTreeRevision)
            {
                RefreshAvailableSensors();
            }

            if (IsRecordedHistorySelected && !CanReadRecordedHistory)
            {
                IsRecordedHistorySelected = false;
            }
            else if (_session.IsLive
                  && IsRecordedHistorySelected
                  && _recordedLoadCancellation == null
                  && DateTime.UtcNow - _lastRecordedLoadUtc >= RecordedRefreshInterval)
            {
                _ = LoadRecordedHistoryAsync();
            }
        }

        /// <summary>
        /// Converts a raw history value using the supplied sensor's display unit.
        /// </summary>
        /// <param name="series">The sensor series whose unit is used.</param>
        /// <param name="value">The raw sensor value.</param>
        /// <returns>The value in the sensor's display unit.</returns>
        public double ConvertValue(SensorHistorySeriesViewModel series, double value) => series.Sensor.ConvertSensorHistoryValue(value);

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _session.LocalizationRefreshed -= OnSessionLocalizationRefreshed;
            _sensor.PropertyChanged -= OnSensorPropertyChanged;

            _recordedLoadCancellation?.Cancel();

            // Release subscriptions held by the sensor selector.
            foreach (var series in AvailableSensors)
            {
                series.PropertyChanged -= OnSeriesPropertyChanged;
            }

            if (_viewerRegistered)
            {
                _session.UnregisterHistoryViewer();
                _viewerRegistered = false;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Presents the current name of the chart's anchor sensor.
        /// </summary>
        /// <param name="sender">The sensor node.</param>
        /// <param name="e">The changed property.</param>
        private void OnSensorPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(HardwareTreeNodeViewModel.Name))
            {
                OnPropertyChanged(nameof(SensorName));
            }
        }

        /// <summary>
        /// Creates the recorded-history periods with the current labels.
        /// </summary>
        /// <returns>The selectable history periods.</returns>
        private static SelectionItem<SensorHistoryRange>[] CreateHistoryRanges() =>
        [
            new(SensorHistoryRange.OneHour , LanguageResources.HistoryRangeOneHour ),
            new(SensorHistoryRange.OneDay  , LanguageResources.HistoryRangeOneDay  ),
            new(SensorHistoryRange.OneWeek , LanguageResources.HistoryRangeOneWeek ),
            new(SensorHistoryRange.OneMonth, LanguageResources.HistoryRangeOneMonth),
        ];

        /// <summary>
        /// Refreshes the history range labels, series paths and status text.
        /// </summary>
        /// <param name="sender">The session whose text changed.</param>
        /// <param name="e">The event arguments.</param>
        private void OnSessionLocalizationRefreshed(object sender, EventArgs e)
        {
            var range = SelectedHistoryRange.Value;
            _refreshingHistoryRanges = true;

            try
            {
                HistoryRanges         = CreateHistoryRanges();
                _selectedHistoryRange = HistoryRanges.First(item => item.Value == range);

                OnPropertyChanged(nameof(HistoryRanges       ));
                OnPropertyChanged(nameof(SelectedHistoryRange));
            }
            finally
            {
                _refreshingHistoryRanges = false;
            }

            StatusText = _statusMessage?.Text ?? string.Empty;

            RefreshAvailableSensors();
            OnPropertyChanged(nameof(SensorName));
        }

        /// <summary>
        /// Updates the selectable sensor entries from the current hardware tree.
        /// </summary>
        private void RefreshAvailableSensors()
        {
            if (_sensorTreeRevision >= 0 && TryRefreshSeriesLabels(out bool labelsChanged))
            {
                _sensorTreeRevision = _session.HardwareTreeRevision;

                if (labelsChanged)
                {
                    UpdateSensorMatches();
                    OnPropertyChanged(nameof(SelectedSensors));
                }

                return;
            }

            var selectedIDs = AvailableSensors
                .Where(series => series.IsSelected)
                .Select(series => new SensorIdentity(series.Sensor.SensorHardwareID, series.Sensor.SensorID))
                .ToHashSet();

            if (AvailableSensors.Count == 0)
            {
                selectedIDs.Add(new SensorIdentity(_sensor.SensorHardwareID, _sensor.SensorID));
            }

            // Unsubscribe from selection changes on each current sensor entry.
            foreach (var series in AvailableSensors)
            {
                series.PropertyChanged -= OnSeriesPropertyChanged;
            }

            AvailableSensors.Clear();

            var knownIDs = new HashSet<SensorIdentity>();

            // Collect sensor entries from each hardware root.
            foreach (var hardware in _session.Hardware)
            {
                AddSensorsRecursively(hardware, hardware.Name, selectedIDs, knownIDs);
            }

            AddSensor(_sensor, _sensor.Name, selectedIDs, knownIDs);

            _sensorTreeRevision = _session.HardwareTreeRevision;

            UpdateSensorMatches();
            OnPropertyChanged(nameof(SelectedSensors));

            if (_started && IsRecordedHistorySelected)
            {
                _ = LoadRecordedHistoryAsync();
            }
        }

        /// <summary>
        /// Updates the labels of existing sensor series.
        /// </summary>
        /// <param name="labelsChanged">Whether any displayed sensor path changed.</param>
        /// <returns><see langword="true"/> when the selectable sensor topology is unchanged.</returns>
        private bool TryRefreshSeriesLabels(out bool labelsChanged)
        {
            labelsChanged = false;

            var available = AvailableSensors.ToDictionary(series => new SensorIdentity(series.Sensor.SensorHardwareID, series.Sensor.SensorID));
            var knownIDs  = new HashSet<SensorIdentity>();

            // Match the sensor entries in each hardware branch and update their path labels.
            foreach (var hardware in _session.Hardware)
            {
                if (!TryRefreshSensorBranch(hardware, hardware.Name, available, knownIDs, ref labelsChanged))
                {
                    return false;
                }
            }

            // Compare the constructor's sensor when no hardware branch contained its ID.
            var openingID = new SensorIdentity(_sensor.SensorHardwareID, _sensor.SensorID);

            if (knownIDs.Add(openingID)
             && !TryUpdateSeriesLabel(_sensor, _sensor.Name, openingID, available, ref labelsChanged))
            {
                return false;
            }

            return knownIDs.Count == AvailableSensors.Count;
        }

        /// <summary>
        /// Matches the selectable sensors in one hardware branch and updates their path labels.
        /// </summary>
        /// <param name="node">The current hardware or group node.</param>
        /// <param name="path">The displayed path to the node.</param>
        /// <param name="available">The sensor series currently shown in the selector.</param>
        /// <param name="knownIDs">The sensor identities already compared.</param>
        /// <param name="labelsChanged">Accumulates whether any displayed sensor path changed.</param>
        /// <returns><see langword="true"/> when the branch's selectable sensors are unchanged.</returns>
        private static bool TryRefreshSensorBranch(
            HardwareTreeNodeViewModel node,
            string path,
            IReadOnlyDictionary<SensorIdentity, SensorHistorySeriesViewModel> available,
            HashSet<SensorIdentity> knownIDs,
            ref bool labelsChanged)
        {
            var id = new SensorIdentity(node.SensorHardwareID, node.SensorID);

            if (node.CanShowSensorHistory && knownIDs.Add(id)
             && !TryUpdateSeriesLabel(node, path, id, available, ref labelsChanged))
            {
                return false;
            }

            // Match sensor entries and update their path labels in each descendant branch.
            foreach (var child in node.Children)
            {
                if (!TryRefreshSensorBranch(child, $"{path} / {child.Name}", available, knownIDs, ref labelsChanged))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Updates the path label of the series for an existing sensor node.
        /// </summary>
        /// <param name="sensor">The sensor node.</param>
        /// <param name="path">The path displayed for the sensor.</param>
        /// <param name="id">The stable sensor identity.</param>
        /// <param name="available">The current series keyed by sensor identity.</param>
        /// <param name="labelsChanged">Accumulates whether any displayed sensor path changed.</param>
        /// <returns><see langword="true"/> when the series refers to the current sensor node.</returns>
        private static bool TryUpdateSeriesLabel(
            HardwareTreeNodeViewModel sensor,
            string path,
            SensorIdentity id,
            IReadOnlyDictionary<SensorIdentity, SensorHistorySeriesViewModel> available,
            ref bool labelsChanged)
        {
            if (!available.TryGetValue(id, out var series) || !ReferenceEquals(series.Sensor, sensor))
            {
                return false;
            }

            if (!string.Equals(series.DisplayName, path, StringComparison.Ordinal))
            {
                series.DisplayName = path;
                labelsChanged      = true;
            }

            return true;
        }

        /// <summary>
        /// Adds history-capable sensors below a hardware node to the selector.
        /// </summary>
        /// <param name="node">The current hardware or group node.</param>
        /// <param name="path">The displayed path to the node.</param>
        /// <param name="selectedIDs">The selected sensor identities.</param>
        /// <param name="knownIDs">The sensor identities already added.</param>
        private void AddSensorsRecursively(
            HardwareTreeNodeViewModel node,
            string path,
            HashSet<SensorIdentity> selectedIDs,
            HashSet<SensorIdentity> knownIDs)
        {
            AddSensor(node, path, selectedIDs, knownIDs);

            // Visit each child node and recursively inspect its descendants.
            foreach (var child in node.Children)
            {
                AddSensorsRecursively(child, $"{path} / {child.Name}", selectedIDs, knownIDs);
            }
        }

        /// <summary>
        /// Adds a sensor once when it supports history display.
        /// </summary>
        /// <param name="node">The candidate sensor node.</param>
        /// <param name="path">The displayed path to the sensor.</param>
        /// <param name="selectedIDs">The selected sensor identities.</param>
        /// <param name="knownIDs">The sensor identities already added.</param>
        private void AddSensor(
            HardwareTreeNodeViewModel node,
            string path,
            HashSet<SensorIdentity> selectedIDs,
            HashSet<SensorIdentity> knownIDs)
        {
            var id = new SensorIdentity(node.SensorHardwareID, node.SensorID);

            if (!node.CanShowSensorHistory || !knownIDs.Add(id))
            {
                return;
            }

            var series = new SensorHistorySeriesViewModel(node, path, selectedIDs.Contains(id));
            series.PropertyChanged += OnSeriesPropertyChanged;

            AvailableSensors.Add(series);
        }

        /// <summary>
        /// Ranks selectable sensors by direct and typo-tolerant matches to the current filter.
        /// </summary>
        private void UpdateSensorMatches()
        {
            var query = HardwareSearchMatcher.Normalize(SensorFilter);

            if (query.Length == 0)
            {
                // Clear the similarity marker on each available sensor entry.
                foreach (var series in AvailableSensors)
                {
                    series.IsSimilarMatch = false;
                }

                DirectSensorMatches  = AvailableSensors.ToArray();
                SimilarSensorMatches = Array.Empty<SensorHistorySeriesViewModel>();

                OnPropertyChanged(nameof(HasNoSensorMatches));
                return;
            }

            var ranked = new List<RankedSensor>();

            // Calculate a match rank for each available sensor's name and displayed path.
            foreach (var series in AvailableSensors)
            {
                var rank = HardwareSearchMatcher.Match(
                    query,
                    series.Sensor.Name,
                    series.DisplayName,
                    series.DisplayName);

                if (rank.HasValue)
                {
                    series.IsSimilarMatch = rank.Value > 2;
                    ranked.Add(new RankedSensor(series, rank.Value));
                }
                else
                {
                    series.IsSimilarMatch = false;
                }
            }

            var ordered = ranked
                .OrderBy(match => match.Rank)
                .ThenBy(match => match.Series.DisplayName, StringComparer.Create(Culture.GetCurrent(), true))
                .ToArray();

            DirectSensorMatches  = ordered.Where(match => match.Rank <= 2).Select(match => match.Series).ToArray();
            SimilarSensorMatches = ordered.Where(match => match.Rank  > 2).Select(match => match.Series).ToArray();

            OnPropertyChanged(nameof(HasNoSensorMatches));
        }

        /// <summary>
        /// Notifies selection changes and starts a query when recorded-history mode is active.
        /// </summary>
        /// <param name="sender">The changed series.</param>
        /// <param name="e">The changed property.</param>
        private void OnSeriesPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(SensorHistorySeriesViewModel.IsSelected))
            {
                return;
            }

            OnPropertyChanged(nameof(SelectedSensors));

            if (IsRecordedHistorySelected)
            {
                _ = LoadRecordedHistoryAsync();
            }
        }

        /// <summary>
        /// Sets the localized history status for the current operation.
        /// </summary>
        /// <param name="resourceKey">The message resource key, or <see langword="null"/> to clear the status.</param>
        private void SetStatusMessage(string resourceKey)
        {
            _statusMessage = resourceKey is null ? null : new LocalizedMessage(resourceKey);
            StatusText     = _statusMessage?.Text ?? string.Empty;
        }

        /// <summary>
        /// Loads the selected recorded period and publishes its observations.
        /// </summary>
        /// <returns>A task that completes when the query has finished.</returns>
        private async Task LoadRecordedHistoryAsync()
        {
            if (!_started || _disposed || !CanReadRecordedHistory || !IsRecordedHistorySelected)
            {
                return;
            }

            _recordedLoadCancellation?.Cancel();

            var cancellation = new CancellationTokenSource();
            _recordedLoadCancellation = cancellation;

            SetStatusMessage(nameof(LanguageResources.BusyMessage));

            var duration = SelectedHistoryRange.Value switch
            {
                SensorHistoryRange.OneHour  => TimeSpan.FromHours(1),
                SensorHistoryRange.OneWeek  => TimeSpan.FromDays(7),
                SensorHistoryRange.OneMonth => TimeSpan.FromDays(30),
                _                           => TimeSpan.FromDays(1),
            };

            var endUtc = _session.RecordedHistoryEndUtc ?? DateTime.UtcNow;

            try
            {
                // Query recorded points for each selected sensor over the selected time range.
                foreach (var series in SelectedSensors)
                {
                    var points = await _session.GetRecordedSensorHistoryAsync(
                        series.Sensor.SensorHardwareID,
                        series.Sensor.SensorID,
                        endUtc - duration,
                        endUtc,
                        HardwareMonitorProtocolDefaults.MaximumRecordedHistorySamples,
                        cancellation.Token);

                    if (_disposed || cancellation.IsCancellationRequested || !ReferenceEquals(cancellation, _recordedLoadCancellation))
                    {
                        return;
                    }

                    series.RecordedSamples = points
                        .Select(point => new SensorHistorySample(point.TimestampUtc, point.Value ?? double.NaN))
                        .ToArray();
                }

                _lastRecordedLoadUtc = DateTime.UtcNow;

                SetStatusMessage(SelectedSensors.Count > 0 && SelectedSensors.All(series => series.RecordedSamples.Count == 0)
                    ? nameof(LanguageResources.RecordedHistoryEmpty)
                    : null);

                OnPropertyChanged(nameof(SelectedSensors));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception)
            {
                if (!_disposed && ReferenceEquals(cancellation, _recordedLoadCancellation))
                {
                    SetStatusMessage(nameof(LanguageResources.RecordedHistoryLoadFailed));
                    _lastRecordedLoadUtc = DateTime.UtcNow;
                }
            }
            finally
            {
                if (ReferenceEquals(cancellation, _recordedLoadCancellation))
                {
                    _recordedLoadCancellation = null;
                }

                cancellation.Dispose();
            }
        }

        /// <summary>
        /// Registers or unregisters the live-history viewer according to the current view-model state.
        /// </summary>
        private void UpdateViewerRegistration()
        {
            var shouldRegister = _started && !_disposed && _session.IsLive && !IsRecordedHistorySelected;

            if (shouldRegister && !_viewerRegistered)
            {
                _session.RegisterHistoryViewer();
                _viewerRegistered = true;
            }
            else if (!shouldRegister && _viewerRegistered)
            {
                _session.UnregisterHistoryViewer();
                _viewerRegistered = false;
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Contains a sensor entry and its search rank.
        /// </summary>
        /// <param name="Series">The matched sensor entry.</param>
        /// <param name="Rank">The rank returned by the hardware search matcher.</param>
        private readonly record struct RankedSensor(SensorHistorySeriesViewModel Series, int Rank);

        /// <summary>
        /// Identifies a sensor by its hardware and sensor IDs.
        /// </summary>
        /// <param name="HardwareID">The owning hardware ID.</param>
        /// <param name="SensorID">The sensor ID within that hardware.</param>
        private readonly record struct SensorIdentity(string HardwareID, string SensorID);

        #endregion
    }
}
