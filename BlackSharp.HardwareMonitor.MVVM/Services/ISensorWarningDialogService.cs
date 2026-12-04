// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Presents the service warning rules assigned to a live sensor.
    /// </summary>
    public interface ISensorWarningDialogService
    {
        #region Public

        /// <summary>
        /// Opens the warning rule editor for the specified sensor.
        /// </summary>
        /// <param name="session">The live connection containing the sensor.</param>
        /// <param name="sensor">The sensor whose rules are edited.</param>
        /// <returns>A task that completes when the modal editor closes.</returns>
        Task ShowAsync(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor);

        #endregion
    }
}
