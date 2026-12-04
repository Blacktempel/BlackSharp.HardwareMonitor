// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies presentation states for hardware provider discovery results.
    /// </summary>
    [TestClass]
    public sealed class ProviderDetectionStatusViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that missing devices remain neutral and provider failures become warnings.
        /// </summary>
        [TestMethod]
        public void DetectionStatesDistinguishMissingHardwareFromFailures()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var missing = new ProviderDiscoveryStatusModel
            {
                Name                    = "GPU",
                InitializationSucceeded = true,
                DiscoverySucceeded      = true,
            };

            var failed = new ProviderDiscoveryStatusModel
            {
                Name                    = "Storage",
                InitializationSucceeded = true,
                DiscoverySucceeded      = false,
                Error                   = "Access denied.",
            };

            // Act
            var missingRow = new ProviderDetectionStatusViewModel(missing);
            var failedRow  = new ProviderDetectionStatusViewModel(failed);

            // Assert
            Assert.IsTrue(missingRow.IsNeutral);
            Assert.IsFalse(missingRow.IsWarning);
            Assert.IsTrue(failedRow.IsWarning);

            Assert.AreEqual("Access denied.", failedRow.Detail);
        }

        /// <summary>
        /// Verifies that a disabled category is neutral.
        /// </summary>
        [TestMethod]
        public void DisabledCategoryIsNotReportedAsFailure()
        {
            // Arrange
            using var culture = new TemporaryCulture("en-US");

            var disabled = new ProviderDiscoveryStatusModel
            {
                Name       = "GPU",
                IsDisabled = true,
            };

            // Act
            var row = new ProviderDetectionStatusViewModel(disabled);

            // Assert
            Assert.IsTrue(row.IsNeutral);
            Assert.IsFalse(row.IsWarning);
            Assert.IsFalse(string.IsNullOrWhiteSpace(row.Status));
        }

        #endregion
    }
}
