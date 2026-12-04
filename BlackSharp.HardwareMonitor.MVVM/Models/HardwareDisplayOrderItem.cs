// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Represents one locally reorderable hardware category in the settings window.
    /// </summary>
    public sealed class HardwareDisplayOrderItem
    {
        #region Constructor

        /// <summary>
        /// Initializes a hardware category display item.
        /// </summary>
        /// <param name="hardwareKind">The represented hardware category.</param>
        /// <param name="displayName">The localized category name.</param>
        public HardwareDisplayOrderItem(HardwareKind hardwareKind, string displayName)
        {
            HardwareKind = hardwareKind;
            DisplayName  = displayName ?? string.Empty;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the localized category name.
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// Gets the represented hardware category.
        /// </summary>
        public HardwareKind HardwareKind { get; }

        #endregion
    }
}
