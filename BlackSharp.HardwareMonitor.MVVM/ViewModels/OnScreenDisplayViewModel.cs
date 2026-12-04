// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Specialized;
using System.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Maintains pinned live-sensor readings and display preferences for the on-screen display.
    /// </summary>
    public sealed class OnScreenDisplayViewModel : ViewModelBase, IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes display preferences and commands and subscribes to connection sessions.
        /// </summary>
        /// <param name="sessions">The client connection sessions.</param>
        /// <param name="settings">The client settings to persist.</param>
        /// <param name="settingsStore">The client settings store.</param>
        /// <param name="settingsDialogService">The settings dialog service owned by this view model, or <see langword="null"/> for no dialog.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="sessions"/>, <paramref name="settings"/>, or
        /// <paramref name="settingsStore"/> is <see langword="null"/>.
        /// </exception>
        public OnScreenDisplayViewModel(
            ObservableCollectionEx<HardwareMonitorSessionViewModel> sessions,
            HardwareMonitorSettings settings,
            IHardwareMonitorSettingsStore settingsStore,
            IOnScreenDisplaySettingsDialogService settingsDialogService = null)
        {
            _sessions              = sessions        ?? throw new ArgumentNullException(nameof(sessions       ));
            _settings              = settings        ?? throw new ArgumentNullException(nameof(settings       ));
            _settingsStore         = settingsStore   ?? throw new ArgumentNullException(nameof(settingsStore  ));
            _settingsDialogService = settingsDialogService;

            _settings.OnScreenDisplay         ??= new OnScreenDisplaySettings();
            _settings.OnScreenDisplay.Sensors ??= new List<OnScreenDisplaySensorReference>();

            PinSensorCommand          = new RelayCommand<HardwareTreeNodeViewModel>(PinSensor, CanPinSensor);
            ToggleSensorPinCommand    = new RelayCommand<HardwareTreeNodeViewModel>(ToggleSensorPin, CanPinSensor);
            RemoveSensorCommand       = new RelayCommand<OnScreenDisplaySensorRow >(RemoveSensor);
            ToggleVisibilityCommand   = new RelayCommand(() => IsEnabled    = !IsEnabled);
            ToggleClickThroughCommand = new RelayCommand(() => ClickThrough = !ClickThrough);
            OpenSettingsCommand       = new RelayCommand(OpenSettings, () => !_disposed && _settingsDialogService != null);

            _sessions.CollectionChanged += OnSessionsChanged;

            // Subscribe to property changes on each current connection session.
            foreach (var session in _sessions)
            {
                session.PropertyChanged += OnSessionPropertyChanged;
            }

            UpdateRegistrations();
            RefreshRows();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the client settings updated by this view model.
        /// </summary>
        private readonly HardwareMonitorSettings _settings;

        /// <summary>
        /// The store for client settings.
        /// </summary>
        private readonly IHardwareMonitorSettingsStore _settingsStore;

        /// <summary>
        /// The optional service invoked by the display settings command.
        /// </summary>
        private readonly IOnScreenDisplaySettingsDialogService _settingsDialogService;

        /// <summary>
        /// Holds the connection sessions supplying sensor readings.
        /// </summary>
        private readonly ObservableCollectionEx<HardwareMonitorSessionViewModel> _sessions;

        /// <summary>
        /// Tracks sessions currently delivering readings for pinned sensors.
        /// </summary>
        private readonly HashSet<HardwareMonitorSessionViewModel> _registeredSessions = new();

        /// <summary>
        /// Tracks the sensor nodes currently marked as pinned in the hardware grid.
        /// </summary>
        private HashSet<HardwareTreeNodeViewModel> _pinnedSensorNodes = new();

        /// <summary>
        /// Collects the sensor nodes matched to saved pins during the current refresh.
        /// </summary>
        private HashSet<HardwareTreeNodeViewModel> _matchedPinnedSensorNodes = new();

        /// <summary>
        /// Limits copies of in-memory sensor history for sparklines.
        /// </summary>
        private static readonly TimeSpan HistoryRefreshInterval = TimeSpan.FromSeconds(1);

        private TimeSpan _sparklineDuration = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Indicates whether the view model has been disposed.
        /// </summary>
        private bool _disposed;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the session whose sensors can currently be pinned.
        /// </summary>
        internal HardwareMonitorSessionViewModel SelectedSession { get; set; }

        /// <summary>
        /// Gets or sets whether the display is enabled.
        /// </summary>
        public bool IsEnabled
        {
            get => _settings.OnScreenDisplay.IsEnabled;
            set
            {
                if (IsEnabled == value)
                {
                    return;
                }

                _settings.OnScreenDisplay.IsEnabled = value;
                UpdateRegistrations();

                OnPropertyChanged(nameof(IsEnabled));
                OnPropertyChanged(nameof(IsVisible));

                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets whether the display window should be shown.
        /// </summary>
        public bool IsVisible => IsEnabled;

        /// <summary>
        /// Gets whether the display has no pinned sensor rows.
        /// </summary>
        public bool HasNoSensors => Rows.Count == 0;

        /// <summary>
        /// Gets whether the display shows its settings and close controls.
        /// </summary>
        public bool IsTitleBarVisible => !HideTitleBar;

        /// <summary>
        /// Gets or sets whether the display hides its settings and close controls.
        /// </summary>
        public bool HideTitleBar
        {
            get => _settings.OnScreenDisplay.HideTitleBar;
            set
            {
                if (HideTitleBar == value)
                {
                    return;
                }

                _settings.OnScreenDisplay.HideTitleBar = value;

                OnPropertyChanged(nameof(HideTitleBar     ));
                OnPropertyChanged(nameof(IsTitleBarVisible));

                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets or sets whether the display stays above other windows.
        /// </summary>
        public bool AlwaysOnTop
        {
            get => _settings.OnScreenDisplay.AlwaysOnTop;
            set
            {
                if (AlwaysOnTop == value)
                {
                    return;
                }

                _settings.OnScreenDisplay.AlwaysOnTop = value;

                OnPropertyChanged(nameof(AlwaysOnTop));
                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets or sets whether pointer input passes through the display window.
        /// </summary>
        public bool ClickThrough
        {
            get => _settings.OnScreenDisplay.ClickThrough;
            set
            {
                if (ClickThrough == value)
                {
                    return;
                }

                _settings.OnScreenDisplay.ClickThrough = value;

                OnPropertyChanged(nameof(ClickThrough));
                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets or sets the display window opacity.
        /// </summary>
        public double Opacity
        {
            get => Math.Clamp(_settings.OnScreenDisplay.Opacity, OnScreenDisplaySettings.MinimumOpacity, OnScreenDisplaySettings.MaximumOpacity);
            set
            {
                var normalized = Math.Clamp(value, OnScreenDisplaySettings.MinimumOpacity, OnScreenDisplaySettings.MaximumOpacity);

                if (Opacity == normalized)
                {
                    return;
                }

                _settings.OnScreenDisplay.Opacity = normalized;

                OnPropertyChanged(nameof(Opacity));
                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets or sets the display font scale.
        /// </summary>
        public double FontScale
        {
            get => Math.Clamp(_settings.OnScreenDisplay.FontScale, OnScreenDisplaySettings.MinimumFontScale, OnScreenDisplaySettings.MaximumFontScale);
            set
            {
                var normalized = Math.Clamp(value, OnScreenDisplaySettings.MinimumFontScale, OnScreenDisplaySettings.MaximumFontScale);

                if (FontScale == normalized)
                {
                    return;
                }

                _settings.OnScreenDisplay.FontScale = normalized;

                OnPropertyChanged(nameof(FontScale   ));
                OnPropertyChanged(nameof(TextFontSize));

                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets or sets the display width in device-independent pixels.
        /// </summary>
        public double Width
        {
            get => Math.Clamp(_settings.OnScreenDisplay.Width, OnScreenDisplaySettings.MinimumWidth, OnScreenDisplaySettings.MaximumWidth);
            set
            {
                var normalized = Math.Clamp(value, OnScreenDisplaySettings.MinimumWidth, OnScreenDisplaySettings.MaximumWidth);

                if (Width == normalized)
                {
                    return;
                }

                _settings.OnScreenDisplay.Width = normalized;

                OnPropertyChanged(nameof(Width));
                _settingsStore.Save(_settings);
            }
        }

        /// <summary>
        /// Gets the scaled font size for pinned sensor readings.
        /// </summary>
        public double TextFontSize => 12 * FontScale;

        /// <summary>
        /// Gets or sets the time span drawn by each compact sensor graph.
        /// </summary>
        public TimeSpan SparklineDuration
        {
            get => _sparklineDuration;
            set
            {
                if (value <= TimeSpan.Zero)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                SetField(ref _sparklineDuration, value);
            }
        }

        /// <summary>
        /// Gets the saved horizontal screen position.
        /// </summary>
        public int? PositionX => _settings.OnScreenDisplay.PositionX;

        /// <summary>
        /// Gets the saved vertical screen position.
        /// </summary>
        public int? PositionY => _settings.OnScreenDisplay.PositionY;

        /// <summary>
        /// Gets the pinned sensor rows in display order.
        /// </summary>
        public ObservableCollectionEx<OnScreenDisplaySensorRow> Rows { get; } = new();

        /// <summary>
        /// Gets pinned sensors grouped under their hardware names.
        /// </summary>
        public ObservableCollectionEx<OnScreenDisplayHardwareGroup> Groups { get; } = new();

        /// <summary>
        /// Gets the command that pins the selected live sensor.
        /// </summary>
        public IRelayCommand<HardwareTreeNodeViewModel> PinSensorCommand { get; }

        /// <summary>
        /// Gets the command that adds or removes a live sensor's pin.
        /// </summary>
        public IRelayCommand<HardwareTreeNodeViewModel> ToggleSensorPinCommand { get; }

        /// <summary>
        /// Gets the command that removes a pinned sensor.
        /// </summary>
        public IRelayCommand<OnScreenDisplaySensorRow> RemoveSensorCommand { get; }

        /// <summary>
        /// Gets the command that shows or hides the display.
        /// </summary>
        public IRelayCommand ToggleVisibilityCommand { get; }

        /// <summary>
        /// Gets the command that changes pointer pass-through.
        /// </summary>
        public IRelayCommand ToggleClickThroughCommand { get; }

        /// <summary>
        /// Gets the command that invokes the configured display settings dialog service.
        /// </summary>
        public IRelayCommand OpenSettingsCommand { get; }

        #endregion

        #region Public

        /// <summary>
        /// Updates the saved display position.
        /// </summary>
        /// <param name="x">The horizontal screen coordinate.</param>
        /// <param name="y">The vertical screen coordinate.</param>
        public void SavePosition(int x, int y)
        {
            if (PositionX == x && PositionY == y)
            {
                return;
            }

            _settings.OnScreenDisplay.PositionX = x;
            _settings.OnScreenDisplay.PositionY = y;

            _settingsStore.Save(_settings);
        }

        /// <summary>
        /// Updates readings and short histories of pinned sensor rows.
        /// </summary>
        public void RefreshRows()
        {
            var nowUtc = DateTime.UtcNow;

            // Match each pin with a stable row and its owning hardware group.
            foreach (var reference in _settings.OnScreenDisplay.Sensors)
            {
                if (reference == null)
                {
                    continue;
                }

                // Find the session.
                var session = _sessions.FirstOrDefault(item => string.Equals(item.ID, reference.ConnectionID, StringComparison.OrdinalIgnoreCase));

                var matchedNode = session?.IsLive == true
                    ? FindSensor(session.Hardware, reference.HardwareID, reference.SensorID)
                    : null;

                if (matchedNode != null && _matchedPinnedSensorNodes.Add(matchedNode))
                {
                    matchedNode.IsPinnedToOnScreenDisplay = true;
                }

                var node = session?.IsConnected == true ? matchedNode : null;

                // Find the hardware for this sensor.
                var hardware = session?.IsConnected == true ? FindHardware(session.Hardware, reference.HardwareID) : null;
                var hardwareName = hardware?.Name ?? reference.HardwareName;

                if (string.IsNullOrWhiteSpace(hardwareName))
                {
                    hardwareName = reference.HardwareID;
                }

                var hardwareKind = hardware?.HardwareKind ?? reference.HardwareKind;

                // Find or create the group for this hardware.
                var group = Groups.FirstOrDefault(item =>
                    string.Equals(item.ConnectionID, reference.ConnectionID, StringComparison.OrdinalIgnoreCase)
                 && string.Equals(item.HardwareID, reference.HardwareID, StringComparison.OrdinalIgnoreCase));

                if (group == null)
                {
                    group = new OnScreenDisplayHardwareGroup(reference.ConnectionID, reference.HardwareID, hardwareName, hardwareKind);

                    Groups.Add(group);
                }
                else
                {
                    group.Update(hardwareName, hardwareKind);
                }

                var row = Rows.FirstOrDefault(item => ReferenceEquals(item.Reference, reference));

                if (row == null)
                {
                    row = new OnScreenDisplaySensorRow(reference);

                    Rows.Add(row);
                    group.Sensors.Add(row);
                }

                // Update the row with the latest sensor reading.
                row.Update(
                    node?.Name ?? reference.SensorName,
                    node?.ValueText ?? LanguageResources.OnScreenDisplayUnavailable,
                    node != null,
                    node?.IsSensorStale == true,
                    node?.HasActiveAboveSensorWarning == true,
                    node?.HasActiveBelowSensorWarning == true);

                // Update the short history if it's due for refresh.
                if (row.ShouldRefreshHistory(nowUtc, HistoryRefreshInterval))
                {
                    row.UpdateHistory(session?.SensorHistory?.GetSamples(reference.HardwareID, reference.SensorID), nowUtc);
                }
            }

            // Remove rows whose sensor references are no longer pinned.
            for (var index = Rows.Count - 1; index >= 0; --index)
            {
                var row = Rows[index];

                if (_settings.OnScreenDisplay.Sensors.Contains(row.Reference))
                {
                    continue;
                }

                Rows.RemoveAt(index);

                // Remove the deleted row from each hardware group's sensor list.
                foreach (var group in Groups)
                {
                    group.Sensors.Remove(row);
                }
            }

            // Drop hardware headings that have no pinned sensors.
            for (var index = Groups.Count - 1; index >= 0; --index)
            {
                if (Groups[index].Sensors.Count == 0)
                {
                    Groups.RemoveAt(index);
                }
            }

            // Clear the pin flag on previously pinned nodes absent from the current matches.
            foreach (var node in _pinnedSensorNodes)
            {
                if (!_matchedPinnedSensorNodes.Contains(node))
                {
                    node.IsPinnedToOnScreenDisplay = false;
                }
            }

            var previousPinnedSensorNodes = _pinnedSensorNodes;

            _pinnedSensorNodes        = _matchedPinnedSensorNodes;
            _matchedPinnedSensorNodes = previousPinnedSensorNodes;
            _matchedPinnedSensorNodes.Clear();

            OnPropertyChanged(nameof(HasNoSensors));
        }

        /// <summary>
        /// Detaches session subscriptions, clears pin flags and disposes the dialog service.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _sessions.CollectionChanged -= OnSessionsChanged;

            // Detach the property-change handler from each session and unregister its display viewer if registered.
            foreach (var session in _sessions)
            {
                session.PropertyChanged -= OnSessionPropertyChanged;

                if (_registeredSessions.Remove(session))
                {
                    session.UnregisterOnScreenDisplayViewer();
                }
            }

            // Clear the display pin flag on each tracked sensor node.
            foreach (var node in _pinnedSensorNodes)
            {
                node.IsPinnedToOnScreenDisplay = false;
            }

            _pinnedSensorNodes.Clear();
            _matchedPinnedSensorNodes.Clear();

            _settingsDialogService?.Dispose();
            OpenSettingsCommand.NotifyCanExecuteChanged();
        }

        #endregion

        #region Private

        /// <summary>
        /// Invokes the configured settings dialog service with this view model.
        /// </summary>
        private void OpenSettings()
        {
            if (!_disposed)
            {
                _settingsDialogService?.Show(this);
            }
        }

        /// <summary>
        /// Returns whether a live sensor can be pinned to the display.
        /// </summary>
        /// <param name="node">The selected hardware-tree node.</param>
        /// <returns>Whether the node identifies a live sensor.</returns>
        private bool CanPinSensor(HardwareTreeNodeViewModel node)
        {
            return node != null && !string.IsNullOrWhiteSpace(node.SensorID)
                && SelectedSession?.IsLive == true;
        }

        /// <summary>
        /// Searches a hardware tree for a sensor with matching identifiers.
        /// </summary>
        /// <param name="nodes">The tree nodes to search.</param>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <returns>The matching sensor node, or <see langword="null"/>.</returns>
        private static HardwareTreeNodeViewModel FindSensor(
            IEnumerable<HardwareTreeNodeViewModel> nodes,
            string hardwareID,
            string sensorID)
        {
            // Search each node and its descendants for the requested sensor identifiers.
            foreach (var node in nodes)
            {
                if (string.Equals(node.SensorHardwareID, hardwareID, StringComparison.OrdinalIgnoreCase)
                 && string.Equals(node.SensorID        , sensorID  , StringComparison.OrdinalIgnoreCase))
                {
                    return node;
                }

                var child = FindSensor(node.Children, hardwareID, sensorID);

                if (child != null)
                {
                    return child;
                }
            }

            return null;
        }

        /// <summary>
        /// Searches a hardware tree for a device identifier.
        /// </summary>
        /// <param name="nodes">The tree nodes to search.</param>
        /// <param name="hardwareID">The device identifier.</param>
        /// <returns>The matching hardware node, or <see langword="null"/>.</returns>
        private static HardwareTreeNodeViewModel FindHardware(IEnumerable<HardwareTreeNodeViewModel> nodes, string hardwareID)
        {
            // Search hardware nodes and their descendants for the requested device.
            foreach (var node in nodes)
            {
                if (string.Equals(node.HardwareID, hardwareID, StringComparison.OrdinalIgnoreCase))
                {
                    return node;
                }

                var child = FindHardware(node.Children, hardwareID);

                if (child != null)
                {
                    return child;
                }
            }

            return null;
        }

        /// <summary>
        /// Observes added and removed connection sessions.
        /// </summary>
        /// <param name="sender">The session collection.</param>
        /// <param name="e">The collection change.</param>
        private void OnSessionsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                // Unsubscribe each connection removed from the session collection.
                foreach (HardwareMonitorSessionViewModel session in e.OldItems)
                {
                    session.PropertyChanged -= OnSessionPropertyChanged;

                    if (_registeredSessions.Remove(session))
                    {
                        session.UnregisterOnScreenDisplayViewer();
                    }
                }
            }

            if (e.NewItems != null)
            {
                // Subscribe to each connection added to the session collection.
                foreach (HardwareMonitorSessionViewModel session in e.NewItems)
                {
                    session.PropertyChanged += OnSessionPropertyChanged;
                }
            }

            UpdateRegistrations();
            RefreshRows();
        }

        /// <summary>
        /// Refreshes display rows after a connection value or status changes.
        /// </summary>
        /// <param name="sender">The changed connection session.</param>
        /// <param name="e">The changed session property.</param>
        private void OnSessionPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(HardwareMonitorSessionViewModel.HardwareTreeRevision)
             || e.PropertyName == nameof(HardwareMonitorSessionViewModel.IsConnected         )
             || e.PropertyName == nameof(HardwareMonitorSessionViewModel.DisplayName         ))
            {
                RefreshRows();
            }
        }

        /// <summary>
        /// Pins a sensor from the selected live connection.
        /// </summary>
        /// <param name="node">The sensor node to pin.</param>
        private void PinSensor(HardwareTreeNodeViewModel node)
        {
            if (!CanPinSensor(node))
            {
                return;
            }

            var session = SelectedSession;

            if (FindPinnedSensor(session.ID, node) != null)
            {
                IsEnabled = true;

                return;
            }

            AddSensorPin(session, node);
        }

        /// <summary>
        /// Adds or removes a pin for a sensor in the selected live connection.
        /// </summary>
        /// <param name="node">The sensor node whose pin is toggled.</param>
        private void ToggleSensorPin(HardwareTreeNodeViewModel node)
        {
            if (!CanPinSensor(node))
            {
                return;
            }

            var session = SelectedSession;
            var pin     = FindPinnedSensor(session.ID, node);

            if (pin == null)
            {
                AddSensorPin(session, node);
            }
            else
            {
                RemoveSensorPin(pin);
            }
        }

        /// <summary>
        /// Finds a saved pin by connection, hardware and sensor identifier.
        /// </summary>
        /// <param name="connectionID">The connection identifier.</param>
        /// <param name="node">The sensor node to match.</param>
        /// <returns>The matching pin, or <see langword="null"/>.</returns>
        private OnScreenDisplaySensorReference FindPinnedSensor(string connectionID, HardwareTreeNodeViewModel node)
        {
            return _settings.OnScreenDisplay.Sensors.FirstOrDefault(reference => reference != null
                && string.Equals(reference.ConnectionID, connectionID         , StringComparison.OrdinalIgnoreCase)
                && string.Equals(reference.HardwareID  , node.SensorHardwareID, StringComparison.OrdinalIgnoreCase)
                && string.Equals(reference.SensorID    , node.SensorID        , StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Saves a sensor pin. Enables the display and refreshes its rows.
        /// </summary>
        /// <param name="session">The connection supplying the sensor.</param>
        /// <param name="node">The sensor node to pin.</param>
        private void AddSensorPin(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel node)
        {
            var hardware = FindHardware(session.Hardware, node.SensorHardwareID);

            _settings.OnScreenDisplay.Sensors.Add(new OnScreenDisplaySensorReference
            {
                ConnectionID = session.ID,
                HardwareID   = node.SensorHardwareID,
                SensorID     = node.SensorID,
                SensorName   = node.Name,
                HardwareName = hardware?.Name ?? node.SensorHardwareID,
                HardwareKind = hardware?.HardwareKind ?? HardwareKind.Unknown,
            });

            _settings.OnScreenDisplay.IsEnabled = true;

            UpdateRegistrations();
            RefreshRows();

            OnPropertyChanged(nameof(IsEnabled));
            OnPropertyChanged(nameof(IsVisible));

            _settingsStore.Save(_settings);
        }

        /// <summary>
        /// Removes a sensor from the saved display list.
        /// </summary>
        /// <param name="row">The pinned sensor row to remove.</param>
        private void RemoveSensor(OnScreenDisplaySensorRow row)
        {
            RemoveSensorPin(row?.Reference);
        }

        /// <summary>
        /// Removes a saved pin. Refreshes the display rows when the pin is removed.
        /// </summary>
        /// <param name="reference">The pin to remove, or <see langword="null"/>.</param>
        private void RemoveSensorPin(OnScreenDisplaySensorReference reference)
        {
            if (reference == null || !_settings.OnScreenDisplay.Sensors.Remove(reference))
            {
                return;
            }

            UpdateRegistrations();
            RefreshRows();

            OnPropertyChanged(nameof(IsVisible));
            _settingsStore.Save(_settings);
        }

        /// <summary>
        /// Registers visible pinned connections for normal-rate sensor delivery.
        /// </summary>
        private void UpdateRegistrations()
        {
            // Match each live connection to the enabled display's pinned sensor references.
            foreach (var session in _sessions)
            {
                var shouldRegister = IsVisible && session.IsLive
                    && _settings.OnScreenDisplay.Sensors.Any(reference =>
                        string.Equals(reference.ConnectionID, session.ID, StringComparison.OrdinalIgnoreCase));

                if (shouldRegister && _registeredSessions.Add(session))
                {
                    session.RegisterOnScreenDisplayViewer();
                }
                else if (!shouldRegister && _registeredSessions.Remove(session))
                {
                    session.UnregisterOnScreenDisplayViewer();
                }
            }
        }

        #endregion
    }
}
