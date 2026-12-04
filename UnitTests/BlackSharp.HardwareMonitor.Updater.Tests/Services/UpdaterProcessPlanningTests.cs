// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies the updater's restart commands and temporary directory eligibility.
    /// </summary>
    [TestClass]
    public sealed class UpdaterProcessPlanningTests
    {
        #region Public

        /// <summary>
        /// Verifies that a managed service restart retains the settings path beside the remote status file.
        /// </summary>
        [TestMethod]
        public void ManagedServiceRestartUsesTheRemoteJobsSettingsDirectory()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var directory    = root.CreateSubdirectory("Installed application").FullName;
                var service      = Path.Combine(directory, HardwareMonitorUpdateDefaults.ServiceAssemblyName);
                var statusFolder = root.CreateSubdirectory("Remote update").FullName;
                var status       = Path.Combine(statusFolder, "status.json");
                File.WriteAllText(service, "service entry");

                // Act
                var command = UpdaterProcessManager.CreateRestartCommand(directory, service, status);
                var local   = UpdaterProcessManager.CreateRestartCommand(directory, service, null);

                // Assert
                Assert.AreEqual("dotnet", command.FileName);
                Assert.AreEqual(directory, command.WorkingDirectory);
                Assert.IsFalse(command.UseShellExecute);
                CollectionAssert.AreEqual(
                    new[] { service, "--config", HardwareMonitorConfigurationPaths.GetServiceSettingsPath(statusFolder) },
                    command.ArgumentList.ToArray());
                CollectionAssert.AreEqual(
                    new[] { service, "--config", HardwareMonitorConfigurationPaths.GetServiceSettingsPath(HardwareMonitorStoragePaths.GetConfigurationDirectory(directory)) },
                    local.ArgumentList.ToArray());
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a missing entry point falls back to the application executable in the installation directory.
        /// </summary>
        [TestMethod]
        public void RestartUsesTheInstalledApplicationWhenTheOriginalEntryPointIsMissing()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var fallback = Path.Combine(root.FullName, HardwareMonitorUpdateDefaults.ApplicationExecutableName);
                File.WriteAllText(fallback, "application entry");

                // Act
                var command = UpdaterProcessManager.CreateRestartCommand(root.FullName, "missing.exe", null);

                // Assert
                Assert.AreEqual(fallback, command.FileName);
                Assert.AreEqual(root.FullName, command.WorkingDirectory);
                Assert.IsFalse(command.UseShellExecute);
                Assert.IsEmpty(command.ArgumentList);
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that Windows cleanup is restricted to a matching direct child of an approved temporary root.
        /// </summary>
        [TestMethod]
        public void WindowsCleanupCommandUsesOnlyApprovedUpdaterCopyPaths()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var userRoot   = root.CreateSubdirectory("Temporary files");
                var sharedRoot = root.CreateSubdirectory("Shared application data");
                var systemRoot = root.CreateSubdirectory("System");
                var otherRoot  = root.CreateSubdirectory("Unrelated");
                var prefix     = HardwareMonitorUpdateDefaults.UpdaterTemporaryDirectoryName + "-";
                var eligible   = prefix + "0123456789abcdef0123456789abcdef";
                var userCopy   = userRoot.CreateSubdirectory(eligible).FullName;
                var sharedCopy = sharedRoot.CreateSubdirectory(eligible).FullName;
                var otherCopy  = otherRoot.CreateSubdirectory(eligible).FullName;
                var badCopy    = userRoot.CreateSubdirectory(prefix + new string('z', 32)).FullName;

                // Act
                var userCommand    = UpdaterProcessManager.CreateWindowsCleanupCommand(userCopy, userRoot.FullName, sharedRoot.FullName, systemRoot.FullName);
                var sharedCommand  = UpdaterProcessManager.CreateWindowsCleanupCommand(sharedCopy, userRoot.FullName, sharedRoot.FullName, systemRoot.FullName);
                var otherCommand   = UpdaterProcessManager.CreateWindowsCleanupCommand(otherCopy, userRoot.FullName, sharedRoot.FullName, systemRoot.FullName);
                var invalidCommand = UpdaterProcessManager.CreateWindowsCleanupCommand(badCopy, userRoot.FullName, sharedRoot.FullName, systemRoot.FullName);

                // Assert
                Assert.IsNotNull(userCommand);
                Assert.IsNotNull(sharedCommand);
                Assert.AreEqual(Path.Combine(systemRoot.FullName, "cmd.exe"), userCommand.FileName);
                Assert.AreEqual(systemRoot.FullName, userCommand.WorkingDirectory);
                Assert.AreEqual(userCopy, userCommand.Environment["BLACKSHARP_UPDATER_CLEANUP_DIRECTORY"]);
                Assert.AreEqual(sharedCopy, sharedCommand.Environment["BLACKSHARP_UPDATER_CLEANUP_DIRECTORY"]);
                Assert.IsFalse(userCommand.UseShellExecute);
                Assert.IsTrue(userCommand.CreateNoWindow);
                Assert.IsNull(otherCommand);
                Assert.IsNull(invalidCommand);
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies the Linux naming requirement independently of actually deleting the selected directory.
        /// </summary>
        [TestMethod]
        public void LinuxCleanupRequiresTheMkdtempNameInTheTemporaryRoot()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var prefix    = HardwareMonitorUpdateDefaults.UpdaterTemporaryDirectoryName + "-";
                var copy      = root.CreateSubdirectory(prefix + "a1B2C3").FullName;
                var invalid   = root.CreateSubdirectory(prefix + "a1B2-3").FullName;
                var otherRoot = root.CreateSubdirectory("Other");
                var nested    = otherRoot.CreateSubdirectory(prefix + "a1B2C3").FullName;

                // Act
                var validCopy = UpdaterProcessManager.IsLinuxUpdaterCopy(copy, root.FullName);
                var badName   = UpdaterProcessManager.IsLinuxUpdaterCopy(invalid, root.FullName);
                var badParent = UpdaterProcessManager.IsLinuxUpdaterCopy(nested, root.FullName);

                // Assert
                Assert.IsTrue(validCopy);
                Assert.IsFalse(badName);
                Assert.IsFalse(badParent);
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that cleanup preserves nested folders even when their names resemble temporary updater copies.
        /// </summary>
        [TestMethod]
        public void CleanupDoesNotRemoveANestedDeployment()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var name = HardwareMonitorUpdateDefaults.UpdaterTemporaryDirectoryName + "-0123456789abcdef0123456789abcdef";
                var deployment = root.CreateSubdirectory(name);
                var sentinel = Path.Combine(deployment.FullName, "must-remain.txt");
                File.WriteAllText(sentinel, "installation");

                // Act
                new UpdaterProcessManager().ScheduleTemporaryDirectoryCleanup(deployment.FullName);

                // Assert
                Assert.AreEqual("installation", File.ReadAllText(sentinel));
            }
            finally
            {
                root.Delete(true);
            }
        }

        #endregion
    }
}
