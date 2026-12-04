// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Storage;

namespace BlackSharp.HardwareMonitor.Contracts.Tests.Storage
{
    /// <summary>
    /// Verifies application data path resolution using isolated test directories.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorStoragePathsTests
    {
        #region Public

        /// <summary>
        /// Verifies that application data always resolves beside the binaries.
        /// </summary>
        [TestMethod]
        public void ConfigurationDirectory_ResolvesBesideApplication()
        {
            // Arrange
            var applicationDirectory = Path.Combine(Path.GetTempPath(), "hardware-monitor-test-application");
            var expectedDirectory    = Path.Combine(applicationDirectory, HardwareMonitorStoragePaths.DataDirectoryName);

            // Act
            var configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory(applicationDirectory);

            // Assert
            Assert.AreEqual(expectedDirectory, configurationDirectory);
            Assert.AreEqual(HardwareMonitorStoragePaths.GetDataDirectory(applicationDirectory), configurationDirectory);
        }

        /// <summary>
        /// Verifies that the temporary write probe is removed after the check.
        /// </summary>
        [TestMethod]
        public void WriteCheck_CleansUpProbeFile()
        {
            // Arrange
            var root              = Path.Combine(Path.GetTempPath(), nameof(HardwareMonitorStoragePathsTests), Guid.NewGuid().ToString("N"));
            var dataDirectory = HardwareMonitorStoragePaths.GetDataDirectory(root);

            try
            {
                // Act
                var writable = HardwareMonitorStoragePaths.TryCheckWriteAccess(out var error, root);

                // Assert
                Assert.IsTrue(writable);

                Assert.IsNull(error);

                Assert.HasCount(0, Directory.GetFiles(dataDirectory));
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        /// <summary>
        /// Verifies that a file occupying the data-directory path is reported as a write failure.
        /// </summary>
        [TestMethod]
        public void WriteCheck_ReportsFileInPlaceOfDataDirectory()
        {
            // Arrange
            var root     = Directory.CreateTempSubdirectory("mosaic-storage-test-");
            var dataPath = HardwareMonitorStoragePaths.GetDataDirectory(root.FullName);

            try
            {
                File.WriteAllText(dataPath, "Existing file");

                // Act
                var writable = HardwareMonitorStoragePaths.TryCheckWriteAccess(out var error, root.FullName);

                // Assert
                Assert.IsFalse(writable);
                Assert.IsInstanceOfType<IOException>(error);
                Assert.AreEqual("Existing file", File.ReadAllText(dataPath));
            }
            finally
            {
                root.Delete(true);
            }
        }

        #endregion
    }
}
