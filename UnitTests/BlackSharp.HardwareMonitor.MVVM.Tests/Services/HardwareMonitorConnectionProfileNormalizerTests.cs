// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies persisted connection-profile normalization boundaries.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorConnectionProfileNormalizerTests
    {
        #region Public

        /// <summary>
        /// Verifies missing nested options and invalid intervals are replaced by usable defaults.
        /// </summary>
        [TestMethod]
        public void Normalize_RepairsMissingAndInvalidOptions()
        {
            // Arrange
            var profile = new HardwareMonitorConnectionProfile
            {
                ConnectionOptions   = null,
                SubscriptionOptions = null,
            };

            // Act and assert
            Assert.IsTrue(HardwareMonitorConnectionProfileNormalizer.Normalize(profile));

            Assert.IsNotNull(profile.ConnectionOptions);
            Assert.IsNotNull(profile.SubscriptionOptions);
            Assert.IsNotNull(profile.SubscriptionOptions.HardwareOptions);

            Assert.AreEqual(
                HardwareMonitorConnectionOptions.DefaultMaximumConnectionAttempts,
                profile.ConnectionOptions.MaximumConnectionAttempts);

            Assert.IsFalse(HardwareMonitorConnectionProfileNormalizer.Normalize(profile));

            Assert.ThrowsExactly<ArgumentNullException>(() =>
                HardwareMonitorConnectionProfileNormalizer.Normalize(null));
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                HardwareMonitorConnectionProfileNormalizer.GetSubscriptionOptions(null));
        }

        /// <summary>
        /// Checks how normalization handles intervals outside the supported range.
        /// Cloning the subscription options preserves their values in a separate instance.
        /// </summary>
        [TestMethod]
        public void Normalize_ClampsSubscriptionIntervals()
        {
            // Arrange
            var profile = CreateProfile(
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(1),
                0,
                null);

            // Act and assert
            Assert.IsTrue(HardwareMonitorConnectionProfileNormalizer.Normalize(profile));

            Assert.AreEqual(HardwareMonitorSettings.DefaultUpdateInterval, profile.SubscriptionOptions.UpdateInterval     );
            Assert.AreEqual(HardwareMonitorSettings.DefaultUpdateInterval, profile.SubscriptionOptions.RediscoveryInterval);

            profile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval      = HardwareMonitorProtocolDefaults.MaximumDeliveryInterval + TimeSpan.FromSeconds(1),
                RediscoveryInterval = HardwareMonitorConnectionProfileNormalizer.MaximumRediscoveryInterval
                                    + TimeSpan.FromSeconds(1),
            };

            Assert.IsTrue(HardwareMonitorConnectionProfileNormalizer.Normalize(profile));

            Assert.AreEqual(HardwareMonitorProtocolDefaults.MaximumDeliveryInterval, profile.SubscriptionOptions.UpdateInterval);
            Assert.AreEqual(
                HardwareMonitorConnectionProfileNormalizer.MaximumRediscoveryInterval,
                profile.SubscriptionOptions.RediscoveryInterval);

            profile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval      = TimeSpan.FromMilliseconds(50),
                RediscoveryInterval = TimeSpan.FromMilliseconds(75),
            };

            var clone = HardwareMonitorConnectionProfileNormalizer.GetSubscriptionOptions(profile);

            Assert.AreNotSame(profile.SubscriptionOptions, clone);

            Assert.AreEqual(
                HardwareMonitorConnectionProfileNormalizer.MinimumRediscoveryInterval,
                clone.RediscoveryInterval);

            profile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval      = TimeSpan.FromSeconds(1),
                RediscoveryInterval = TimeSpan.Zero,
            };

            Assert.IsTrue(HardwareMonitorConnectionProfileNormalizer.Normalize(profile));

            Assert.IsNull(profile.SubscriptionOptions.RediscoveryInterval);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a connection profile with explicit boundary-test values.
        /// </summary>
        private static HardwareMonitorConnectionProfile CreateProfile(
            TimeSpan updateInterval,
            TimeSpan? rediscoveryInterval,
            int maximumConnectionAttempts,
            HardwareMonitorHardwareOptions hardwareOptions)
        {
            return new HardwareMonitorConnectionProfile
            {
                ConnectionOptions = new HardwareMonitorConnectionOptions
                {
                    MaximumConnectionAttempts = maximumConnectionAttempts,
                },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                {
                    UpdateInterval      = updateInterval,
                    RediscoveryInterval = rediscoveryInterval,
                    HardwareOptions     = hardwareOptions,
                },
            };
        }

        #endregion
    }
}
