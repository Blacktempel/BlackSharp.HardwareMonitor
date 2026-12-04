// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Supplies the sensor and command sources for the open sensor actions menu.
    /// </summary>
    internal sealed class SensorActionsMenuContext
    {
        #region Constructor

        /// <summary>
        /// Initializes a context for a sensor row in the hardware grid.
        /// </summary>
        /// <param name="viewModel">The main-window view model that owns the commands.</param>
        /// <param name="sensor">The sensor targeted by the menu.</param>
        public SensorActionsMenuContext(MainWindowViewModel viewModel, HardwareTreeNodeViewModel sensor)
        {
            ViewModel = viewModel;
            Sensor    = sensor;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the main-window view model that owns the sensor commands.
        /// </summary>
        public MainWindowViewModel ViewModel { get; }

        /// <summary>
        /// Gets the sensor targeted by the menu commands.
        /// </summary>
        public HardwareTreeNodeViewModel Sensor { get; }

        /// <summary>
        /// Gets whether the history command can open this sensor's readings.
        /// </summary>
        public bool CanShowHistory => ViewModel.ShowSensorHistoryCommand.CanExecute(Sensor);

        /// <summary>
        /// Gets whether the warning command can open this sensor's rules.
        /// </summary>
        public bool CanShowWarnings => ViewModel.ShowSensorWarningsCommand.CanExecute(Sensor);

        /// <summary>
        /// Gets whether the sensor can be pinned to the on-screen display.
        /// </summary>
        public bool CanPinOnScreenDisplay => Sensor.CanPinOnScreenDisplay
            && ViewModel.OnScreenDisplay.PinSensorCommand.CanExecute(Sensor);

        /// <summary>
        /// Gets whether the sensor can be added to or removed from favorites.
        /// </summary>
        public bool CanToggleFavorite => Sensor.CanFavoriteSensor
            && ViewModel.Favorites.ToggleSensorCommand.CanExecute(Sensor);

        /// <summary>
        /// Gets whether at least one sensor action can be executed.
        /// </summary>
        public bool HasAvailableActions => CanShowHistory || CanShowWarnings || CanPinOnScreenDisplay || CanToggleFavorite;

        #endregion
    }
}
