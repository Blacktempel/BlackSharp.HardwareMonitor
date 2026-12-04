// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Opens sensor history windows owned by the main Avalonia window.
    /// </summary>
    internal sealed class AvaloniaSensorHistoryDialogService : ISensorHistoryDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes the service with the window that owns history graphs.
        /// </summary>
        /// <param name="owner">The main application window.</param>
        /// <param name="exceptionLogWriter">The writer for exceptions handled by history windows.</param>
        public AvaloniaSensorHistoryDialogService(Window owner, HardwareMonitorExceptionLogWriter exceptionLogWriter)
        {
            _owner              = owner ?? throw new ArgumentNullException(nameof(owner));
            _exceptionLogWriter = exceptionLogWriter ?? throw new ArgumentNullException(nameof(exceptionLogWriter));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Owns the nonmodal graph windows opened by this service.
        /// </summary>
        private readonly Window _owner;

        /// <summary>
        /// Writes handled exceptions from history windows.
        /// </summary>
        private readonly HardwareMonitorExceptionLogWriter _exceptionLogWriter;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Show(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(sensor);

            var window = new SensorHistoryWindow(session, sensor) { ExceptionLogWriter = _exceptionLogWriter };
            window.Show(_owner);
        }

        #endregion
    }
}
