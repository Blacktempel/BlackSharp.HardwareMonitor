// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Contracts.Tests.Updates
{
    /// <summary>
    /// Verifies the behavior of hardware monitor update defaults.
    /// </summary>
    [TestClass]
    public class HardwareMonitorUpdateDefaultsTests
    {
        #region Public

        /// <summary>
        /// Verifies the external executable names.
        /// </summary>
        [TestMethod]
        public void ExecutableNames()
        {
            // Act
            var expectedExtension = PlatformOperatingSystem.IsWindows() ? ".exe" : string.Empty;

            // Assert
            Assert.AreEqual(
                "MOSAIC" + expectedExtension,
                HardwareMonitorUpdateDefaults.ApplicationExecutableName);
            Assert.AreEqual(
                "BlackSharp.HardwareMonitor.Service" + expectedExtension,
                HardwareMonitorUpdateDefaults.ServiceExecutableName);
            Assert.AreEqual(
                "BlackSharp.HardwareMonitor.Updater" + expectedExtension,
                HardwareMonitorUpdateDefaults.UpdaterExecutableName);
            Assert.AreEqual(
                "BlackSharp.HardwareMonitor.Tray" + expectedExtension,
                HardwareMonitorUpdateDefaults.TrayExecutableName);
        }

        #endregion
    }
}
