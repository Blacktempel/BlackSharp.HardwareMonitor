// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines and validates the local presentation order of hardware categories.
    /// </summary>
    public static class HardwareKindDisplayOrder
    {
        #region Fields

        /// <summary>
        /// Stores the default order independently of service discovery and enum values.
        /// </summary>
        private static readonly IReadOnlyList<HardwareKind> s_default = Array.AsReadOnly(new[]
        {
            HardwareKind.SuperIO,
            HardwareKind.EmbeddedController,
            HardwareKind.CPU,
            HardwareKind.Chipset,
            HardwareKind.GPU,
            HardwareKind.Cooling,
            HardwareKind.Memory,
            HardwareKind.Storage,
            HardwareKind.PSU,
            HardwareKind.PowerMonitor,
            HardwareKind.AuxiliaryController,
            HardwareKind.Battery,
            HardwareKind.UPS,
            HardwareKind.Network,
            HardwareKind.Display,
            HardwareKind.Firmware,
            HardwareKind.ACPI,
            HardwareKind.Other,
        });

        #endregion

        #region Properties

        /// <summary>
        /// Gets the default order of displayable hardware categories.
        /// </summary>
        public static IReadOnlyList<HardwareKind> Default => s_default;

        #endregion

        #region Public

        /// <summary>
        /// Returns the position of a hardware category in the configured order.
        /// </summary>
        /// <param name="hardwareKind">The category to locate.</param>
        /// <param name="order">The local display order.</param>
        /// <returns>The category position, or a position after all known categories.</returns>
        public static int GetRank(HardwareKind hardwareKind, IReadOnlyList<HardwareKind> order)
        {
            if (order != null)
            {
                for (int index = 0; index < order.Count; ++index)
                {
                    if (order[index] == hardwareKind)
                    {
                        return index;
                    }
                }
            }

            return int.MaxValue;
        }

        /// <summary>
        /// Removes invalid or duplicate categories and appends any missing supported categories.
        /// </summary>
        /// <param name="order">The requested order, or <see langword="null"/> for the default.</param>
        /// <returns>A complete independent list of displayable categories.</returns>
        public static List<HardwareKind> Normalize(IEnumerable<HardwareKind> order)
        {
            var remaining = new HashSet<HardwareKind>(s_default);
            var result    = new List<HardwareKind>(s_default.Count);

            if (order != null)
            {
                foreach (var hardwareKind in order)
                {
                    if (remaining.Remove(hardwareKind))
                    {
                        result.Add(hardwareKind);
                    }
                }
            }

            foreach (var hardwareKind in s_default)
            {
                if (remaining.Remove(hardwareKind))
                {
                    result.Add(hardwareKind);
                }
            }

            return result;
        }

        #endregion
    }
}
