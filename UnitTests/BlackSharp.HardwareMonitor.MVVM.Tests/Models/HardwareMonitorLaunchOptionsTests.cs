// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Models
{
    /// <summary>
    /// Verifies Hardware Monitor command-line parsing.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorLaunchOptionsTests
    {
        #region Public

        /// <summary>
        /// Verifies that each import argument collects its own files.
        /// </summary>
        [TestMethod]
        public void Parse_CollectsSeparateImportFilesAndFrameworkArguments()
        {
            // Act
            var result = HardwareMonitorLaunchOptions.Parse(
            [
                "--framework-option",
                HardwareMonitorLaunchOptions.HardwareDataArgument,
                "first.json",
                HardwareMonitorLaunchOptions.SensorHistoryArgument,
                "first.db",
                HardwareMonitorLaunchOptions.HardwareDataArgument,
                "second.json",
                HardwareMonitorLaunchOptions.SensorHistoryArgument,
                "second.db",
            ]);

            // Assert
            Assert.IsTrue(result.IsOfflineImport);

            Assert.HasCount(2, result.HardwareDataFilePaths);
            Assert.HasCount(2, result.SensorHistoryFilePaths);
            Assert.HasCount(1, result.FrameworkArguments);

            Assert.AreEqual("--framework-option"           , result.FrameworkArguments[0]   );
            Assert.AreEqual(Path.GetFullPath("first.json") , result.HardwareDataFilePaths[0]);
            Assert.AreEqual(Path.GetFullPath("second.json"), result.HardwareDataFilePaths[1]);
            Assert.AreEqual(Path.GetFullPath("first.db")  , result.SensorHistoryFilePaths[0]);
            Assert.AreEqual(Path.GetFullPath("second.db") , result.SensorHistoryFilePaths[1]);
        }

        /// <summary>
        /// Verifies that a standalone sensor-history database uses read-only import mode.
        /// </summary>
        [TestMethod]
        public void Parse_SensorHistoryOnlyUsesOfflineImport()
        {
            // Act
            var result = HardwareMonitorLaunchOptions.Parse(
            [
                HardwareMonitorLaunchOptions.SensorHistoryArgument,
                "history.db",
            ]);

            // Assert
            Assert.IsTrue(result.IsOfflineImport);

            Assert.IsEmpty(result.HardwareDataFilePaths);

            Assert.HasCount(1, result.SensorHistoryFilePaths);
        }

        /// <summary>
        /// Verifies that the importer requires an explicit data-file path.
        /// </summary>
        [TestMethod]
        public void Parse_RejectsMissingHardwareDataPath()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorLaunchOptions.Parse(
            [
                HardwareMonitorLaunchOptions.HardwareDataArgument,
            ]));
        }

        /// <summary>
        /// Verifies that the sensor-history argument requires a database path.
        /// </summary>
        [TestMethod]
        public void Parse_RejectsMissingSensorHistoryPath()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorLaunchOptions.Parse(
            [
                HardwareMonitorLaunchOptions.SensorHistoryArgument,
            ]));

            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorLaunchOptions.Parse(
            [
                HardwareMonitorLaunchOptions.SensorHistoryArgument,
                HardwareMonitorLaunchOptions.HardwareDataArgument,
                "hardware.json",
            ]));
        }

        #endregion
    }
}
