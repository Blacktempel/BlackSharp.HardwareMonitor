// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Provides the hardware monitor connection profile normalizer implementation used by the hardware monitoring
    /// system.
    /// </summary>
    internal static class HardwareMonitorConnectionProfileNormalizer
    {
        #region Fields

        /// <summary>
        /// Stores the shared maximum rediscovery interval state used across component instances.
        /// </summary>
        internal static readonly TimeSpan MaximumRediscoveryInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1D);

        /// <summary>
        /// Stores the shared minimum rediscovery interval state used across component instances.
        /// </summary>
        internal static readonly TimeSpan MinimumRediscoveryInterval = TimeSpan.FromMilliseconds(100);

        #endregion

        #region Public

        /// <summary>
        /// Processes normalize for the hardware monitor connection profile normalizer component.
        /// </summary>
        /// <param name="profile">The hardware or device profile that controls interpretation of the data.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool Normalize(HardwareMonitorConnectionProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);

            bool changed = false;

            // Every profile must expose complete transport and subscription objects before it reaches the client.
            if (profile.ConnectionOptions == null)
            {
                profile.ConnectionOptions = new HardwareMonitorConnectionOptions();
                changed                   = true;
            }

            if (profile.ConnectionOptions.MaximumConnectionAttempts < 1)
            {
                profile.ConnectionOptions.MaximumConnectionAttempts = HardwareMonitorConnectionOptions.DefaultMaximumConnectionAttempts;
                changed = true;
            }

            if (profile.SubscriptionOptions == null)
            {
                profile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions();
                changed                     = true;
            }

            var subscriptionOptions = profile.SubscriptionOptions;
            var updateInterval      = NormalizeUpdateInterval(subscriptionOptions.UpdateInterval);
            var rediscoveryInterval = NormalizeRediscoveryInterval(subscriptionOptions.RediscoveryInterval, updateInterval);
            var hardwareOptions     = HardwareMonitorHardwareOptions.CloneOrDefault(subscriptionOptions.HardwareOptions);

            if (subscriptionOptions.UpdateInterval != updateInterval
             || subscriptionOptions.RediscoveryInterval != rediscoveryInterval
             || subscriptionOptions.HardwareOptions == null)
            {
                profile.SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                {
                    UpdateMode           = subscriptionOptions.UpdateMode,
                    UpdateInterval       = updateInterval,
                    RediscoveryInterval  = rediscoveryInterval,
                    IncludeHiddenSensors = subscriptionOptions.IncludeHiddenSensors,
                    HardwareOptions      = hardwareOptions,
                };

                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Retrieves subscription options.
        /// </summary>
        /// <param name="profile">The hardware or device profile that controls interpretation of the data.</param>
        /// <returns>The requested subscription options.</returns>
        public static HardwareMonitorSubscriptionOptions GetSubscriptionOptions(HardwareMonitorConnectionProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);

            Normalize(profile);

            return profile.SubscriptionOptions.Clone();
        }

        #endregion

        #region Private

        /// <summary>
        /// Normalizes rediscovery interval.
        /// </summary>
        /// <param name="interval">The interval used by the operation.</param>
        /// <param name="updateInterval">The update interval used by the operation.</param>
        /// <returns>The normalized rediscovery interval value.</returns>
        private static TimeSpan? NormalizeRediscoveryInterval(TimeSpan? interval, TimeSpan updateInterval)
        {
            if (!interval.HasValue || interval.Value <= TimeSpan.Zero)
            {
                return null;
            }

            var minimumInterval = updateInterval > MinimumRediscoveryInterval
                ? updateInterval
                : MinimumRediscoveryInterval;

            // Apply the minimum interval derived from polling and the maximum rediscovery interval.
            if (interval.Value < minimumInterval)
            {
                return minimumInterval;
            }

            if (interval.Value > MaximumRediscoveryInterval)
            {
                return MaximumRediscoveryInterval;
            }

            return interval.Value;
        }

        /// <summary>
        /// Normalizes update interval.
        /// </summary>
        /// <param name="interval">The interval used by the operation.</param>
        /// <returns>The normalized update interval value.</returns>
        private static TimeSpan NormalizeUpdateInterval(TimeSpan interval)
        {
            if (interval <= TimeSpan.Zero)
            {
                return HardwareMonitorSettings.DefaultUpdateInterval;
            }

            if (interval > HardwareMonitorProtocolDefaults.MaximumDeliveryInterval)
            {
                return HardwareMonitorProtocolDefaults.MaximumDeliveryInterval;
            }

            return interval;
        }

        #endregion
    }
}
