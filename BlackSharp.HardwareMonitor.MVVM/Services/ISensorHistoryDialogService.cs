// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Presents live or imported sensor history.
    /// </summary>
    public interface ISensorHistoryDialogService
    {
        #region Public

        /// <summary>
        /// Opens the history of a sensor in the specified connection or imported capture.
        /// </summary>
        /// <param name="session">The connection that owns the history.</param>
        /// <param name="sensor">The sensor whose history is requested.</param>
        void Show(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor);

        #endregion
    }
}
