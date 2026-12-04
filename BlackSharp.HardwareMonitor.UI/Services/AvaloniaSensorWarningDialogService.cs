// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Opens sensor warning editors owned by the main Avalonia window.
    /// </summary>
    public sealed class AvaloniaSensorWarningDialogService : ISensorWarningDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes the service with the editor's owner window.
        /// </summary>
        /// <param name="owner">The main application window.</param>
        public AvaloniaSensorWarningDialogService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Owns the warning editors opened by this service.
        /// </summary>
        private readonly Window _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task ShowAsync(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(sensor);

            return new SensorWarningWindow(session, sensor).ShowDialog(_owner);
        }

        #endregion
    }
}
