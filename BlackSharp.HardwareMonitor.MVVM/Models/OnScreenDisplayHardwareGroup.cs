// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Groups pinned sensor rows under their owning hardware device.
    /// </summary>
    public sealed class OnScreenDisplayHardwareGroup : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Creates a hardware group for one connection.
        /// </summary>
        /// <param name="connectionID">The connection profile identifier.</param>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="hardwareName">The hardware display name.</param>
        /// <param name="hardwareKind">The hardware category.</param>
        public OnScreenDisplayHardwareGroup(string connectionID, string hardwareID, string hardwareName, HardwareKind hardwareKind)
        {
            ConnectionID = connectionID ?? string.Empty;
            HardwareID   = hardwareID   ?? string.Empty;

            _hardwareName = hardwareName ?? string.Empty;
            _hardwareKind = hardwareKind;
        }

        #endregion

        #region Fields

        private string _hardwareName;
        private HardwareKind _hardwareKind;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the connection profile identifier.
        /// </summary>
        public string ConnectionID { get; }

        /// <summary>
        /// Gets the hardware identifier.
        /// </summary>
        public string HardwareID { get; }

        /// <summary>
        /// Gets the hardware display name.
        /// </summary>
        public string HardwareName => _hardwareName;

        /// <summary>
        /// Gets the hardware category used by the icon.
        /// </summary>
        public HardwareKind HardwareKind => _hardwareKind;

        /// <summary>
        /// Gets the pinned sensors belonging to this hardware.
        /// </summary>
        public ObservableCollectionEx<OnScreenDisplaySensorRow> Sensors { get; } = new();

        #endregion

        #region Public

        /// <summary>
        /// Updates the hardware name and category.
        /// </summary>
        /// <param name="hardwareName">The current hardware name.</param>
        /// <param name="hardwareKind">The current hardware category.</param>
        public void Update(string hardwareName, HardwareKind hardwareKind)
        {
            SetField(ref _hardwareName, hardwareName ?? string.Empty, nameof(HardwareName));
            SetField(ref _hardwareKind, hardwareKind, nameof(HardwareKind));
        }

        #endregion
    }
}
