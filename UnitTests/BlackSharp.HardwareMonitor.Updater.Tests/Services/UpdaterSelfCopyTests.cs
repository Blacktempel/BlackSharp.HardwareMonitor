// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Updater.Services;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies the copied updater deployment and its failure cleanup.
    /// </summary>
    [TestClass]
    public sealed class UpdaterSelfCopyTests
    {
        #region Public

        /// <summary>
        /// Verifies that the copied updater retains dependencies but leaves user data in place.
        /// </summary>
        [TestMethod]
        public void CreateTemporaryCopyPreservesDeploymentWithoutUserData()
        {
            // Arrange
            var source = Directory.CreateTempSubdirectory();
            string copy = null;

            try
            {
                var executable       = Path.Combine(source.FullName, "Updater.dll");
                var assets           = source.CreateSubdirectory("assets").CreateSubdirectory("en");
                var configuration    = source.CreateSubdirectory(HardwareMonitorStoragePaths.DataDirectoryName.ToUpperInvariant());
                var userSettingsPath = Path.Combine(configuration.FullName, "settings.json");

                File.WriteAllText(executable, "entry");
                File.WriteAllText(Path.Combine(assets.FullName, "resource.txt"), "dependency");
                File.WriteAllText(userSettingsPath, "private settings");

                // Act
                var copiedExecutable = UpdaterSelfCopy.CreateTemporaryCopy(source.FullName, executable);
                copy = Path.GetDirectoryName(copiedExecutable);

                // Assert
                Assert.AreNotEqual(source.FullName, copy);
                Assert.AreEqual("Updater.dll", Path.GetFileName(copiedExecutable));
                Assert.AreEqual("entry", File.ReadAllText(copiedExecutable));
                Assert.AreEqual("dependency", File.ReadAllText(Path.Combine(copy, "assets", "en", "resource.txt")));
                Assert.IsFalse(Directory.Exists(Path.Combine(copy, configuration.Name)));
                Assert.AreEqual("private settings", File.ReadAllText(userSettingsPath));
            }
            finally
            {
                if (copy != null)
                {
                    Directory.Delete(copy, true);
                }

                source.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a failed deployment copy removes the temporary location reported in the error.
        /// </summary>
        [TestMethod]
        public void MissingEntryFileRemovesPrivateCopy()
        {
            // Arrange
            var source = Directory.CreateTempSubdirectory();

            try
            {
                var dependency = Path.Combine(source.FullName, "dependency.dll");
                var executable = Path.Combine(source.FullName, "missing.dll");
                File.WriteAllText(dependency, "dependency");

                // Act and assert
                var error = Assert.ThrowsExactly<FileNotFoundException>(() =>
                    UpdaterSelfCopy.CreateTemporaryCopy(source.FullName, executable));

                // Assert
                Assert.AreEqual("missing.dll", Path.GetFileName(error.FileName));
                Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(error.FileName)));
                Assert.AreEqual("dependency", File.ReadAllText(dependency));
            }
            finally
            {
                source.Delete(true);
            }
        }

        /// <summary>
        /// Verifies the order in which native launchers and the managed assembly are selected.
        /// </summary>
        [TestMethod]
        public void ResolveEntryPointPrefersDeploymentLaunchersOverTheRuntimeHost()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var deployment = root.CreateSubdirectory("Updater").FullName;
                var runtime    = root.CreateSubdirectory("Runtime").FullName;
                var executable = Path.Combine(deployment, "Updater.exe");
                var launcher   = Path.Combine(deployment, "updater");
                var assembly   = Path.Combine(deployment, "Updater.dll");
                var host       = Path.Combine(runtime, "dotnet");

                File.WriteAllText(executable, "native executable");
                File.WriteAllText(launcher, "extensionless launcher");
                File.WriteAllText(assembly, "managed entry point");
                File.WriteAllText(host, "runtime");

                // Act
                var explicitLauncher = UpdaterSelfCopy.ResolveApplicationPath(deployment, "Updater", launcher);

                File.Delete(executable);

                var directLauncher = UpdaterSelfCopy.ResolveApplicationPath(deployment, "Updater", launcher);
                var managed        = UpdaterSelfCopy.ResolveApplicationPath(deployment, "Updater", host);
                var hostOnly       = UpdaterSelfCopy.ResolveApplicationPath(deployment, "Unavailable", host);

                // Assert
                Assert.AreEqual(executable, explicitLauncher);
                Assert.AreEqual(launcher, directLauncher);
                Assert.AreEqual(assembly, managed);
                Assert.AreEqual(host, hostOnly);
                Assert.ThrowsExactly<FileNotFoundException>(() =>
                    UpdaterSelfCopy.ResolveApplicationPath(deployment, "Unavailable", null));
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that an executable updater copy starts directly from its own directory.
        /// </summary>
        [TestMethod]
        public void NativeUpdaterCommandKeepsTheCopiedWorkingDirectory()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "Updater Copy");
            var executable = Path.Combine(directory, "Updater.exe");

            // Act
            var command = UpdaterSelfCopy.CreateStartInfo(executable, ["--repair", "--source-directory=Example Installation"]);

            // Assert
            Assert.AreEqual(executable, command.FileName);
            Assert.AreEqual(directory, command.WorkingDirectory);
            Assert.IsFalse(command.UseShellExecute);
            CollectionAssert.AreEqual(new[] { "--repair", "--source-directory=Example Installation" }, command.ArgumentList.ToArray());
        }

        /// <summary>
        /// Verifies that the command hosts a managed updater through an absolute runtime path.
        /// </summary>
        [TestMethod]
        public void ManagedUpdaterUsesTheRuntimeHostWithTheEntryAssemblyFirst()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "Updater Copy");
            var assembly  = Path.Combine(directory, "Updater.dll");

            // Act
            var command = UpdaterSelfCopy.CreateStartInfo(assembly, ["--language=en-US"]);

            // Assert
            Assert.IsTrue(Path.IsPathFullyQualified(command.FileName));
            Assert.AreEqual("dotnet", Path.GetFileNameWithoutExtension(command.FileName));
            Assert.AreEqual(directory, command.WorkingDirectory);
            Assert.IsFalse(command.UseShellExecute);
            CollectionAssert.AreEqual(new[] { assembly, "--language=en-US" }, command.ArgumentList.ToArray());
        }

        #endregion
    }
}
