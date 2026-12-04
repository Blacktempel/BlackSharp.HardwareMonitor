// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Hosting;

namespace BlackSharp.HardwareMonitor.Service.Startup
{
    /// <summary>
    /// Disables unsafe saved boot commands.
    /// </summary>
    internal static class HardwareMonitorStartupPolicy
    {
        #region Internal

        /// <summary>
        /// Applies the saved startup preference and removes registrations rejected by the deployment trust policy.
        /// </summary>
        /// <param name="registration">The platform registration implementation.</param>
        /// <param name="options">The options containing the saved startup preference.</param>
        /// <param name="persistence">Saves the cleared preference when an unsafe registration is rejected.</param>
        /// <returns>The registration rejection, or <see langword="null"/> if the preference was applied.</returns>
        /// <remarks>
        /// Removal failures propagate after clearing and persisting the saved preference so startup cannot fail silently.
        /// </remarks>
        internal static UnauthorizedAccessException Apply(
            IHardwareMonitorServiceStartupPriorityRegistration registration,
            HardwareMonitorServiceOptions options,
            IHardwareMonitorServiceOptionsPersistence persistence)
        {
            try
            {
                registration.SetEnabled(
                    options.StartWithOperatingSystem, options.ConfigurationPath, options.ServiceStartupPriority);

                return null;
            }
            catch (UnauthorizedAccessException exception) when (options.StartWithOperatingSystem)
            {
                try
                {
                    // Also remove a boot command left by an older version that did not validate the installation.
                    registration.SetEnabled(false, options.ConfigurationPath, options.ServiceStartupPriority);
                }
                finally
                {
                    options.StartWithOperatingSystem = false;

                    persistence.Save(options);
                }

                return exception;
            }
        }

        #endregion
    }
}
