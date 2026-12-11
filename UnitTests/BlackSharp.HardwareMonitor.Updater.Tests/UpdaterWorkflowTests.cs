// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Linux.Native;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitor.Updater.ViewModels;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.ComponentModel;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;
using SHA3_512 = BlackSharp.Core.Security.Cryptography.SHA3_512;

namespace BlackSharp.HardwareMonitor.Updater.Tests
{
    /// <summary>
    /// Verifies the update workflow against synthetic releases and isolated installation files.
    /// </summary>
    [TestClass]
    public sealed class UpdaterWorkflowTests
    {
        #region Public

        /// <summary>
        /// Verifies that the update commits after a successful restart. Failed restarts restore the original installation.
        /// </summary>
        /// <param name="failedRestarts">The number of restart attempts that fail.</param>
        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public async Task UpdateCommitsOrRestoresTheInstallationBasedOnRestartOutcome(int failedRestarts)
        {
            // Arrange
            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler());
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);
            var processes = new RecordingProcessManager(failedRestarts);
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    CallingProcessID       = 9876,
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    RemoteUpdateJobID      = "install-job",
                    RemoteUpdateStatusPath = installation.StatusPath,
                    SkipUserOptOut         = true,
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            var status = await ReadStatusAsync(installation.StatusPath);
            Assert.AreEqual("install-job", status.JobID);
            Assert.AreEqual("private settings", File.ReadAllText(installation.ConfigurationPath));

            if (failedRestarts == 0)
            {
                Assert.AreEqual(0, exitCode);
                Assert.AreEqual("new application", File.ReadAllText(installation.ApplicationPath));
                Assert.AreEqual(RemoteUpdateJobState.Completed, status.State);
                Assert.AreEqual("8.0.0", status.AvailableVersion);
                Assert.AreEqual(100D, status.ProgressPercent);
                CollectionAssert.AreEqual(new int?[] { 9876 }, processes.Stops.ToArray());
                CollectionAssert.AreEqual(new[] { "new application" }, processes.RestartedContents.ToArray());
                CollectionAssert.AreEqual(new[] { AppContext.BaseDirectory }, processes.CleanupDirectories.ToArray());
            }
            else
            {
                Assert.AreEqual(1, exitCode);
                Assert.AreEqual("old application", File.ReadAllText(installation.ApplicationPath));
                Assert.AreEqual(RemoteUpdateJobState.Failed, status.State);
                StringAssert.Contains(status.Message, "Restart failed.");
                StringAssert.Contains(status.Message, failedRestarts == 1 ? "restored and restarted" : "could not be restored and restarted");
                CollectionAssert.AreEqual(new int?[] { 9876, null }, processes.Stops.ToArray());
                CollectionAssert.AreEqual(new[] { "new application", "old application" }, processes.RestartedContents.ToArray());
                Assert.IsEmpty(processes.CleanupDirectories);
            }

