// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for hardware monitor settings store operations.
    /// </summary>
    public interface IHardwareMonitorSettingsStore
    {
        #region Public

        /// <summary>
        /// Processes save for the hardware monitor settings store component.
        /// </summary>
        /// <param name="settings">The settings used by the operation.</param>
        void Save(HardwareMonitorSettings settings);

        #endregion
    }
}
