// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Presents the one-time choice between local and remote hardware monitoring.
    /// </summary>
    public interface IInitialConnectionDialogService
    {
        /// <summary>
        /// Shows the initial connection choice.
        /// </summary>
        /// <returns>The selected mode, or <see langword="null"/> when the dialog was closed.</returns>
        Task<InitialConnectionMode?> ShowAsync();
    }
}
