// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies updater failure summaries and diagnostic log entries.
    /// </summary>
    [TestClass]
    public sealed class UpdaterDiagnosticsTests
    {
        #region Public

        /// <summary>
        /// Verifies that a warning and an error share the same private fallback log.
        /// </summary>
        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void BlockedInstallationLogUsesOneFallbackLogForWarningsAndErrors()
        {
            // Arrange
            const string diagnosticLabel = "Diagnostic log: ";

            var directory = Directory.CreateTempSubdirectory();
            string fallbackPath = null;

            try
            {
                var appPath = Path.Combine(directory.FullName, "MOSAIC.exe");
                var configuration = HardwareMonitorStoragePaths.GetConfigurationDirectory(directory.FullName);
                var blockedPath = Path.Combine(HardwareMonitorConfigurationPaths.GetLogDirectory(configuration), "updater.log");

                var diagnostics = new UpdaterDiagnostics(UpdaterLaunchMode.StartSelfUpdate, appPath);

                Directory.CreateDirectory(blockedPath);

                // Act
                diagnostics.LogWarning("Status unavailable.", new IOException("Status write failed."));
                var message = diagnostics.CreateUserMessage(new IOException("Replacement failed."));

                // Assert
                var diagnosticLine = message.Split(Environment.NewLine)
                    .Single(line => line.StartsWith(diagnosticLabel, StringComparison.Ordinal));

                fallbackPath = diagnosticLine[diagnosticLabel.Length..];

                Assert.AreNotEqual(blockedPath, fallbackPath);

                var log = File.ReadAllText(fallbackPath);

                StringAssert.Contains(message, "Replacement failed.");
                StringAssert.Contains(log, "[WARN] Status unavailable.");
                StringAssert.Contains(log, "System.IO.IOException: Status write failed.");
                StringAssert.Contains(log, "[ERROR] The update failed.");
                StringAssert.Contains(log, "System.IO.IOException: Replacement failed.");

                Assert.IsTrue(Directory.Exists(blockedPath));
            }
            finally
            {
                if (fallbackPath != null)
                {
                    File.Delete(fallbackPath);
                    Directory.Delete(Path.GetDirectoryName(fallbackPath));
                }

                directory.Delete(true);
            }
        }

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

            var diagnostics = new UpdaterDiagnostics(UpdaterLaunchMode.StartSelfUpdate, "\0");

            // Act
            diagnostics.LogWarning("Status unavailable.", new IOException("Status write failed."));
            var message = diagnostics.CreateUserMessage(exception);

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

                var applying  = new UpdaterDiagnostics(UpdaterLaunchMode.StartSelfUpdate, appPath);
                var preparing = new UpdaterDiagnostics(UpdaterLaunchMode.StartUpdate, appPath);

                // Act
                var first  = applying.CreateUserMessage(exception);
                var second = preparing.CreateUserMessage(new IOException("Recovery failed."));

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