            Assert.IsNull(processes.LaunchedArguments);
        }

        /// <summary>
        /// Verifies that a remote status or temporary cleanup failure leaves the updated installation in place.
        /// </summary>
        /// <param name="blockStatusFile">Whether to prevent publishing status by occupying its path.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task StatusAndCleanupFailuresDoNotInvalidateASuccessfulUpdate(bool blockStatusFile)
        {
            // Arrange
            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler());
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);

            if (blockStatusFile)
            {
                Directory.CreateDirectory(installation.StatusPath);
            }

            var processes = new RecordingProcessManager(cleanupFailure: blockStatusFile ? null : new Win32Exception(5));

            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    RemoteUpdateJobID      = "cleanup-job",
                    RemoteUpdateStatusPath = installation.StatusPath,
                    SkipUserOptOut         = true,
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(0, exitCode);
            Assert.IsFalse(viewModel.CanClose);

            Assert.AreEqual("new application" , File.ReadAllText(installation.ApplicationPath));
            Assert.AreEqual("private settings", File.ReadAllText(installation.ConfigurationPath));

            CollectionAssert.AreEqual(new[] { "new application" }, processes.RestartedContents.ToArray());
            CollectionAssert.AreEqual(new[] { AppContext.BaseDirectory }, processes.CleanupDirectories.ToArray());

            var configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory(installation.ApplicationDirectory);

            var logDirectory = PlatformOperatingSystem.IsLinux() && LibC.geteuid() == 0
                ? HardwareMonitorConfigurationPaths.GetServiceLogDirectory(configurationDirectory)
                : HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory);

            var warning = File.ReadLines(Path.Combine(logDirectory, "updater.log"))
                .Single(line => line.Contains("[WARN]", StringComparison.Ordinal));

            var expectedWarning = blockStatusFile
                ? "Could not publish remote update status."
                : "Could not schedule temporary updater cleanup.";

            StringAssert.Contains(warning, expectedWarning);

            if (blockStatusFile)
            {
                Assert.IsTrue(Directory.Exists(installation.StatusPath));
            }
            else
            {
                var status = await ReadStatusAsync(installation.StatusPath);

                Assert.AreEqual(RemoteUpdateJobState.Completed, status.State);
            }
        }

        /// <summary>
        /// Verifies that a shutdown timeout leaves the installation untouched and reports the timeout.
        /// </summary>
        [TestMethod]
        public async Task ShutdownTimeoutDoesNotApplyOrRestartTheInstallation()
        {
            // Arrange
            const string stopFailure = "The application did not exit within the shutdown timeout.";

            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler());
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);

            var processes = new RecordingProcessManager(0, Task.FromException(new TimeoutException(stopFailure)));

            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    CallingProcessID       = 9876,
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    RemoteUpdateJobID      = "shutdown-timeout",
                    RemoteUpdateStatusPath = installation.StatusPath,
                    SkipUserOptOut         = true,
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            var status = await ReadStatusAsync(installation.StatusPath);
            Assert.AreEqual(1, exitCode);
            Assert.AreEqual(RemoteUpdateJobState.Failed, status.State);

            StringAssert.Contains(status.Message, stopFailure);
            Assert.DoesNotContain("restored", status.Message, StringComparison.OrdinalIgnoreCase);

            CollectionAssert.AreEqual(new int?[] { 9876 }, processes.Stops.ToArray());
            Assert.AreEqual(installation.StatusPath, processes.StopStatusPath);

            Assert.IsEmpty(processes.RestartedContents);
            Assert.IsEmpty(processes.CleanupDirectories);

            Assert.AreEqual("old application", File.ReadAllText(installation.ApplicationPath));
            Assert.AreEqual("private settings", File.ReadAllText(installation.ConfigurationPath));

            Assert.IsFalse(File.Exists(Path.Combine(installation.ApplicationDirectory, HardwareMonitorUpdateDefaults.ApplicationAssemblyName)));

            Assert.IsEmpty(Directory.GetDirectories(
                Path.GetDirectoryName(installation.ApplicationDirectory),
                Path.GetFileName(installation.ApplicationDirectory) + ".backup-*"));
        }

        /// <summary>
        /// Verifies that the updater replaces the installation after the stop operation completes.
        /// </summary>
        [TestMethod]
        public async Task UpdateWaitsForShutdownBeforeReplacingFiles()
        {
            // Arrange
            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler());
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);

            var allowStop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var processes = new RecordingProcessManager(0, allowStop.Task);

            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            // Act
            var update = viewModel.StartAsync();

            try
            {
                await processes.StopStarted.WaitAsync(TimeSpan.FromSeconds(10));

                // Assert
                Assert.IsFalse(update.IsCompleted);
                Assert.AreEqual("old application", File.ReadAllText(installation.ApplicationPath));
                Assert.IsEmpty(processes.RestartedContents);
            }
            finally
            {
                // Complete the simulated shutdown and wait for the update to release the fixture's files.
                allowStop.TrySetResult();
                await update.WaitAsync(TimeSpan.FromSeconds(10));
            }

            // Assert
            Assert.AreEqual(0, await update);
            Assert.AreEqual("new application", File.ReadAllText(installation.ApplicationPath));

            CollectionAssert.AreEqual(new[] { "new application" }, processes.RestartedContents.ToArray());
        }

        /// <summary>
        /// Verifies that a package whose hash differs from its release checksum never replaces files or stops the application.
        /// </summary>
        [TestMethod]
        public async Task InvalidPackageChecksumLeavesTheInstallationAndProcessesUntouched()
        {
            // Arrange
            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler(validChecksum: false));
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);
            var processes = new RecordingProcessManager();
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            bool closeRequested = false;
            viewModel.CloseRequested += (_, _) => closeRequested = true;

            // Act
            var exitCode = await viewModel.StartAsync();
            viewModel.CloseCommand.Execute(null);

            // Assert
            Assert.IsNull(exitCode);
            Assert.IsTrue(closeRequested);
            Assert.IsTrue(viewModel.CanClose);
            StringAssert.Contains(viewModel.StatusText, "hash does not match");
            Assert.AreEqual("old application", File.ReadAllText(installation.ApplicationPath));
            Assert.IsEmpty(processes.Stops);
            Assert.IsEmpty(processes.RestartedContents);
            Assert.IsEmpty(processes.CleanupDirectories);
        }

        /// <summary>
        /// Verifies that a remote repair hands the updater copy the original job paths and all configured trusted thumbprints.
        /// </summary>
        [TestMethod]
        public async Task RemoteRepairPassesTheJobAndTrustOptionsToTheUpdaterCopy()
        {
            // Arrange
            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler(version: "0.0.0.0"));
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);
            var processes = new RecordingProcessManager();
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath       = installation.ApplicationPath,
                    CallingProcessID             = 9876,
                    Language                     = "de-DE",
                    Mode                         = UpdaterLaunchMode.StartRemoteUpdate,
                    RemoteUpdateCancellationPath = installation.CancellationPath,
                    RemoteUpdateJobID            = "repair-job",
                    RemoteUpdateStatusPath       = installation.StatusPath,
                    Repair                       = true,
                    SignatureVerification        = new SignatureVerificationOptions
                    {
                        Enabled                 = true,
                        TrustedPublisherSubject = "Sample Publisher",
                        TrustedThumbprints      = ["AB12", "CD34"],
                    },
                    SkipUserOptOut               = true,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(0, exitCode);
            Assert.IsNotNull(processes.LaunchedArguments);
            var forwarded = UpdaterArgumentParser.Parse(processes.LaunchedArguments);
            Assert.AreEqual(UpdaterLaunchMode.StartSelfUpdate, forwarded.Mode);
            Assert.AreEqual(installation.ApplicationPath, forwarded.CallingApplicationPath);
            Assert.AreEqual(installation.ApplicationDirectory, forwarded.SourceDirectory);
            Assert.AreEqual(9876, forwarded.CallingProcessID);
            Assert.AreEqual("de-DE", forwarded.Language);
            Assert.AreEqual("repair-job", forwarded.RemoteUpdateJobID);
            Assert.AreEqual(installation.StatusPath, forwarded.RemoteUpdateStatusPath);
            Assert.AreEqual(installation.CancellationPath, forwarded.RemoteUpdateCancellationPath);
            Assert.IsTrue(forwarded.Repair);
            Assert.IsTrue(forwarded.SkipUserOptOut);
            Assert.IsTrue(forwarded.SignatureVerification.Enabled);
            Assert.AreEqual("Sample Publisher", forwarded.SignatureVerification.TrustedPublisherSubject);
            CollectionAssert.AreEqual(new[] { "AB12", "CD34" }, forwarded.SignatureVerification.TrustedThumbprints.ToArray());
            Assert.IsEmpty(processes.Stops);
        }

        /// <summary>
        /// Verifies that the cancellation command writes the cancellation marker and ends the remote update.
        /// </summary>
        [TestMethod]
        public async Task RemoteCancellationPublishesCanceledWithoutPreparingTheRelease()
        {
            // Arrange
            using var installation = new InstallationFixture();
            var handler = new FixtureReleaseHandler();
            using var http     = new HttpClient(handler);
            using var releases = new GitHubReleaseClient("fixture", "updates", http);
            var processes = new RecordingProcessManager();

            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    Mode                         = UpdaterLaunchMode.StartRemoteUpdate,
                    RemoteUpdateCancellationPath = installation.CancellationPath,
                    RemoteUpdateJobID            = "cancel-job",
                    RemoteUpdateStatusPath       = installation.StatusPath,
                }, processes, releases);

            // Act
            viewModel.CancelCommand.Execute(null);
            var markerCreatedEarly = File.Exists(installation.CancellationPath);
            var pending = viewModel.StartAsync();
            var waiting = await ReadStatusAsync(installation.StatusPath);
            viewModel.CancelCommand.Execute(null);
            var exitCode = await pending;

            // Assert
            var status = await ReadStatusAsync(installation.StatusPath);
            Assert.AreEqual(RemoteUpdateJobState.WaitingForUser, waiting.State);
            Assert.IsFalse(markerCreatedEarly);
            Assert.IsTrue(waiting.CanCancel);
            Assert.IsTrue(File.Exists(installation.CancellationPath));
            Assert.AreEqual(0, exitCode);
            Assert.AreEqual(RemoteUpdateJobState.Canceled, status.State);
            Assert.AreEqual("cancel-job", status.JobID);
            Assert.IsFalse(viewModel.CanCancel);
            Assert.AreEqual(0, handler.Requests);
            Assert.IsNull(processes.LaunchedArguments);
        }

        /// <summary>
        /// Verifies that version metadata from the launcher or its managed assembly prevents a downgrade.
        /// </summary>
        /// <param name="mode">The update phase that encounters the older release.</param>
        /// <param name="readLauncherVersion">Whether the launcher itself contains version metadata.</param>
        [TestMethod]
        [DataRow("StartUpdate", false)]
        [DataRow("StartSelfUpdate", false)]
        [DataRow("StartUpdate", true)]
        public async Task OlderReleaseDoesNotReplaceAnInstalledApplication(string mode, bool readLauncherVersion)
        {
            // Arrange
            using var installation = new InstallationFixture();
            var handler = new FixtureReleaseHandler(version: "0.0.0.1");
            using var http          = new HttpClient(handler);
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);
            var processes = new RecordingProcessManager();
            var assembly  = typeof(UpdaterWindowViewModel).Assembly.Location;
            var versionedEntry = readLauncherVersion
                ? installation.ApplicationPath
                : Path.ChangeExtension(installation.ApplicationPath, ".dll");
            File.Copy(assembly, versionedEntry, true);

            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    Mode                   = Enum.Parse<UpdaterLaunchMode>(mode),
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(0, exitCode);
            Assert.AreEqual(LanguageResources.NoUpdateAvailable, viewModel.StatusText);
            Assert.AreEqual(1, handler.Requests);
            if (!readLauncherVersion)
            {
                Assert.AreEqual("old application", File.ReadAllText(installation.ApplicationPath));
            }
            Assert.IsEmpty(processes.Stops);
            Assert.IsNull(processes.LaunchedArguments);
        }

        /// <summary>
        /// Verifies that both remote update phases publish a terminal state when the release is older.
        /// </summary>
        /// <param name="mode">The update phase that encounters the older release.</param>
        [TestMethod]
        [DataRow("StartRemoteUpdate")]
        [DataRow("StartSelfUpdate")]
        public async Task RemoteUpdaterPublishesNoUpdateForAnOlderRelease(string mode)
        {
            // Arrange
            using var installation = new InstallationFixture();
            var handler            = new FixtureReleaseHandler(version: "0.0.0.1");

            using var http     = new HttpClient(handler);
            using var releases = new GitHubReleaseClient("fixture", "updates", http);

            var managedPath = Path.ChangeExtension(installation.ApplicationPath, ".dll");
            File.Copy(typeof(UpdaterWindowViewModel).Assembly.Location, managedPath);

            var processes = new RecordingProcessManager();

            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath = installation.ApplicationPath,
                    Mode                   = Enum.Parse<UpdaterLaunchMode>(mode),
                    RemoteUpdateJobID      = "older-release-job",
                    RemoteUpdateStatusPath = installation.StatusPath,
                    SkipUserOptOut         = true,
                    SourceDirectory        = installation.ApplicationDirectory,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            var status = await ReadStatusAsync(installation.StatusPath);

            Assert.AreEqual(0, exitCode);
            Assert.AreEqual("older-release-job", status.JobID);
            Assert.AreEqual(RemoteUpdateJobState.NoUpdate, status.State);

            Assert.IsFalse(status.CanCancel);
            Assert.AreEqual(1, handler.Requests);

            Assert.IsEmpty(processes.Stops);
            Assert.IsNull(processes.LaunchedArguments);
        }

        /// <summary>
        /// Verifies that progress is localized for the window and mapped to the corresponding remote job state.
        /// </summary>
        /// <param name="kind">The reported update phase.</param>
        /// <param name="state">The expected remote state.</param>
        /// <param name="resourceName">The resource with the window's status text.</param>
        [TestMethod]
        [DataRow(UpdateProgressKind.Checking, RemoteUpdateJobState.Checking, nameof(LanguageResources.CheckingForUpdates))]
        [DataRow(UpdateProgressKind.Extracting, RemoteUpdateJobState.Verifying, nameof(LanguageResources.UpdaterExtracting))]
        [DataRow(UpdateProgressKind.Verifying, RemoteUpdateJobState.Verifying, nameof(LanguageResources.UpdaterVerifying))]
        [DataRow(UpdateProgressKind.CleaningUp, RemoteUpdateJobState.Applying, nameof(LanguageResources.UpdaterApplying))]
        [DataRow((UpdateProgressKind)(-1), RemoteUpdateJobState.None, nameof(LanguageResources.UpdaterStatus))]
        public async Task ProgressMatchesTheDisplayedAndPublishedStates(UpdateProgressKind kind, RemoteUpdateJobState state, string resourceName)
        {
            // Arrange
            using var installation = new InstallationFixture();
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    RemoteUpdateJobID      = "progress-job",
                    RemoteUpdateStatusPath = installation.StatusPath,
                }, new RecordingProcessManager());
            IProgress<UpdateProgress> progress = viewModel;

            // Act
            progress.Report(UpdateProgress.Indeterminate(kind, "Raw progress status"));

            // Assert
            var status = await ReadStatusAsync(installation.StatusPath);
            Assert.AreEqual("progress-job", status.JobID);
            Assert.AreEqual(state, status.State);
            Assert.AreEqual("Raw progress status", status.Message);
            Assert.IsNull(status.ProgressPercent);
            Assert.IsTrue(viewModel.IsProgressIndeterminate);
            Assert.AreEqual(LanguageResources.ResourceManager.GetString(resourceName, LanguageResources.Culture), viewModel.StatusText);
        }

        /// <summary>
        /// Verifies that an unavailable status file does not prevent reporting a failure in the updater.
        /// </summary>
        [TestMethod]
        public async Task FailedStatusPublicationStillReportsAnErrorExitCode()
        {
            // Arrange
            using var installation = new InstallationFixture();
            Directory.CreateDirectory(installation.StatusPath);
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    RemoteUpdateJobID      = "invalid-job",
                    RemoteUpdateStatusPath = installation.StatusPath,
                    SkipUserOptOut         = true,
                }, new RecordingProcessManager());

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(1, exitCode);
            Assert.IsTrue(viewModel.CanClose);
            StringAssert.Contains(viewModel.StatusText, "Update source directory was not provided.");
            Assert.IsTrue(Directory.Exists(installation.StatusPath));
        }

        /// <summary>
        /// Verifies that an interactive remote failure publishes a terminal result and requests an error exit.
        /// </summary>
        [TestMethod]
        public async Task InteractiveRemoteFailurePublishesTheErrorAndRequestsExit()
        {
            // Arrange
            using var installation = new InstallationFixture();
            var processes = new RecordingProcessManager();
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    Mode                   = UpdaterLaunchMode.StartSelfUpdate,
                    RemoteUpdateJobID      = "interactive-job",
                    RemoteUpdateStatusPath = installation.StatusPath,
                }, processes);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            var status = await ReadStatusAsync(installation.StatusPath);
            Assert.AreEqual(1, exitCode);
            Assert.AreEqual(RemoteUpdateJobState.Failed, status.State);
            Assert.AreEqual("interactive-job", status.JobID);
            Assert.AreEqual(viewModel.StatusText, status.Message);
            Assert.IsFalse(status.CanCancel);
            StringAssert.Contains(status.Message, "Update source directory was not provided.");
            Assert.IsEmpty(processes.Stops);
            Assert.IsEmpty(processes.RestartedContents);
        }

        /// <summary>
        /// Verifies that a remote update proceeds to the updater copy when its cancellation window expires.
        /// </summary>
        [TestMethod]
        public async Task UncanceledRemoteUpdateHandsOffAfterTheCountdown()
        {
            // Arrange
            using var installation = new InstallationFixture();
            using var http          = new HttpClient(new FixtureReleaseHandler());
            using var releases      = new GitHubReleaseClient("fixture", "updates", http);
            var processes = new RecordingProcessManager();
            var viewModel = new UpdaterWindowViewModel(
                new UpdaterArguments
                {
                    CallingApplicationPath         = installation.ApplicationPath,
                    Mode                           = UpdaterLaunchMode.StartRemoteUpdate,
                    RemoteUpdateCancellationPath   = installation.CancellationPath,
                    RemoteUpdateJobID              = "timed-job",
                    RemoteUpdateStatusPath         = installation.StatusPath,
                    UserCancellationTimeoutSeconds = 1,
                }, processes, releases);

            // Act
            var exitCode = await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(0, exitCode);
            Assert.IsFalse(viewModel.CanCancel);
            Assert.IsFalse(File.Exists(installation.CancellationPath));
            Assert.IsNotNull(processes.LaunchedArguments);
            Assert.AreEqual("timed-job", UpdaterArgumentParser.Parse(processes.LaunchedArguments).RemoteUpdateJobID);
        }

        #endregion

        #region Private

        /// <summary>
        /// Reads a status document written by the updater.
        /// </summary>
        /// <param name="path">The exported status file.</param>
        /// <returns>The deserialized remote update status.</returns>
        private static async Task<RemoteUpdateStatus> ReadStatusAsync(string path)
        {
            var jsonOptions = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter() },
            };

            return JsonSerializer.Deserialize<RemoteUpdateStatus>(await File.ReadAllTextAsync(path), jsonOptions);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Creates a private installation directory with replaceable binaries and preserved data.
        /// </summary>
        private sealed class InstallationFixture : IDisposable
        {
            /// <summary>
            /// Initializes the application's files and remote job paths.
            /// </summary>
            public InstallationFixture()
            {
                _root                = Directory.CreateTempSubdirectory();
                ApplicationDirectory = _root.CreateSubdirectory("Sample installation").FullName;
                ApplicationPath      = Path.Combine(ApplicationDirectory, HardwareMonitorUpdateDefaults.ApplicationExecutableName);
                ConfigurationPath    = Path.Combine(Directory.CreateDirectory(HardwareMonitorStoragePaths.GetDataDirectory(ApplicationDirectory)).FullName, "preferences.json");
                StatusPath           = Path.Combine(_root.FullName, "status.json");
                CancellationPath     = Path.Combine(_root.FullName, "cancel");

                File.WriteAllText(ApplicationPath, "old application");
                File.WriteAllText(ConfigurationPath, "private settings");
            }

            /// <summary>
            /// Stores the private directory owned by this fixture.
            /// </summary>
            private readonly DirectoryInfo _root;

            /// <summary>
            /// Gets the directory containing the application binaries.
            /// </summary>
            public string ApplicationDirectory { get; }

            /// <summary>
            /// Gets the application's original executable path.
            /// </summary>
            public string ApplicationPath { get; }

            /// <summary>
            /// Gets the file inside the preserved user-data directory.
            /// </summary>
            public string ConfigurationPath { get; }

            /// <summary>
            /// Gets the remote job's status file.
            /// </summary>
            public string StatusPath { get; }

            /// <summary>
            /// Gets the remote job's cancellation marker.
            /// </summary>
            public string CancellationPath { get; }

            /// <inheritdoc/>
            public void Dispose()
            {
                _root.Delete(true);
            }
        }

        /// <summary>
        /// Records process operations and reads the installation content at each simulated restart.
        /// </summary>
        private sealed class RecordingProcessManager : IUpdaterProcessManager
        {
            /// <summary>
            /// Initializes the recorder with simulated process outcomes.
            /// </summary>
            /// <param name="failedRestarts">The number of initial restart attempts that throw.</param>
            /// <param name="stopTask">The stop operation to return, or null for a successful stop.</param>
            /// <param name="cleanupFailure">The exception to throw for cleanup, or null for successful cleanup.</param>
            public RecordingProcessManager(int failedRestarts = 0, Task stopTask = null, Exception cleanupFailure = null)
            {
                _failedRestarts = failedRestarts;
                _stopTask       = stopTask ?? Task.CompletedTask;
                _cleanupFailure = cleanupFailure;
            }

            /// <summary>
            /// Stores the number of initial restart attempts that throw.
            /// </summary>
            private readonly int _failedRestarts;

            /// <summary>
            /// Stores the task that represents the simulated stop operation.
            /// </summary>
            private readonly Task _stopTask;

            /// <summary>
            /// Stores the simulated cleanup failure.
            /// </summary>
            private readonly Exception _cleanupFailure;

            /// <summary>
            /// Signals that the recording process manager received a stop request.
            /// </summary>
            private readonly TaskCompletionSource _stopStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets the calling process IDs received by the stop operation.
            /// </summary>
            public List<int?> Stops { get; } = new();

            /// <summary>
            /// Gets the status path received in the latest stop request.
            /// </summary>
            public string StopStatusPath { get; private set; }

            /// <summary>
            /// Gets a task that completes when the process manager receives a stop request.
            /// </summary>
            public Task StopStarted => _stopStarted.Task;

            /// <summary>
            /// Gets the contents found at the executable path during each restart.
            /// </summary>
            public List<string> RestartedContents { get; } = new();

            /// <summary>
            /// Gets the directories scheduled for cleanup.
            /// </summary>
            public List<string> CleanupDirectories { get; } = new();

            /// <summary>
            /// Gets the arguments for the temporary updater, if a launch was requested.
            /// </summary>
            public IReadOnlyList<string> LaunchedArguments { get; private set; }

            /// <inheritdoc/>
            public Task StopApplicationProcessesAsync(string sourceDirectory, int? callingProcessID, string remoteUpdateStatusPath)
            {
                Stops.Add(callingProcessID);

                StopStatusPath = remoteUpdateStatusPath;
                _stopStarted.TrySetResult();

                return _stopTask;
            }

            /// <inheritdoc/>
            public Task RestartApplicationAsync(string sourceDirectory, string callingApplicationPath, string remoteUpdateStatusPath)
            {
                RestartedContents.Add(File.ReadAllText(callingApplicationPath));

                return RestartedContents.Count <= _failedRestarts
                    ? Task.FromException(new IOException("Restart failed."))
                    : Task.CompletedTask;
            }

            /// <inheritdoc/>
            public void LaunchTemporaryUpdater(IReadOnlyList<string> arguments)
            {
                LaunchedArguments = arguments;
            }

            /// <inheritdoc/>
            public void ScheduleTemporaryDirectoryCleanup(string directory)
            {
                CleanupDirectories.Add(directory);

                if (_cleanupFailure != null)
                {
                    throw _cleanupFailure;
                }
            }
        }

        /// <summary>
        /// Serves release metadata, package bytes and checksum from memory.
        /// </summary>
        private sealed class FixtureReleaseHandler : HttpMessageHandler
        {
            /// <summary>
            /// Creates a release with a small package and its optional mismatching checksum.
            /// </summary>
            /// <param name="version">The released version tag.</param>
            /// <param name="validChecksum">Whether to publish the computed digest.</param>
            public FixtureReleaseHandler(string version = "8.0.0", bool validChecksum = true)
            {
                _version = version;
                _package = CreatePackage();
                _digest  = validChecksum
                    ? Convert.ToHexString(SHA3_512.HashData(_package))
                    : new string('0', 128);
            }

            /// <summary>
            /// Names the in-memory release archive.
            /// </summary>
            private const string PackageName = HardwareMonitorUpdateDefaults.ProductToken + ".zip";

            /// <summary>
            /// Stores the release's version tag.
            /// </summary>
            private readonly string _version;

            /// <summary>
            /// Stores the archive downloaded by the workflow.
            /// </summary>
            private readonly byte[] _package;

            /// <summary>
            /// Stores the digest supplied with the release.
            /// </summary>
            private readonly string _digest;

            /// <summary>
            /// Gets the number of requests handled in memory.
            /// </summary>
            public int Requests { get; private set; }

            /// <inheritdoc/>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ++Requests;

                HttpContent content = request.RequestUri.AbsolutePath switch
                {
                    "/repos/fixture/updates/releases/latest" => new StringContent(
                        $$"""
                        {"tag_name":"{{_version}}","assets":[
                            {"name":"{{PackageName}}","browser_download_url":"https://fixture.invalid/package"},
                            {"name":"{{PackageName}}.sha3-512","browser_download_url":"https://fixture.invalid/checksum"}]}
                        """),
                    "/package" => new ByteArrayContent(_package),
                    "/checksum" => new StringContent(_digest + "  " + PackageName),
                    _ => throw new InvalidOperationException("Unexpected release request: " + request.RequestUri),
                };

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            }

            /// <summary>
            /// Creates an archive containing both required application entries.
            /// </summary>
            /// <returns>The encoded ZIP archive.</returns>
            private static byte[] CreatePackage()
            {
                using var stream = new MemoryStream();

                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    WriteArchiveEntry(archive, HardwareMonitorUpdateDefaults.ApplicationExecutableName, "new application");
                    WriteArchiveEntry(archive, HardwareMonitorUpdateDefaults.ApplicationAssemblyName, "managed application");
                }

                return stream.ToArray();
            }

            /// <summary>
            /// Writes one textual file into the synthetic archive.
            /// </summary>
            /// <param name="archive">The open ZIP archive.</param>
            /// <param name="name">The file name inside the archive.</param>
            /// <param name="contents">The file contents.</param>
            private static void WriteArchiveEntry(ZipArchive archive, string name, string contents)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(contents);
            }
        }

        #endregion
    }
}
