// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies the local hardware-category display order.
    /// </summary>
    [TestClass]
    public sealed class HardwareKindDisplayOrderTests
    {
        #region Public

        /// <summary>
        /// Verifies the requested default contains every displayable category exactly once.
        /// </summary>
        [TestMethod]
        public void DefaultOrderContainsEveryDisplayableCategory()
        {
            // Arrange
            HardwareKind[] expected =
            [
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
            ];

            // Act
            var actual = HardwareKindDisplayOrder.Default.ToArray();

            var allKinds = Enum.GetValues<HardwareKind>()
                .Where(kind => kind != HardwareKind.Unknown)
                .ToArray();

            // Assert
            CollectionAssert.AreEqual(expected, actual);

            CollectionAssert.AreEquivalent(allKinds, actual);
        }

        /// <summary>
        /// Checks that normalization keeps the user's leading categories in order and appends the missing categories.
        /// </summary>
        [TestMethod]
        public void NormalizeRetainsValidChoicesAndAppendsMissingCategories()
        {
            // Arrange
            HardwareKind[] requested =
            [
                HardwareKind.Storage,
                HardwareKind.Unknown,
                HardwareKind.Storage,
                (HardwareKind)999,
                HardwareKind.CPU,
            ];

            // Act
            var normalized = HardwareKindDisplayOrder.Normalize(requested);

            // Assert
            Assert.AreEqual(HardwareKind.Storage, normalized[0]);
            Assert.AreEqual(HardwareKind.CPU, normalized[1]);

            Assert.HasCount(HardwareKindDisplayOrder.Default.Count, normalized);

            CollectionAssert.AreEquivalent(HardwareKindDisplayOrder.Default.ToArray(), normalized);

            CollectionAssert.AreEqual(
                HardwareKindDisplayOrder.Default.ToArray(),
                HardwareKindDisplayOrder.Normalize(null));

            Assert.AreEqual(int.MaxValue, HardwareKindDisplayOrder.GetRank(HardwareKind.Unknown, normalized));
        }

        #endregion
    }
}
