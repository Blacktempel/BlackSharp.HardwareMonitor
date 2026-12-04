// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Service.Startup;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies the executable and argument selection for the service tray companion.
    /// </summary>
    [TestClass]
    public sealed class TrayStartupCommandTests
    {
        #region Public

        /// <summary>
        /// Verifies that native launch is preferred and managed launch preserves the complete argument vector.
        /// </summary>
        /// <param name="hasNativeLauncher">Whether a native companion file is present.</param>
        [DataRow(true)]
        [DataRow(false)]
        [TestMethod]
        public void TrayCommandSelectsTheAvailableLauncherAndPreservesPaths(bool hasNativeLauncher)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var workingDirectory = directory.CreateSubdirectory("Installation with spaces").FullName;
                var configuration = Path.Combine(directory.FullName, "settings with spaces.json");
                var executableBaseName = HardwareMonitorUpdateDefaults.TrayExecutableBaseName;
                var assembly = Path.Combine(workingDirectory, executableBaseName + ".dll");
                var executable = Path.Combine(workingDirectory, executableBaseName + (PlatformOperatingSystem.IsWindows() ? ".exe" : string.Empty));

                File.WriteAllText(assembly, string.Empty);

                if (hasNativeLauncher)
                {
                    File.WriteAllText(executable, string.Empty);
                }

                // Act
                var found = HardwareMonitorTrayStartupRegistration.TryCreateCommand(
                    workingDirectory, configuration, 36055, !hasNativeLauncher, out var command);

                // Assert
                Assert.IsTrue(found);
                Assert.IsNotNull(command);
                Assert.AreEqual(workingDirectory, command.WorkingDirectory);
                Assert.AreEqual(hasNativeLauncher ? executable : "dotnet", command.ExecutablePath);

                var expectedArguments = hasNativeLauncher
                    ? new[] { "--config", configuration, "--port", "36055", "--tls", "False" }
                    : new[] { assembly, "--config", configuration, "--port", "36055", "--tls", "True" };

                CollectionAssert.AreEqual(expectedArguments, command.Arguments.ToArray());
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a missing installation cannot produce a tray launch command.
        /// </summary>
        [TestMethod]
        public void MissingNativeAndManagedLaunchersDoNotProduceACommand()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var configuration = Path.Combine(directory.FullName, "service.json");

                // Act
                var found = HardwareMonitorTrayStartupRegistration.TryCreateCommand(
                    directory.FullName, configuration, 36055, false, out var command);

                // Assert
                Assert.IsFalse(found);
                Assert.IsNull(command);
                Assert.IsEmpty(directory.GetFileSystemInfos());
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion
    }
}
