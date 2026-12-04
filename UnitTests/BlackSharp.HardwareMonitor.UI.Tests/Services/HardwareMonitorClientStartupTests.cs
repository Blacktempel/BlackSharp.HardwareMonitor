// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies desktop launch preparation with isolated settings and recorded process operations.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorClientStartupTests
    {
        #region Public

        /// <summary>
        /// Verifies that MOSAIC receives the reset failure. Avalonia receives only its own startup arguments.
        /// </summary>
        [TestMethod]
        public void ApplicationLaunchPreservesOfflineImportAfterFailedReset()
        {
            // Arrange
            using var desktop = new RecordedDesktop { ResetFailure = new IOException("The previous installation could not be reset.") };
            var startup       = new HardwareMonitorClientStartup(desktop);
            var report        = Path.Combine(desktop.ConfigurationDirectory, "Sample report.json");
            var history       = Path.Combine(desktop.ConfigurationDirectory, "Sample history.sqlite");

            // Act
            var started = startup.TryStartApplication(
            [
                HardwareMonitorFullReset.ResetParentProcessArgument, "4408",
                HardwareMonitorLaunchOptions.HardwareDataArgument, report,
                "--framework-option",
                HardwareMonitorLaunchOptions.SensorHistoryArgument, history,
            ]);

            // Assert
            Assert.IsTrue(started);
            Assert.AreEqual(4408, desktop.ResetParentProcessID);
            Assert.AreEqual(desktop.ResetFailure.Message, startup.FullResetError);
            Assert.IsTrue(startup.LaunchOptions.IsOfflineImport);
            Assert.AreEqual(report, startup.LaunchOptions.HardwareDataFilePaths.Single());
            Assert.AreEqual(history, startup.LaunchOptions.SensorHistoryFilePaths.Single());
            Assert.AreEqual("--framework-option", desktop.FrameworkArguments.Single());
            Assert.IsNull(desktop.Language);
            Assert.IsNull(startup.TrayLaunchOptions);
        }

        /// <summary>
        /// Checks that malformed reset arguments produce a startup error but do not request a reset.
        /// The desktop still launches with an empty argument list.
        /// </summary>
        [TestMethod]
        public void MalformedResetIsReportedAndDoesNotRequestReset()
        {
            // Arrange
            using var desktop = new RecordedDesktop();
            var startup       = new HardwareMonitorClientStartup(desktop);

            // Act
            var started = startup.TryStartApplication([HardwareMonitorFullReset.ResetParentProcessArgument, "-1"]);

            // Assert
            Assert.IsTrue(started);
            Assert.IsNotNull(startup.FullResetError);
            Assert.AreEqual(0, desktop.ResetParentProcessID);
            Assert.IsEmpty(desktop.FrameworkArguments);
            Assert.IsFalse(startup.LaunchOptions.IsOfflineImport);
        }

        /// <summary>
        /// Checks that invalid import options are logged and prevent the desktop from starting.
        /// </summary>
        [TestMethod]
        public void InvalidImportWritesStartupDiagnosticWithoutLaunching()
        {
            // Arrange
            using var desktop = new RecordedDesktop();
            var startup       = new HardwareMonitorClientStartup(desktop);

            // Act
            var started = startup.TryStartApplication([HardwareMonitorLaunchOptions.HardwareDataArgument]);

            // Assert
            Assert.IsFalse(started);
            Assert.IsNull(desktop.FrameworkArguments);

            var logs = HardwareMonitorConfigurationPaths.GetLogDirectory(desktop.ConfigurationDirectory);
            var log  = File.ReadAllText(Directory.EnumerateFiles(logs, "*_Log.txt").Single());
            StringAssert.Contains(log, "Source: Application startup");
            StringAssert.Contains(log, "--hardware-data requires a JSON file path.");
        }

        /// <summary>
        /// Verifies the tray skips desktop startup when disabled or unable to write configuration.
        /// </summary>
        /// <param name="canWrite">Whether the simulated installation permits writes.</param>
        /// <param name="enableTray">Whether the application settings enable the tray.</param>
        [TestMethod]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public void TrayPreflightSkipsTheLeaseWhenTheTrayCannotRun(bool canWrite, bool enableTray)
        {
            // Arrange
            using var desktop = new RecordedDesktop { IsConfigurationWritable = canWrite };
            var startup       = new HardwareMonitorClientStartup(desktop);
            desktop.SaveTraySettings(enableTray, "en-GB");

            // Act
            var started = startup.TryStartTray(desktop.GetTrayArguments());

            // Assert
            Assert.IsTrue(started);
            Assert.AreEqual(0, desktop.LeaseAttempts);
            Assert.IsNull(desktop.FrameworkArguments);
        }

        /// <summary>
        /// Verifies tray startup forwards MOSAIC's language and retains its lease for the duration of the desktop call.
        /// </summary>
        [TestMethod]
        public void TrayStartsWithMosaicLanguageAndItsOwnLease()
        {
            // Arrange
            using var desktop = new RecordedDesktop();
            var startup       = new HardwareMonitorClientStartup(desktop);
            desktop.SaveTraySettings(true, "en-GB");

            // Act
            var started = startup.TryStartTray(desktop.GetTrayArguments());

            // Assert
            Assert.IsTrue(started);
            Assert.AreEqual(desktop.TrayServiceConfigurationPath, startup.TrayLaunchOptions.ConfigurationPath);
            Assert.AreEqual(45239, startup.TrayLaunchOptions.Port);
            Assert.IsTrue(startup.TrayLaunchOptions.UseTLS);
            Assert.AreEqual("en-GB", desktop.Language);
            Assert.IsEmpty(desktop.FrameworkArguments);
            Assert.AreEqual(1, desktop.LeaseAttempts);
            Assert.IsTrue(desktop.LeaseHeldWhileRunning);
            Assert.IsTrue(desktop.Lease.IsDisposed);
        }

        /// <summary>
        /// Verifies an existing tray prevents startup and the reason is logged at the configured level.
        /// </summary>
        [TestMethod]
        public void DuplicateTrayIsLoggedInsteadOfStartingADesktop()
        {
            // Arrange
            using var desktop = new RecordedDesktop { TrayAlreadyRunning = true };
            var startup       = new HardwareMonitorClientStartup(desktop);
            desktop.SaveTraySettings(true, "en-GB");
            File.WriteAllText(desktop.TrayServiceConfigurationPath, "{\"LogLevel\":\"Info\"}");

            // Act
            var started = startup.TryStartTray(desktop.GetTrayArguments());

            // Assert
            Assert.IsTrue(started);
            Assert.AreEqual(1, desktop.LeaseAttempts);
            Assert.IsNull(desktop.FrameworkArguments);
            StringAssert.Contains(desktop.ReadTrayLog(), "Another tray companion already owns this desktop session.");
        }

        /// <summary>
        /// Verifies a failed tray desktop call reports the error and releases the acquired lease.
        /// </summary>
        [TestMethod]
        public void TrayStartupFailureIsLoggedAndReleasesTheLease()
        {
            // Arrange
            using var desktop = new RecordedDesktop { LaunchFailure = new InvalidOperationException("The desktop could not initialize.") };
            var startup       = new HardwareMonitorClientStartup(desktop);
            desktop.SaveTraySettings(true, "en-GB");

            // Act
            var started = startup.TryStartTray(desktop.GetTrayArguments());

            // Assert
            Assert.IsFalse(started);
            Assert.IsTrue(desktop.LeaseHeldWhileRunning);
            Assert.IsTrue(desktop.Lease.IsDisposed);

            var log = desktop.ReadTrayLog();
            StringAssert.Contains(log, "The tray companion terminated during startup.");
            StringAssert.Contains(log, desktop.LaunchFailure.Message);
        }

        /// <summary>
        /// Verifies invalid tray arguments log to the startup configuration directory before a service endpoint exists.
        /// </summary>
        [TestMethod]
        public void InvalidTrayEndpointIsLoggedBeforeCheckingTheLease()
        {
            // Arrange
            using var desktop = new RecordedDesktop();
            var startup       = new HardwareMonitorClientStartup(desktop);

            // Act
            var started = startup.TryStartTray(["--port", "0"]);

            // Assert
            Assert.IsFalse(started);
            Assert.IsNull(startup.TrayLaunchOptions);
            Assert.AreEqual(0, desktop.LeaseAttempts);
            Assert.IsNull(desktop.FrameworkArguments);
            var logPath = Path.Combine(HardwareMonitorConfigurationPaths.GetLogDirectory(desktop.ConfigurationDirectory), Client.TrayLogFileName);
            StringAssert.Contains(File.ReadAllText(logPath), "The tray arguments are invalid.");
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records startup operations and owns the temporary configuration directory.
        /// </summary>
        private sealed class RecordedDesktop : HardwareMonitorClientStartup.IDesktopRuntime, IDisposable
        {
            #region Properties

            /// <inheritdoc/>
            public string ConfigurationDirectory { get; } = Directory.CreateTempSubdirectory().FullName;

            /// <summary>
            /// Gets the simulated service configuration path for the tray.
            /// </summary>
            public string TrayServiceConfigurationPath =>
                HardwareMonitorConfigurationPaths.GetServiceSettingsPath(Path.Combine(ConfigurationDirectory, "Tray"));

            /// <summary>
            /// Gets or initializes whether the configuration directory passes the write probe.
            /// </summary>
            public bool IsConfigurationWritable { get; init; } = true;

            /// <summary>
            /// Gets or initializes whether another tray is running.
            /// </summary>
            public bool TrayAlreadyRunning { get; init; }

            /// <summary>
            /// Gets or initializes the failure raised by the simulated full reset.
            /// </summary>
            public Exception ResetFailure { get; init; }

            /// <summary>
            /// Gets or initializes the failure raised by the simulated desktop launch.
            /// </summary>
            public Exception LaunchFailure { get; init; }

            /// <summary>
            /// Gets the arguments received by the simulated desktop, or null if not started.
            /// </summary>
            public string[] FrameworkArguments { get; private set; }

            /// <summary>
            /// Gets the culture requested for the simulated desktop.
            /// </summary>
            public string Language { get; private set; }

            /// <summary>
            /// Gets the process ID passed to the simulated reset.
            /// </summary>
            public int ResetParentProcessID { get; private set; }

            /// <summary>
            /// Gets the number of tray lease acquisition attempts.
            /// </summary>
            public int LeaseAttempts { get; private set; }

            /// <summary>
            /// Gets the most recent tray lease issued by this runtime.
            /// </summary>
            public RecordedLease Lease { get; private set; }

            /// <summary>
            /// Gets whether a tray lease was active during the call to start the desktop.
            /// </summary>
            public bool LeaseHeldWhileRunning { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public bool CanWriteConfiguration()
            {
                return IsConfigurationWritable;
            }

            /// <inheritdoc/>
            public IDisposable TryAcquireTrayLease()
            {
                LeaseAttempts++;

                return TrayAlreadyRunning ? null : Lease = new RecordedLease();
            }

            /// <inheritdoc/>
            public void CompleteFullReset(int parentProcessID)
            {
                ResetParentProcessID = parentProcessID;

                if (ResetFailure != null)
                {
                    throw ResetFailure;
                }
            }

            /// <inheritdoc/>
            public void RunDesktop(string[] frameworkArgs, string cultureName)
            {
                FrameworkArguments    = frameworkArgs;
                Language              = cultureName;
                LeaseHeldWhileRunning = Lease is { IsDisposed: false };

                if (LaunchFailure != null)
                {
                    throw LaunchFailure;
                }
            }

            /// <summary>
            /// Saves the MOSAIC preferences loaded by the tray startup path.
            /// </summary>
            /// <param name="enabled">Whether MOSAIC enables the tray.</param>
            /// <param name="language">The MOSAIC culture name.</param>
            public void SaveTraySettings(bool enabled, string language)
            {
                var settingsPath = HardwareMonitorConfigurationPaths.GetSettingsPath(Path.GetDirectoryName(TrayServiceConfigurationPath));
                var store        = new HardwareMonitorSettingsFileStore(settingsPath);
                store.Save(new HardwareMonitorSettings { EnableTrayIcon = enabled, Language = language });
            }

            /// <summary>
            /// Gets the valid tray command-line arguments for the fixture's service endpoint.
            /// </summary>
            /// <returns>The tray command-line arguments.</returns>
            public string[] GetTrayArguments()
            {
                return ["--config", TrayServiceConfigurationPath, "--port", "45239", "--tls", "true"];
            }

            /// <summary>
            /// Reads the log for the fixture's tray endpoint.
            /// </summary>
            /// <returns>The tray startup log.</returns>
            public string ReadTrayLog()
            {
                var logs = HardwareMonitorConfigurationPaths.GetLogDirectory(Path.GetDirectoryName(TrayServiceConfigurationPath));

                return File.ReadAllText(Path.Combine(logs, Client.TrayLogFileName));
            }

            /// <summary>
            /// Deletes the installation fixture and its logs.
            /// </summary>
            public void Dispose()
            {
                Directory.Delete(ConfigurationDirectory, true);
            }

            #endregion
        }

        /// <summary>
        /// Records release of a simulated tray lease owned for the desktop lifetime.
        /// </summary>
        private sealed class RecordedLease : IDisposable
        {
            #region Properties

            /// <summary>
            /// Gets whether the lease has been released.
            /// </summary>
            public bool IsDisposed { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Dispose()
            {
                IsDisposed = true;
            }

            #endregion
        }

        #endregion
    }
}
