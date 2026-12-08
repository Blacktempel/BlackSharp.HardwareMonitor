// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using System.Globalization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.Updater.Tests
{
    /// <summary>
    /// Verifies the failure exit code of a noninteractive invocation.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class UpdaterProgramTests
    {
        #region Public

        /// <summary>
        /// Verifies that an invalid unattended update returns an error exit code and applies the requested language.
        /// </summary>
        [TestMethod]
        public void InvalidUnattendedInvocationReturnsAnErrorCode()
        {
            // Arrange
            var currentCulture   = CultureInfo.CurrentCulture;
            var currentUICulture = CultureInfo.CurrentUICulture;
            var defaultCulture   = CultureInfo.DefaultThreadCurrentCulture;
            var defaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
            var resourceCulture  = LanguageResources.Culture;

            try
            {
                // Act
                var exitCode = Program.Main(
                [
                    UpdateCommandLine.StartRemoteUpdateArg,
                    UpdateCommandLine.SkipUserOptOutArg,
                    UpdateCommandLine.RemoteUpdateJobIDArg + "=incomplete-job",
                    UpdateCommandLine.LanguageArg + "=de-DE",
                ]);

                // Assert
                Assert.AreEqual(1, exitCode);
                Assert.AreEqual("de-DE", CultureInfo.CurrentUICulture.Name);
                Assert.AreEqual("de-DE", LanguageResources.Culture?.Name);
            }
            finally
            {
                CultureInfo.DefaultThreadCurrentCulture   = defaultCulture;
                CultureInfo.DefaultThreadCurrentUICulture = defaultUICulture;
                CultureInfo.CurrentCulture                = currentCulture;
                CultureInfo.CurrentUICulture              = currentUICulture;

                LanguageResources.Culture = resourceCulture;
            }
        }

        #endregion
    }
}
