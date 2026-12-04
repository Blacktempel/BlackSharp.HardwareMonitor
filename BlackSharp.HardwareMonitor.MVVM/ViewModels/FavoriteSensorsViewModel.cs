// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Manages favorite sensors across live connection profiles.
    /// </summary>
    public sealed class FavoriteSensorsViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Creates rows and commands for the saved favorites.
        /// </summary>
        /// <param name="sessions">The main window's sessions.</param>
        /// <param name="settings">The settings containing the favorite references.</param>
        /// <param name="historyDialog">The service that opens sensor graphs, or <see langword="null"/>.</param>
        internal FavoriteSensorsViewModel(
            ObservableCollectionEx<HardwareMonitorSessionViewModel> sessions,
            HardwareMonitorSettings settings,
            ISensorHistoryDialogService historyDialog)
        {
            _sessions        = sessions;
            _settings        = settings;
            _historyDialog   = historyDialog;

            _settings.FavoriteSensors ??= new List<FavoriteSensorReference>();

            _settings.FavoriteSensors.RemoveAll(reference => reference == null
                || string.IsNullOrWhiteSpace(reference.ConnectionID)
                || string.IsNullOrWhiteSpace(reference.HardwareID)
                || string.IsNullOrWhiteSpace(reference.SensorID));

            // Create one row for each saved sensor identity.
            foreach (var reference in _settings.FavoriteSensors)
            {
                if (FindRow(reference.ConnectionID, reference.HardwareID, reference.SensorID) == null)
                {
                    AddRow(reference);
                }
            }

            ShowHardwareCommand   = new RelayCommand(() => IsVisible = false);
            ShowFavoritesCommand  = new RelayCommand(() => IsVisible = true);
            ToggleSensorCommand   = new RelayCommand<HardwareTreeNodeViewModel>(ToggleSensor);
            RemoveFavoriteCommand = new RelayCommand<FavoriteSensorRowViewModel>(RemoveFavorite);
            OpenHistoryCommand    = new RelayCommand<FavoriteSensorRowViewModel>(OpenHistory);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Limits how often recent samples are copied for each favorite.
        /// </summary>
        private static readonly TimeSpan HistoryRefreshInterval = TimeSpan.FromSeconds(2);

        /// <summary>
        /// Contains the available connection sessions.
        /// </summary>
        private readonly ObservableCollectionEx<HardwareMonitorSessionViewModel> _sessions;

        /// <summary>
        /// Stores the favorite references and the preferred temperature unit.
        /// </summary>
        private readonly HardwareMonitorSettings _settings;

        /// <summary>
        /// Opens history for a live sensor.
        /// </summary>
        private readonly ISensorHistoryDialogService _historyDialog;

        private bool _isVisible;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the session whose tree supplies sensors to favorite commands.
        /// </summary>
        internal HardwareMonitorSessionViewModel SelectedSession { get; set; }

        /// <summary>
        /// Gets the favorite sensor rows in their saved order.
        /// </summary>
        public ObservableCollectionEx<FavoriteSensorRowViewModel> Rows { get; } = new();

        /// <summary>
        /// Gets whether there are no favorite sensor rows.
        /// </summary>
        public bool IsEmpty => Rows.Count == 0;

        /// <summary>
        /// Gets whether the hardware and favorites selector is visible.
        /// </summary>
        public bool CanSwitchViews => IsVisible || _sessions.Count > 0 || !IsEmpty;

        /// <summary>
        /// Gets whether the favorites view is selected.
        /// </summary>
        public bool IsVisible
        {
            get => _isVisible;
            private set
            {
                if (SetField(ref _isVisible, value))
                {
                    RefreshConnections();
                }
            }
        }

        /// <summary>
        /// Gets the command that selects the hardware tree.
        /// </summary>
        public IRelayCommand ShowHardwareCommand { get; }

        /// <summary>
        /// Gets the command that selects the favorites list.
        /// </summary>
        public IRelayCommand ShowFavoritesCommand { get; }

        /// <summary>
        /// Gets the command that adds or removes a sensor from the selected live session.
        /// </summary>
        public IRelayCommand<HardwareTreeNodeViewModel> ToggleSensorCommand { get; }

        /// <summary>
        /// Gets the command that removes a favorite row.
        /// </summary>
        public IRelayCommand<FavoriteSensorRowViewModel> RemoveFavoriteCommand { get; }

        /// <summary>
        /// Gets the command that opens the favorite's history in its connection.
        /// </summary>
        public IRelayCommand<FavoriteSensorRowViewModel> OpenHistoryCommand { get; }

        #endregion

        #region Internal

        /// <summary>
        /// Resolves a live favorite to its connection and sensor node.
        /// </summary>
        /// <param name="row">The favorite to resolve, or null.</param>
        /// <param name="session">The connected session when the sensor is found.</param>
        /// <param name="sensor">The sensor node when found.</param>
        /// <returns>Whether the favorite has a node in a connected session.</returns>
        internal bool TryResolveSensor(FavoriteSensorRowViewModel row,
            out HardwareMonitorSessionViewModel session, out HardwareTreeNodeViewModel sensor)
        {
            session = null;
            sensor  = null;

            if (row?.HasLiveSensor != true || !Rows.Contains(row))
            {
                return false;
            }

            var source = FindSession(row.Reference.ConnectionID);
            if (source?.IsConnected != true)
            {
                return false;
            }

            source.ApplyPendingHardwareTree();

            sensor = FindTreeSensor(source, row.Reference);
            if (sensor == null)
            {
                return false;
            }

            session = source;
            return true;
        }

        /// <summary>
        /// Updates availability and readings for favorites across all sessions.
        /// </summary>
        internal void RefreshConnections()
        {
            OnPropertyChanged(nameof(CanSwitchViews));

            if (!IsVisible)
            {
                return;
            }

            var nowUtc = DateTime.UtcNow;

            // Match each favorite row to its connection and refresh its reading.
            foreach (var row in Rows)
            {
                RefreshRow(row, FindSession(row.Reference.ConnectionID), nowUtc);
            }
        }

        /// <summary>
        /// Updates favorite readings for one live session.
        /// </summary>
        /// <param name="session">The updated session.</param>
        internal void RefreshSession(HardwareMonitorSessionViewModel session)
        {
            if (!IsVisible || !session.IsLive)
            {
                return;
            }

            var nowUtc = DateTime.UtcNow;

            // Refresh the rows belonging to the changed connection.
            foreach (var row in Rows)
            {
                if (SameID(row.Reference.ConnectionID, session.ID))
                {
                    RefreshRow(row, session, nowUtc);
                }
            }
        }

        /// <summary>
        /// Marks the favorite sensors present in a session's tree.
        /// </summary>
        /// <param name="session">The session whose tree was populated.</param>
        internal void RefreshTreeMarkers(HardwareMonitorSessionViewModel session)
        {
            if (session?.IsLive != true)
            {
                return;
            }

            // Mark each favorite from this connection that is present in the hardware tree.
            foreach (var row in Rows)
            {
                if (SameID(row.Reference.ConnectionID, session.ID)
                 && FindTreeSensor(session, row.Reference) is { } node)
                {
                    node.IsFavoriteSensor = true;
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Adds a favorite row and tracks changes to its stored alias.
        /// </summary>
        /// <param name="reference">The stored sensor reference.</param>
        /// <returns>The added row.</returns>
        private FavoriteSensorRowViewModel AddRow(FavoriteSensorReference reference)
        {
            var row = new FavoriteSensorRowViewModel(reference);

            row.AliasChanged += OnAliasChanged;
            Rows.Add(row);

            return row;
        }

        /// <summary>
        /// Requests persistence of the edited favorite alias.
        /// </summary>
        /// <param name="sender">The edited favorite row.</param>
        /// <param name="e">The alias change event.</param>
        private void OnAliasChanged(object sender, EventArgs e)
        {
            RequestSave();
        }

        /// <summary>
        /// Adds or removes the selected tree sensor as a favorite.
        /// </summary>
        /// <param name="node">The sensor node from the selected session.</param>
        private void ToggleSensor(HardwareTreeNodeViewModel node)
        {
            var session = SelectedSession;

            if (session?.IsLive != true || node?.CanFavoriteSensor != true)
            {
                return;
            }

            var existing = FindRow(session.ID, node.SensorHardwareID, node.SensorID);

            if (existing != null)
            {
                RemoveFavorite(existing);

                return;
            }

            var reference = new FavoriteSensorReference
            {
                ConnectionID   = session.ID,
                HardwareID     = node.SensorHardwareID,
                SensorID       = node.SensorID,
                ConnectionName = session.DisplayName,
                HardwareName   = node.SensorHardwareID,
                SensorName     = node.Name,
            };

            _settings.FavoriteSensors.Add(reference);

            var row = AddRow(reference);

            RefreshRow(row, session, DateTime.UtcNow);
            node.IsFavoriteSensor = true;

            NotifyRowsChanged();
            RequestSave();
        }

        /// <summary>
        /// Removes a favorite and clears its marker from the owning tree.
        /// </summary>
        /// <param name="row">The favorite row to remove.</param>
        private void RemoveFavorite(FavoriteSensorRowViewModel row)
        {
            if (row == null || !Rows.Remove(row))
            {
                return;
            }

            row.AliasChanged -= OnAliasChanged;

            var reference = row.Reference;

            _settings.FavoriteSensors.RemoveAll(item => SameID(item.ConnectionID, reference.ConnectionID)
                && SameID(item.HardwareID, reference.HardwareID)
                && SameID(item.SensorID, reference.SensorID));

            var session = FindSession(reference.ConnectionID);

            if (session != null && FindTreeSensor(session, reference) is { } node)
            {
                node.IsFavoriteSensor = false;
            }

            NotifyRowsChanged();
            RequestSave();
        }

        /// <summary>
        /// Opens the graph for a live favorite using its source session.
        /// </summary>
        /// <param name="row">The favorite whose graph is requested.</param>
        private void OpenHistory(FavoriteSensorRowViewModel row)
        {
            if (_historyDialog != null
             && TryResolveSensor(row, out var session, out var sensor)
             && session.SensorHistory != null
             && sensor.CanShowSensorHistory)
            {
                _historyDialog.Show(session, sensor);
            }
        }

        /// <summary>
        /// Notifies the host that a favorite change needs a save.
        /// </summary>
        private void RequestSave()
        {
            SaveRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Updates one favorite from its session's latest snapshot and history.
        /// </summary>
        /// <param name="row">The favorite to update.</param>
        /// <param name="session">The owning session, or <see langword="null"/>.</param>
        /// <param name="nowUtc">The UTC time of the refresh.</param>
        private void RefreshRow(FavoriteSensorRowViewModel row, HardwareMonitorSessionViewModel session, DateTime nowUtc)
        {
            var isConnected = session?.IsConnected == true;

            var hardware = isConnected && session.LatestSnapshot != null
                ? FindHardware(session.LatestSnapshot.Hardware, row.Reference.HardwareID)
                : null;

            var sensor = hardware?.Sensors?.FirstOrDefault(item => SameID(item.SensorID, row.Reference.SensorID));

            row.Update(session?.DisplayName, hardware, sensor, isConnected, _settings.TemperatureUnit);

            if (IsVisible)
            {
                row.UpdateHistory(sensor != null ? session.SensorHistory : null, nowUtc, HistoryRefreshInterval);
            }
        }

        /// <summary>
        /// Finds a live session by connection profile identifier.
        /// </summary>
        /// <param name="connectionID">The connection profile identifier.</param>
        /// <returns>The live session, or <see langword="null"/>.</returns>
        private HardwareMonitorSessionViewModel FindSession(string connectionID)
        {
            return _sessions.FirstOrDefault(session => session.IsLive && SameID(session.ID, connectionID));
        }

        /// <summary>
        /// Finds an existing row by its connection, hardware and sensor identifiers.
        /// </summary>
        /// <param name="connectionID">The connection profile identifier.</param>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <returns>The matching row, or <see langword="null"/>.</returns>
        private FavoriteSensorRowViewModel FindRow(string connectionID, string hardwareID, string sensorID)
        {
            return Rows.FirstOrDefault(row => SameID(row.Reference.ConnectionID, connectionID)
                && SameID(row.Reference.HardwareID, hardwareID)
                && SameID(row.Reference.SensorID, sensorID));
        }

        /// <summary>
        /// Finds the hardware with the specified identifier in the snapshot hierarchy.
        /// </summary>
        /// <param name="items">The hardware at the current level.</param>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <returns>The matching hardware, or <see langword="null"/>.</returns>
        private static HardwareModel FindHardware(IReadOnlyList<HardwareModel> items, string hardwareID)
        {
            // Inspect each device and search its nested hardware for the identifier.
            foreach (var item in items ?? Array.Empty<HardwareModel>())
            {
                if (SameID(item.HardwareID, hardwareID))
                {
                    return item;
                }

                if (FindHardware(item.SubHardware, hardwareID) is { } hardware)
                {
                    return hardware;
                }
            }

            return null;
        }

        /// <summary>
        /// Finds the tree sensor identified by a favorite reference.
        /// </summary>
        /// <param name="session">The owning session.</param>
        /// <param name="reference">The sensor identifiers.</param>
        /// <returns>The sensor node, or <see langword="null"/>.</returns>
        private static HardwareTreeNodeViewModel FindTreeSensor(HardwareMonitorSessionViewModel session, FavoriteSensorReference reference)
        {
            // Look for the sensor in each top-level hardware subtree.
            foreach (var node in session.Hardware)
            {
                if (node.FindSensorNode(reference.HardwareID, reference.SensorID) is { } sensor)
                {
                    return sensor;
                }
            }

            return null;
        }

        /// <summary>
        /// Compares two stable identifiers without regard to case.
        /// </summary>
        /// <param name="left">The first identifier.</param>
        /// <param name="right">The second identifier.</param>
        /// <returns>Whether the identifiers match.</returns>
        private static bool SameID(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Notifies bindings that depend on the number of favorite rows.
        /// </summary>
        private void NotifyRowsChanged()
        {
            OnPropertyChanged(nameof(IsEmpty       ));
            OnPropertyChanged(nameof(CanSwitchViews));
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when a favorite is added, removed or renamed.
        /// </summary>
        public event EventHandler SaveRequested;

        #endregion
    }
}
