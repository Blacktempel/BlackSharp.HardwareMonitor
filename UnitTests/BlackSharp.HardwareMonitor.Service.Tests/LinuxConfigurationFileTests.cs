// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Service.Configuration;
using System.Runtime.Versioning;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies the Linux service's isolated configuration file operations.
    /// </summary>
    [OSCondition(OperatingSystems.Linux)]
    [SupportedOSPlatform("linux")]
    [TestClass]
    public sealed class LinuxConfigurationFileTests
    {
        #region Public

        /// <summary>
        /// Verifies that a service configuration replacement secures the file and publishes complete UTF-8 content.
        /// </summary>
        [TestMethod]
        public void WriteReplacesConfigurationWithARegularPrivateFile()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var path = Path.Combine(directory.FullName, "settings", "service.json");

                // Act
                var initial = LinuxConfigurationFile.Native.Read(path);
                LinuxConfigurationFile.Native.Write(path, "first");
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
                LinuxConfigurationFile.Native.Write(path, "updated λ", useDirectoryOwner: true);

                // Assert
                Assert.IsNull(initial);
                Assert.AreEqual("updated λ", LinuxConfigurationFile.Native.Read(path));
                Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
                CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(Path.GetDirectoryName(path)));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that configuration reads and replacements reject symbolic links.
        /// </summary>
        [TestMethod]
        public void ConfigurationDoesNotFollowSymbolicLinks()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var targetDirectory = directory.CreateSubdirectory("target");
                var target          = Path.Combine(targetDirectory.FullName, "service.json");
                var fileLink        = Path.Combine(directory.FullName, "file-link");
                var directoryLink   = Path.Combine(directory.FullName, "directory-link");
                var linkedPath      = Path.Combine(directoryLink, "service.json");

                File.WriteAllText(target, "original");
                File.CreateSymbolicLink(fileLink, target);
                Directory.CreateSymbolicLink(directoryLink, targetDirectory.FullName);

                // Act and assert
                Assert.ThrowsExactly<IOException>(() => LinuxConfigurationFile.Native.Read(fileLink));
                Assert.ThrowsExactly<IOException>(() => LinuxConfigurationFile.Native.Write(fileLink, "replacement"));
                Assert.ThrowsExactly<IOException>(() => LinuxConfigurationFile.Native.Read(linkedPath));
                Assert.ThrowsExactly<IOException>(() => LinuxConfigurationFile.Native.Write(linkedPath, "replacement"));

                // Assert
                Assert.AreEqual("original", File.ReadAllText(target));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion
    }
}
