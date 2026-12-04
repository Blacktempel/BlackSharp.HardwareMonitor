// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies the updater's error summary and persistent diagnostic details.
    /// </summary>
    [TestClass]
    public sealed class UpdaterFailureDiagnosticsTests
    {
        #region Public

        /// <summary>
        /// Verifies that aggregate causes are summarized even when the diagnostic path is unusable.
        /// </summary>
        [TestMethod]
        public void SummaryRetainsEachDistinctCauseWithoutAWritableLog()
        {
            // Arrange
            var exception = new AggregateException(
                "Update failed.",
                new IOException("Copy failed."),
                new InvalidOperationException("Rollback failed.", new IOException("Copy failed.")));

            // Act
            var message = UpdaterFailureDiagnostics.CreateUserMessage(exception, UpdaterLaunchMode.StartSelfUpdate, "\0");

            // Assert
            var lines = message.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

            StringAssert.StartsWith(lines[0], "Update failed.");
            CollectionAssert.AreEqual(new[] { "Caused by: Copy failed.", "Caused by: Rollback failed." }, lines.Skip(1).ToArray());
        }

        /// <summary>
        /// Verifies that local diagnostic logs contain the complete nested exception and append subsequent failures.
        /// </summary>
        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void DiagnosticLogAppendsExceptionTypesAndUpdateContext()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var appPath = Path.Combine(directory.FullName, "MOSAIC.exe");
                var configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory(directory.FullName);
                var logDirectory = HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory);
                var exception = new InvalidOperationException("Installation failed.", new IOException("Access denied."));

                // Act
                var first = UpdaterFailureDiagnostics.CreateUserMessage(exception, UpdaterLaunchMode.StartSelfUpdate, appPath);
                var second = UpdaterFailureDiagnostics.CreateUserMessage(new IOException("Recovery failed."), UpdaterLaunchMode.StartUpdate, appPath);

                // Assert
                var logPath = Directory.GetFiles(logDirectory, "*.log").Single();
                var text = File.ReadAllText(logPath);

                StringAssert.Contains(first, "Diagnostic log: " + logPath);
                StringAssert.Contains(second, "Diagnostic log: " + logPath);
                StringAssert.Contains(text, "Launch mode: StartSelfUpdate");
                StringAssert.Contains(text, "Launch mode: StartUpdate");
                StringAssert.Contains(text, "Application path: " + appPath);
                StringAssert.Contains(text, "System.InvalidOperationException: Installation failed.");
                StringAssert.Contains(text, "System.IO.IOException: Access denied.");
                StringAssert.Contains(text, "System.IO.IOException: Recovery failed.");
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion
    }
}
