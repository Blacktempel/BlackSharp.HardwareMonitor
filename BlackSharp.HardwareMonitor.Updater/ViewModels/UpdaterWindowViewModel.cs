// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.Updater.ViewModels
{
    /// <summary>
    /// Provides presentation state and commands for updater window.
    /// </summary>
    public sealed class UpdaterWindowViewModel : ViewModelBase, IProgress<UpdateProgress>
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdaterWindowViewModel"/> class.
        /// </summary>
        /// <param name="args">The args used by the operation.</param>
        public UpdaterWindowViewModel(IReadOnlyList<string> args)
            : this(UpdaterArgumentParser.Parse(args), new UpdaterProcessManager())
        {
        }

        /// <summary>
        /// Initializes the update workflow with its process manager and optional release client.
        /// </summary>
        /// <param name="args">The parsed updater invocation.</param>
        /// <param name="processManager">The manager for stopping, restarting and replacing updater processes.</param>
        /// <param name="releaseClient">The caller-owned release client, or null to create one for the product repository.</param>
        internal UpdaterWindowViewModel(
            UpdaterArguments args,
            IUpdaterProcessManager processManager,
            GitHubReleaseClient releaseClient = null)
        {
            _args               = args;
            _processManager     = processManager;
            _releaseClient      = releaseClient;
            _diagnostics        = new UpdaterDiagnostics(_args.Mode, _args.CallingApplicationPath);
            _remoteStatusWriter = new RemoteUpdateStatusWriter(_args, _diagnostics);
            CancelCommand       = new RelayCommand(CancelRemoteUpdate, () => CanCancel);
            CloseCommand        = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty), () => CanClose);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the args state associated with this instance.
        /// </summary>
        private readonly UpdaterArguments _args;

        /// <summary>
        /// Manages application and temporary updater process lifetimes.
        /// </summary>
        private readonly IUpdaterProcessManager _processManager;

        /// <summary>
        /// Stores a caller-owned release client when one is supplied.
        /// </summary>
        private readonly GitHubReleaseClient _releaseClient;

        /// <summary>
        /// Stores the diagnostic log for this updater invocation.
        /// </summary>
        private readonly UpdaterDiagnostics _diagnostics;

        /// <summary>
        /// Stores the remote status writer state associated with this instance.
        /// </summary>
        private readonly RemoteUpdateStatusWriter _remoteStatusWriter;

        /// <summary>
        /// Stores the private download directory owned by the current updater workflow.
        /// </summary>
        private string _downloadDirectory;

        /// <summary>
        /// Stores whether the current operation has no measurable progress yet.
        /// </summary>
        private bool _isProgressIndeterminate = true;

        /// <summary>
        /// Stores the progress percentage of the current operation.
        /// </summary>
        private double _progress;

        /// <summary>
        /// Defines how long a visible remote updater keeps an error on screen before closing.
        /// </summary>
        private static readonly TimeSpan s_remoteFailureDisplayDuration = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Stores the started state associated with this instance.
        /// </summary>
        private bool _started;

        /// <summary>
        /// Stores the status text displayed in the updater window.
        /// </summary>
        private string _statusText = LanguageResources.UpdaterStatus;

        /// <summary>
        /// Stores whether cancellation is currently available.
        /// </summary>
        private bool _canCancel;

        /// <summary>
        /// Stores whether the updater window may be closed.
        /// </summary>
        private bool _canClose;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets a value indicating whether the progress indeterminate condition is present.
        /// </summary>
        public bool IsProgressIndeterminate
        {
            get => _isProgressIndeterminate;
            private set => SetField(ref _isProgressIndeterminate, value);
        }

        /// <summary>
        /// Gets or sets the progress.
        /// </summary>
        public double Progress
        {
            get => _progress;
            private set => SetField(ref _progress, value);
        }

        /// <summary>
        /// Gets or sets the status text.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetField(ref _statusText, value);
        }

        /// <summary>
        /// Gets a value indicating whether cel command can be performed.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        /// <summary>
        /// Gets or sets a value indicating whether cancel can be performed.
        /// </summary>
        public bool CanCancel
        {
            get => _canCancel;
            private set
            {
                if (SetField(ref _canCancel, value))
                {
                    CancelCommand.NotifyCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// Gets a value indicating whether the updater can be closed after reaching a terminal state.
        /// </summary>
        public bool CanClose
        {
            get => _canClose;
            private set
            {
                if (SetField(ref _canClose, value))
                {
                    CloseCommand.NotifyCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// Gets the command that closes the updater after an error.
        /// </summary>
        public IRelayCommand CloseCommand { get; }

        #endregion

        #region Public

        /// <summary>
        /// Runs the update mode selected by the invocation.
        /// </summary>
        /// <returns>The requested application exit code, or null to leave the updater open.</returns>
        public async Task<int?> StartAsync()
        {
            // The view can be loaded more than once; only the first activation may execute the
            // command-line-selected update workflow.
            if (_started)
            {
                return null;
            }

            _started = true;

            try
            {
                // Self-update preparation and the actual application update are separate modes so
                // the updater can replace binaries that were locked by the parent process.
                switch (_args.Mode)
                {
                    case UpdaterLaunchMode.StartUpdate:
                    {
                        return await PrepareSelfUpdateAsync();
                    }
                    case UpdaterLaunchMode.StartSelfUpdate:
                    {
                        return await ApplySelfUpdateAsync();
                    }
                    case UpdaterLaunchMode.StartRemoteUpdate:
                    {
                        return await PrepareRemoteUpdateAsync();
                    }
                    default:
                    {
                        IsProgressIndeterminate = false;
                        Progress                = 0.0;

                        StatusText = HardwareMonitorTranslation.UpdaterManualStartWarning(AppContext.BaseDirectory);
                        return null;
                    }
                }
            }
            catch (Exception ex)
            {
                CleanupDownloads();

                var failureDetails = _diagnostics.CreateUserMessage(ex);

                CanCancel               = false;
                CanClose                = true;
                IsProgressIndeterminate = false;
                Progress                = 0.0;
                StatusText              = HardwareMonitorTranslation.UpdaterFailed(failureDetails);

                try
                {
                    _remoteStatusWriter.Write(RemoteUpdateJobState.Failed, StatusText);
                }
                catch
                {
                    // Failure handling must still close or remain actionable when status persistence is unavailable.
                }

                if (IsRemoteUpdate())
                {
                    if (!_args.SkipUserOptOut)
                    {
                        await Task.Delay(s_remoteFailureDisplayDuration).ConfigureAwait(false);
                    }

                    return 1;
                }

                return null;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Downloads, verifies and applies the selected release. Restores the original installation on failure.
        /// </summary>
        /// <returns>The success exit code.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        private async Task<int> ApplySelfUpdateAsync()
        {
            if (string.IsNullOrWhiteSpace(_args.SourceDirectory))
            {
                throw new InvalidOperationException("Update source directory was not provided.");
            }

            var sourceDirectory        = Path.GetFullPath(_args.SourceDirectory);
            var callingApplicationPath = Path.Combine(sourceDirectory, Path.GetFileName(_args.CallingApplicationPath));
            var currentVersion         = GetApplicationVersion(callingApplicationPath);

            // Remote status is written before network work begins so the calling application can display progress immediately.
            _remoteStatusWriter.Write(RemoteUpdateJobState.Downloading, LanguageResources.UpdaterDownloading, 0);

            var downloadDirectory = _downloadDirectory = SecureTemporaryDirectory.Create(
                HardwareMonitorUpdateDefaults.UpdateDownloadDirectoryName + "-");

            using GitHubReleaseUpdater updater = CreateReleaseUpdater();

            IProgress<UpdateProgress> progress = this;

            StatusText = LanguageResources.UpdaterDownloading;

            var package = await updater
                .DownloadLatestPackageAsync(
                    currentVersion,
                    downloadDirectory,
                    progress,
                    allowCurrentVersion: _args.Repair)
                .ConfigureAwait(false);

            if (package == null)
            {
                CleanupDownloads();

                return await ReportNoUpdateAsync(currentVersion).ConfigureAwait(false);
            }

            var applier = new UpdatePackageApplier();
            var hashVerifier = new PackageHashVerifier();

            StatusText = LanguageResources.UpdaterVerifying;
            hashVerifier.VerifyFile(package.FilePath, package.ChecksumFilePath);

            _remoteStatusWriter.Write(RemoteUpdateJobState.Verifying, StatusText, 100);

            using var preparedPackage = await applier
                .PreparePackageAsync(
                    package.FilePath,
                    new UpdatePackageOptions
                    {
                        RequiredApplicationFiles =
                        [
                            HardwareMonitorUpdateDefaults.ApplicationExecutableName,
                            HardwareMonitorUpdateDefaults.ApplicationAssemblyName,
                        ],
                        PreservedDirectoryNames = new[] { HardwareMonitorStoragePaths.DataDirectoryName },
                        SignatureVerification   = _args.SignatureVerification,
                        TargetDirectory         = sourceDirectory,
                    },
                    progress)
                .ConfigureAwait(false);

            StatusText = LanguageResources.UpdaterApplying;
            _remoteStatusWriter.Write(RemoteUpdateJobState.Applying, StatusText, 100);

            // A shutdown failure leaves the installation untouched.
            await _processManager
                .StopApplicationProcessesAsync(sourceDirectory, _args.CallingProcessID, _args.RemoteUpdateStatusPath)
                .ConfigureAwait(false);

            try
            {
                preparedPackage.Apply(progress);

                _remoteStatusWriter.Write(
                    RemoteUpdateJobState.Restarting,
                    LanguageResources.UpdaterCompleted,
                    100,
                    currentVersion.ToString(),
                    package.Release.Version.ToString());

                await _processManager
                    .RestartApplicationAsync(sourceDirectory, callingApplicationPath, _args.RemoteUpdateStatusPath)
                    .ConfigureAwait(false);

                preparedPackage.Commit(progress);
            }
            catch (Exception updateException)
            {
                try
                {
                    await _processManager
                        .StopApplicationProcessesAsync(sourceDirectory, null, _args.RemoteUpdateStatusPath)
                        .ConfigureAwait(false);

                    preparedPackage.Rollback(progress);

                    await _processManager
                        .RestartApplicationAsync(sourceDirectory, callingApplicationPath, _args.RemoteUpdateStatusPath)
                        .ConfigureAwait(false);
                }
                catch (Exception recoveryException)
                {
                    throw new AggregateException(
                        "The update failed and the previous installation could not be restored and restarted.",
                        updateException,
                        recoveryException);
                }

                throw new InvalidOperationException(
                    "The update failed. The previous installation was restored and restarted.",
                    updateException);
            }

            StatusText = LanguageResources.UpdaterCompleted;

            _remoteStatusWriter.Write(
                RemoteUpdateJobState.Completed,
                StatusText,
                100,
                currentVersion.ToString(),
                package.Release.Version.ToString());

            preparedPackage.Dispose();

            CleanupDownloads();

            try
            {
                _processManager.ScheduleTemporaryDirectoryCleanup(AppContext.BaseDirectory);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
            {
                _diagnostics.LogWarning("Could not schedule temporary updater cleanup.", exception);
            }

            if (!_args.SkipUserOptOut)
            {
                await Task.Delay(500).ConfigureAwait(false);
            }

            return 0;
        }

        /// <inheritdoc/>
        void IProgress<UpdateProgress>.Report(UpdateProgress progress)
        {
            StatusText = GetUpdateProgressText(progress.Kind);

            if (progress.Percent.HasValue)
            {
                IsProgressIndeterminate = false;
                Progress                = progress.Percent.Value;
            }
            else
            {
                IsProgressIndeterminate = true;
            }

            _remoteStatusWriter.Write(MapRemoteUpdateState(progress.Kind), progress.Status, progress.Percent);
        }

        /// <summary>
        /// Determines whether cel remote update.
        /// </summary>
        private void CancelRemoteUpdate()
        {
            if (!CanCancel || string.IsNullOrWhiteSpace(_args.RemoteUpdateCancellationPath))
            {
                return;
            }

            var path      = Path.GetFullPath(_args.RemoteUpdateCancellationPath);
            var directory = Path.GetDirectoryName(path);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // The service and updater communicate cancellation through this marker because they run in separate processes.
            FileUtilities.WriteAllTextAtomic(path, DateTimeOffset.UtcNow.ToString("O"));
        }

        /// <summary>
        /// Determines whether the current updater invocation belongs to a remote update job.
        /// </summary>
        /// <returns><see langword="true"/> for a remote update invocation; otherwise, <see langword="false"/>.</returns>
        private bool IsRemoteUpdate()
        {
            return !string.IsNullOrWhiteSpace(_args.RemoteUpdateJobID);
        }

        /// <summary>
        /// Determines whether remote update canceled.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private bool IsRemoteUpdateCanceled()
        {
            return !string.IsNullOrWhiteSpace(_args.RemoteUpdateCancellationPath)
                && File.Exists(_args.RemoteUpdateCancellationPath);
        }

        /// <summary>
        /// Resolves library progress states to text owned by the application localization resources.
        /// </summary>
        /// <param name="kind">The semantic update progress state.</param>
        /// <returns>The localized progress text.</returns>
        private static string GetUpdateProgressText(UpdateProgressKind kind)
        {
            switch (kind)
            {
                case UpdateProgressKind.Checking:
                    return LanguageResources.CheckingForUpdates;
                case UpdateProgressKind.Downloading:
                    return LanguageResources.UpdaterDownloading;
                case UpdateProgressKind.Extracting:
                    return LanguageResources.UpdaterExtracting;
                case UpdateProgressKind.Verifying:
                    return LanguageResources.UpdaterVerifying;
                case UpdateProgressKind.Replacing:
                case UpdateProgressKind.CleaningUp:
                    return LanguageResources.UpdaterApplying;
                case UpdateProgressKind.Completed:
                    return LanguageResources.UpdaterCompleted;
                default:
                    return LanguageResources.UpdaterStatus;
            }
        }

        /// <summary>
        /// Maps remote update state.
        /// </summary>
        /// <param name="kind">The kind used by the operation.</param>
        /// <returns>The value produced by map remote update state.</returns>
        private static RemoteUpdateJobState MapRemoteUpdateState(UpdateProgressKind kind)
        {
            return kind switch
            {
                UpdateProgressKind.Checking    => RemoteUpdateJobState.Checking,
                UpdateProgressKind.Downloading => RemoteUpdateJobState.Downloading,
                UpdateProgressKind.Extracting  => RemoteUpdateJobState.Verifying,
                UpdateProgressKind.Verifying   => RemoteUpdateJobState.Verifying,
                UpdateProgressKind.Replacing   => RemoteUpdateJobState.Applying,
                UpdateProgressKind.CleaningUp  => RemoteUpdateJobState.Applying,
                UpdateProgressKind.Completed   => RemoteUpdateJobState.Completed,
                _                              => RemoteUpdateJobState.None,
            };
        }

        /// <summary>
        /// Runs the remote update's cancellation window and prepares the requested release.
        /// </summary>
        /// <returns>The success exit code.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        private async Task<int> PrepareRemoteUpdateAsync()
        {
            // Service-initiated updates use a job/status-file pair so progress survives the updater process boundary.
            if (string.IsNullOrWhiteSpace(_args.RemoteUpdateJobID)
             || string.IsNullOrWhiteSpace(_args.RemoteUpdateStatusPath))
            {
                throw new InvalidOperationException("Remote update arguments are incomplete.");
            }

            if (_args.SkipUserOptOut)
            {
                return await PrepareSelfUpdateAsync().ConfigureAwait(false);
            }

            CanCancel = true;

            // Check the cancellation marker and publish the remaining time on each countdown tick.
            for (var remaining = _args.UserCancellationTimeoutSeconds; remaining > 0; --remaining)
            {
                if (IsRemoteUpdateCanceled())
                {
                    break;
                }

                StatusText = HardwareMonitorTranslation.RemoteUpdateCountdown(remaining);

                _remoteStatusWriter.Write(RemoteUpdateJobState.WaitingForUser, StatusText, 0, canCancel: true);

                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }

            CanCancel = false;

            // Read the marker again at the end of the last cancellable tick.
            if (IsRemoteUpdateCanceled())
            {
                return await ReportCanceledUpdateAsync().ConfigureAwait(false);
            }

            return await PrepareSelfUpdateAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Publishes the canceled update state.
        /// </summary>
        /// <returns>The success exit code.</returns>
        private async Task<int> ReportCanceledUpdateAsync()
        {
            StatusText = LanguageResources.RemoteUpdateCanceled;
            _remoteStatusWriter.Write(RemoteUpdateJobState.Canceled, StatusText);

            if (!_args.SkipUserOptOut)
            {
                await Task.Delay(500).ConfigureAwait(false);
            }

            return 0;
        }

        /// <summary>
        /// Publishes the no-update state.
        /// </summary>
        /// <param name="currentVersion">The installed version.</param>
        /// <param name="availableVersion">The latest release version, when known.</param>
        /// <returns>The success exit code.</returns>
        private async Task<int> ReportNoUpdateAsync(Version currentVersion, Version availableVersion = null)
        {
            StatusText = LanguageResources.NoUpdateAvailable;

            _remoteStatusWriter.Write(
                RemoteUpdateJobState.NoUpdate,
                StatusText,
                currentVersion: currentVersion.ToString(),
                availableVersion: availableVersion?.ToString());

            if (!_args.SkipUserOptOut)
            {
                await Task.Delay(1200).ConfigureAwait(false);
            }

            return 0;
        }

        /// <summary>
        /// Retrieves application version.
        /// </summary>
        /// <param name="applicationPath">The application path used by the operation.</param>
        /// <returns>The requested application version.</returns>
        private static Version GetApplicationVersion(string applicationPath)
        {
            if (File.Exists(applicationPath))
            {
                // Prefer the native launcher metadata, but fall back to the managed assembly for framework-dependent apps.
                var versionInfo = FileVersionInfo.GetVersionInfo(applicationPath);

                if (Version.TryParse(versionInfo.FileVersion, out var version))
                {
                    return version;
                }
            }

            var assemblyPath = Path.ChangeExtension(applicationPath, ".dll");

            if (File.Exists(assemblyPath))
            {
                return AssemblyName.GetAssemblyName(assemblyPath).Version ?? new Version(0, 0, 0, 0);
            }

            return new Version(0, 0, 0, 0);
        }

        /// <summary>
        /// Removes only this process's privately reserved download directory.
        /// </summary>
        private void CleanupDownloads()
        {
            var directory = Interlocked.Exchange(ref _downloadDirectory, null);

            if (directory == null)
            {
                return;
            }

            try
            {
                Directory.Delete(directory, true);
            }
            catch (IOException)
            {
                // A retained download must not hide the update result or its original failure.
            }
            catch (UnauthorizedAccessException)
            {
                // Cleanup can be retried after another process releases or restores access to the private directory.
            }
        }

        /// <summary>
        /// Checks the installed version and launches a temporary updater for an available release.
        /// </summary>
        /// <returns>The success exit code.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        private async Task<int> PrepareSelfUpdateAsync()
        {
            if (string.IsNullOrWhiteSpace(_args.CallingApplicationPath)
             || !File.Exists(_args.CallingApplicationPath))
            {
                throw new FileNotFoundException("Calling application was not found.", _args.CallingApplicationPath);
            }

            var currentVersion = GetApplicationVersion(_args.CallingApplicationPath);
            using GitHubReleaseUpdater updater = CreateReleaseUpdater();

            // Repair mode deliberately downloads the current release even when the version comparison reports no update.
            StatusText = LanguageResources.CheckingForUpdates;
            _remoteStatusWriter.Write(RemoteUpdateJobState.Checking, StatusText, currentVersion: currentVersion.ToString());

            var updateCheckResult = await updater
                .CheckForUpdateAsync(currentVersion)
                .ConfigureAwait(false);

            if (IsRemoteUpdateCanceled())
            {
                return await ReportCanceledUpdateAsync().ConfigureAwait(false);
            }

            if (!updateCheckResult.IsUpdateAvailable && !_args.Repair)
            {
                return await ReportNoUpdateAsync(currentVersion, updateCheckResult.LatestVersion).ConfigureAwait(false);
            }

            StatusText = LanguageResources.UpdaterPreparing;

            _processManager.LaunchTemporaryUpdater(UpdaterArgumentParser.CreateSelfUpdateArguments(_args));

            return 0;
        }

        /// <summary>
        /// Creates release updater.
        /// </summary>
        /// <returns>A new release updater instance.</returns>
        private GitHubReleaseUpdater CreateReleaseUpdater()
        {
            return new GitHubReleaseUpdater(
                HardwareMonitorUpdateDefaults.RepositoryOwner,
                HardwareMonitorUpdateDefaults.RepositoryName,
                _releaseClient,
                HardwareMonitorUpdateDefaults.ProductToken);
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when the close command dismisses a failed update.
        /// </summary>
        public event EventHandler CloseRequested;

        #endregion
    }
}
