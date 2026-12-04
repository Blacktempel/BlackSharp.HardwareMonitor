// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Services;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies reset arguments and the selection of a configuration directory for deletion.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorFullResetArgumentsTests
    {
        #region Public

        /// <summary>
        /// Checks that startup consumes the reset parent argument and keeps the normal launch options.
        /// </summary>
        [TestMethod]
        public void ResetParentIsRemovedFromNormalLaunchArguments()
        {
            // Arrange
            string[] arguments = [HardwareMonitorFullReset.ResetParentProcessArgument, "1234", "--hardware-data", "report.json"];

            // Act
            var remaining = HardwareMonitorFullReset.ConsumeArguments(arguments, out var parentProcessID);

            // Assert
            Assert.AreEqual(1234, parentProcessID);
            CollectionAssert.AreEqual(new[] { "--hardware-data", "report.json" }, remaining);
        }

        /// <summary>
        /// Verifies that ordinary launch arguments do not start a reset.
        /// </summary>
        [TestMethod]
        public void OrdinaryLaunchDoesNotIdentifyAResetParent()
        {
            // Arrange
            string[] arguments = ["--hardware-data", HardwareMonitorFullReset.ResetParentProcessArgument];

            // Act
            var remaining = HardwareMonitorFullReset.ConsumeArguments(arguments, out var parentProcessID);

            // Assert
            Assert.AreEqual(0, parentProcessID);
            CollectionAssert.AreEqual(arguments, remaining);
        }

        /// <summary>
        /// Verifies that reset requires an explicit positive process ID.
        /// </summary>
        /// <param name="parentID">The supplied process ID, or null for a missing argument.</param>
        [DataRow(null)]
        [DataRow("0")]
        [DataRow("-1234")]
        [DataRow("not-a-process-id")]
        [TestMethod]
        public void ResetRejectsMissingOrInvalidParentID(string parentID)
        {
            // Arrange
            var arguments = parentID == null
                ? new[] { HardwareMonitorFullReset.ResetParentProcessArgument }
                : new[] { HardwareMonitorFullReset.ResetParentProcessArgument, parentID };

            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorFullReset.ConsumeArguments(arguments, out _));
        }

        /// <summary>
        /// Checks that a reset removes the specified settings directory but leaves its sibling directory intact.
        /// </summary>
        [TestMethod]
        public void ResetDeletesOnlyTheExpectedDirectory()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("MOSAIC reset ");

            try
            {
                var settings   = directory.CreateSubdirectory("app");
                var logs       = settings.CreateSubdirectory("logs");
                var other      = directory.CreateSubdirectory("other");
                var otherFile  = Path.Combine(other.FullName, "keep.txt");

                File.WriteAllText(Path.Combine(logs.FullName, "test.log"), "log");
                File.WriteAllText(Path.Combine(settings.FullName, "settings.json"), "{}");
                File.WriteAllText(otherFile, "keep");

                // Act
                HardwareMonitorFullReset.DeleteConfigurationDirectory(settings.FullName, Path.Combine(directory.FullName, ".", "app"));
                HardwareMonitorFullReset.DeleteConfigurationDirectory(settings.FullName, settings.FullName);

                // Assert
                Assert.IsFalse(Directory.Exists(settings.FullName));
                Assert.AreEqual("keep", File.ReadAllText(otherFile));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a mismatched selection is rejected and the selected files remain intact.
        /// </summary>
        [TestMethod]
        public void ResetRejectsADifferentDirectory()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("MOSAIC reset ");

            try
            {
                var other     = directory.CreateSubdirectory("other");
                var otherFile = Path.Combine(other.FullName, "keep.txt");

                File.WriteAllText(otherFile, "keep");

                // Act
                Assert.ThrowsExactly<InvalidOperationException>(() =>
                    HardwareMonitorFullReset.DeleteConfigurationDirectory(other.FullName, Path.Combine(directory.FullName, "app")));

                // Assert
                Assert.AreEqual("keep", File.ReadAllText(otherFile));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion
    }
}
