// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.UI.Services;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies the elevation commands for starting the local service from the tray.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorTrayServiceStarterTests
    {
        #region Public

        /// <summary>
        /// Checks how the tray builds an elevated service command for each platform and launcher type.
        /// </summary>
        /// <param name="isWindows">Whether to construct a Windows elevation command.</param>
        /// <param name="useAssembly">Whether only the managed service assembly is available.</param>
        [DataRow(true, false)]
        [DataRow(true, true)]
        [DataRow(false, false)]
        [DataRow(false, true)]
        [TestMethod]
        public void ElevationPreservesTheLauncherAndConfigurationPath(bool isWindows, bool useAssembly)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("MOSAIC tray launch ");

            try
            {
                var executableBase = HardwareMonitorUpdateDefaults.ServiceExecutableBaseName;
                var fileExtension  = useAssembly ? ".dll" : isWindows ? ".exe" : string.Empty;
                var launcher       = Path.Combine(directory.FullName, executableBase + fileExtension);
                var policyKit      = Path.Combine(directory.FullName, "pkexec");
                var configuration  = Path.Combine(directory.FullName, "service settings.json");

                File.WriteAllText(launcher, string.Empty);
                File.WriteAllText(policyKit, string.Empty);

                // Act
                var command = HardwareMonitorTrayServiceStarter.CreateStartInfo(
                    configuration, directory.FullName, isWindows, !isWindows, policyKit);

                // Assert
                Assert.AreEqual(directory.FullName, command.WorkingDirectory);
                Assert.AreEqual(isWindows, command.UseShellExecute);

                if (isWindows)
                {
                    Assert.AreEqual("runas", command.Verb);
                    Assert.AreEqual(ProcessWindowStyle.Hidden, command.WindowStyle);
                    Assert.AreEqual(useAssembly ? "dotnet" : launcher, command.FileName);
                    Assert.AreEqual((useAssembly ? $"\"{launcher}\" " : string.Empty) + $"--config \"{configuration}\"", command.Arguments);
                }
                else
                {
                    Assert.AreEqual(policyKit, command.FileName);
                    CollectionAssert.AreEqual(
                        useAssembly
                            ? new[] { "dotnet", launcher, "--config", configuration }
                            : new[] { launcher, "--config", configuration },
                        command.ArgumentList.ToArray());
                }
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that missing launch files are distinguished from unsupported platforms.
        /// </summary>
        [TestMethod]
        public void InvalidDeploymentsDoNotProduceAnElevationCommand()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("MOSAIC tray launch ");

            try
            {
                var executable    = Path.Combine(directory.FullName, HardwareMonitorUpdateDefaults.ServiceExecutableBaseName);
                var policyKit      = Path.Combine(directory.FullName, "pkexec");
                var configuration  = Path.Combine(directory.FullName, "service.json");

                // Act and assert
                var missingService = Assert.ThrowsExactly<FileNotFoundException>(() =>
                    HardwareMonitorTrayServiceStarter.CreateStartInfo(configuration, directory.FullName, false, true, policyKit));
                Assert.AreEqual(executable, missingService.FileName);

                File.WriteAllText(executable, string.Empty);

                var missingHelper = Assert.ThrowsExactly<FileNotFoundException>(() =>
                    HardwareMonitorTrayServiceStarter.CreateStartInfo(configuration, directory.FullName, false, true, policyKit));
                Assert.AreEqual(policyKit, missingHelper.FileName);

                Assert.ThrowsExactly<PlatformNotSupportedException>(() =>
                    HardwareMonitorTrayServiceStarter.CreateStartInfo(configuration, directory.FullName, false, false, policyKit));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion
    }
}
