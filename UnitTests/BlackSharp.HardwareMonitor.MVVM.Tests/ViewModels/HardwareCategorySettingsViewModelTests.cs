// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies editable hardware-category settings rows.
    /// </summary>
    [TestClass]
    public sealed class HardwareCategorySettingsViewModelTests
    {
        /// <summary>
        /// Verifies that changing hardware selection leaves both configured intervals intact.
        /// </summary>
        [TestMethod]
        public void HardwareSelectionAndIntervalsRemainIndependent()
        {
            // Arrange
            var polling = new HardwareCategoryIntervalSettingsViewModel(
                TimeSpan.FromMilliseconds(250),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromSeconds(60),
                true,
                string.Empty,
                string.Empty);

            var rediscovery = new HardwareCategoryIntervalSettingsViewModel(
                TimeSpan.FromSeconds(8),
                TimeSpan.FromSeconds(4),
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromSeconds(60),
                true,
                string.Empty,
                string.Empty);

            var viewModel = new HardwareCategorySettingsViewModel(
                HardwareKind.GPU,
                null,
                true,
                true,
                polling,
                rediscovery);

            // Act
            viewModel.IsHardwareEnabled = false;

            // Assert
            Assert.AreEqual(HardwareKind.GPU, viewModel.HardwareKind);
            Assert.AreEqual(string.Empty, viewModel.DisplayName);

            Assert.IsTrue(viewModel.CanChangeHardwareSelection);
            Assert.IsFalse(viewModel.IsHardwareEnabled);

            Assert.AreEqual(TimeSpan.FromMilliseconds(250), viewModel.Polling.GetInterval());
            Assert.AreEqual(TimeSpan.FromSeconds(8), viewModel.Rediscovery.GetInterval());
        }

        /// <summary>
        /// Verifies that switching to the default preserves the custom interval.
        /// </summary>
        [TestMethod]
        public void IntervalRestoresCustomValueAfterDefaultChanges()
        {
            // Arrange
            var viewModel = new HardwareCategoryIntervalSettingsViewModel(
                TimeSpan.FromMilliseconds(250),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromSeconds(60),
                true,
                string.Empty,
                string.Empty);

            // Act
            viewModel.UseDefaultInterval = true;
            viewModel.UpdateDefaultInterval(TimeSpan.FromMilliseconds(750));

            var inheritedValue        = viewModel.IntervalMilliseconds;
            var inheritedOverride     = viewModel.GetInterval();
            var canEditInheritedValue = viewModel.CanEditCustomInterval;

            viewModel.UseDefaultInterval = false;

            // Assert
            Assert.AreEqual(750m, inheritedValue);
            Assert.IsNull(inheritedOverride);
            Assert.IsFalse(canEditInheritedValue);

            Assert.AreEqual(250m, viewModel.IntervalMilliseconds);
            Assert.AreEqual(TimeSpan.FromMilliseconds(250), viewModel.GetInterval());

            Assert.IsTrue(viewModel.CanEditCustomInterval);
        }
    }
}
