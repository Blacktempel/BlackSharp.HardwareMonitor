// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Diagnostics;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Coordinates application processes and the temporary deployment of the updater.
    /// </summary>
    internal sealed class UpdaterProcessManager : IUpdaterProcessManager
    {
        #region Fields

        /// <summary>
        /// Defines how long a restarted process must remain alive to pass startup verification.
        /// </summary>
        private static readonly TimeSpan s_restartValidationDuration = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Limits the exit wait after the updater terminates a desktop process.
        /// </summary>
        private static readonly TimeSpan s_forcedExitTimeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Specifies the service's configuration command-line argument.
        /// </summary>
        private const string ServiceConfigurationArgument = "--config";

        /// <summary>
        /// Contains the application and tray process names.
        /// </summary>
        private static readonly string[] s_processNames =
        [
            HardwareMonitorUpdateDefaults.ApplicationExecutableBaseName,
            HardwareMonitorUpdateDefaults.TrayExecutableBaseName,
        ];

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task StopApplicationProcessesAsync(string sourceDirectory, int? callingProcessID, string remoteUpdateStatusPath)
        {
            if (callingProcessID.HasValue)
            {
                // Include the invoking process when its executable belongs to the installation.
                await StopProcessByIDAsync(callingProcessID.Value, sourceDirectory)
                    .ConfigureAwait(false);
            }

            // Stop the UI and tray instances that belong to this installation.
            foreach (var processName in s_processNames)
            {
                await StopMatchingProcessesAsync(Process.GetProcessesByName(processName), sourceDirectory)
                    .ConfigureAwait(false);
            }

            var configurationDirectory = ResolveConfigurationDirectory(sourceDirectory, remoteUpdateStatusPath);

            await UpdaterServiceShutdown.StopAsync(sourceDirectory, configurationDirectory).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async Task RestartApplicationAsync(string sourceDirectory, string callingApplicationPath, string remoteUpdateStatusPath)
        {
            var startInfo = CreateRestartCommand(sourceDirectory, callingApplicationPath, remoteUpdateStatusPath);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("The updated application could not be started.");

            await VerifyRestartAsync(process, s_restartValidationDuration).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public void LaunchTemporaryUpdater(IReadOnlyList<string> arguments)
        {
            var temporaryUpdaterPath = UpdaterSelfCopy.CreateTemporaryCopy();

            using var process = UpdaterSelfCopy.StartTemporaryCopy(temporaryUpdaterPath, arguments);
        }

        /// <inheritdoc/>
        public void ScheduleTemporaryDirectoryCleanup(string directory)
        {
            var currentDirectory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
            var userTemp         = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);

            if (!PlatformOperatingSystem.IsWindows())
            {
                if (PlatformOperatingSystem.IsLinux() && IsLinuxUpdaterCopy(currentDirectory, userTemp))
                {
                    try
                    {
                        Directory.Delete(currentDirectory, true);
                    }
                    catch (IOException)
                    {
                        // The completed update remains successful if an executing copy cannot yet be removed.
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // Leave the private executing copy in place when its access permissions have changed.
                    }
                }

                return;
            }

            var systemData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                .TrimEnd(Path.DirectorySeparatorChar);

            var cleanup = CreateWindowsCleanupCommand(currentDirectory, userTemp, systemData, Environment.SystemDirectory);

            if (cleanup != null)
            {
                using var cleanupProcess = Process.Start(cleanup);
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Stops matching application processes and releases the supplied process handles.
        /// </summary>
        /// <param name="processes">The owned candidate process handles.</param>
        /// <param name="sourceDirectory">The installation directory the candidate executables must belong to.</param>
        /// <returns>A task that completes when the candidate handles have been evaluated.</returns>
        internal static async Task StopMatchingProcessesAsync(IEnumerable<Process> processes, string sourceDirectory)
        {
            // Check each supplied process against the installation directory before requesting it to stop.
            foreach (var process in processes)
            {
                using (process)
                {
                    if (IsInstalledApplicationProcess(process, sourceDirectory))
                    {
                        await StopProcessAsync(process).ConfigureAwait(false);
                    }
                }
            }
        }

        /// <summary>
        /// Identifies a non-linked temporary updater directory named by the Linux deployment copier.
        /// </summary>
        /// <param name="directory">The absolute normalized candidate path.</param>
        /// <param name="temporaryRoot">The normalized parent of temporary updater copies.</param>
        /// <returns>Whether the directory has the expected parent, name and file attributes.</returns>
        internal static bool IsLinuxUpdaterCopy(string directory, string temporaryRoot)
        {
            var suffix = GetTemporaryCopySuffix(directory);

            return suffix.Length == 6
                && suffix.All(value => value is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z')
                && string.Equals(Path.GetDirectoryName(directory), temporaryRoot, StringComparison.Ordinal)
                && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0;
        }

        /// <summary>
        /// Constructs the deferred Windows cleanup command for an eligible updater copy.
        /// </summary>
        /// <param name="directory">The absolute normalized candidate path.</param>
        /// <param name="userTemp">The normalized user temporary directory.</param>
        /// <param name="systemData">The normalized shared application-data directory.</param>
        /// <param name="systemDirectory">The directory containing the system command processor.</param>
        /// <returns>The cleanup command, or null for a directory that is not a known temporary deployment.</returns>
        internal static ProcessStartInfo CreateWindowsCleanupCommand(
            string directory,
            string userTemp,
            string systemData,
            string systemDirectory)
        {
            var parent = Path.GetDirectoryName(directory);
            var suffix = GetTemporaryCopySuffix(directory);

            // Only the directly created, randomly named self-copy may be deleted by the detached helper.
            if ((!string.Equals(parent, userTemp, StringComparison.OrdinalIgnoreCase)
              && !string.Equals(parent, systemData, StringComparison.OrdinalIgnoreCase))
             || suffix.Length != 32 || !suffix.All(Uri.IsHexDigit)
             || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            {
                return null;
            }

            var cleanup = new ProcessStartInfo
            {
                FileName         = Path.Combine(systemDirectory, "cmd.exe"),
                Arguments        = "/D /C timeout /T 2 /NOBREAK >NUL & rmdir /S /Q \"%BLACKSHARP_UPDATER_CLEANUP_DIRECTORY%\"",
                WorkingDirectory = systemDirectory,
                CreateNoWindow   = true,
                UseShellExecute  = false,
            };

            cleanup.Environment["BLACKSHARP_UPDATER_CLEANUP_DIRECTORY"] = directory;

            return cleanup;
        }

        /// <summary>
        /// Resolves the installed entry point and constructs the restart command.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="callingApplicationPath">The original calling application.</param>
        /// <param name="remoteUpdateStatusPath">The optional remote status file beside the service settings.</param>
        /// <returns>The executable, working directory, and arguments for the restart.</returns>
        internal static ProcessStartInfo CreateRestartCommand(
            string sourceDirectory,
            string callingApplicationPath,
            string remoteUpdateStatusPath)
        {
            var applicationPath = Path.Combine(sourceDirectory, Path.GetFileName(callingApplicationPath));

            if (!File.Exists(applicationPath))
            {
                applicationPath = Path.Combine(sourceDirectory, HardwareMonitorUpdateDefaults.ApplicationExecutableName);
            }

            bool managed = string.Equals(Path.GetExtension(applicationPath), ".dll", StringComparison.OrdinalIgnoreCase);

            var startInfo = new ProcessStartInfo
            {
                FileName         = managed ? "dotnet" : applicationPath,
                UseShellExecute  = false,
                WorkingDirectory = sourceDirectory,
            };

            if (managed)
            {
                startInfo.ArgumentList.Add(applicationPath);
            }

            var applicationName = Path.GetFileName(applicationPath);

            if (string.Equals(applicationName, HardwareMonitorUpdateDefaults.ServiceExecutableName, StringComparison.OrdinalIgnoreCase)
             || string.Equals(applicationName, HardwareMonitorUpdateDefaults.ServiceAssemblyName, StringComparison.OrdinalIgnoreCase))
            {
                var configurationDirectory = ResolveConfigurationDirectory(sourceDirectory, remoteUpdateStatusPath);

                startInfo.ArgumentList.Add(ServiceConfigurationArgument);
                startInfo.ArgumentList.Add(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(configurationDirectory));
            }

            return startInfo;
        }

        /// <summary>
        /// Checks that the restarted process stays alive for the requested duration.
        /// </summary>
        /// <param name="process">The process started for the updated executable.</param>
        /// <param name="stabilityDuration">The time during which the process must not exit.</param>
        /// <returns>A task that completes when the process remains alive for the requested duration.</returns>
        /// <exception cref="InvalidOperationException">The process exited during verification.</exception>
        internal static async Task VerifyRestartAsync(Process process, TimeSpan stabilityDuration)
        {
            if (await WaitForProcessExitAsync(process, stabilityDuration).ConfigureAwait(false))
            {
                throw new InvalidOperationException(
                    $"The updated application exited during restart validation with code {process.ExitCode}.");
            }
        }

        /// <summary>
        /// Requests closure of the selected process, terminating it if it stays alive.
        /// </summary>
        /// <param name="process">The process verified to belong to the installation.</param>
        /// <returns>A task that completes when the process has stopped.</returns>
        internal static async Task StopProcessAsync(Process process)
        {
            try
            {
                // Request a window close and wait up to three seconds if the request succeeds.
                // Terminate only this process if the window did not close it.
                if (process.HasExited)
                {
                    return;
                }

                if (process.CloseMainWindow())
                {
                    await WaitForProcessExitAsync(process, TimeSpan.FromSeconds(3))
                        .ConfigureAwait(false);
                }

                if (!process.HasExited)
                {
                    process.Kill();

                    if (!await WaitForProcessExitAsync(process, s_forcedExitTimeout).ConfigureAwait(false))
                    {
                        throw new TimeoutException($"Process {process.Id} did not exit.");
                    }
                }
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
            }
        }

        /// <summary>
        /// Stops the process with the specified ID when its executable belongs to the installation.
        /// </summary>
        /// <param name="processID">The process identifier.</param>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <returns>The asynchronous operation.</returns>
        internal static async Task StopProcessByIDAsync(int processID, string sourceDirectory)
        {
            try
            {
                using Process process = Process.GetProcessById(processID);

                if (IsInstalledApplicationProcess(process, sourceDirectory))
                {
                    await StopProcessAsync(process).ConfigureAwait(false);
                }
            }
            catch (ArgumentException)
            {
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Resolves the service configuration directory from the installation or remote job.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="remoteUpdateStatusPath">The optional remote status file beside the service configuration.</param>
        /// <returns>The absolute configuration directory.</returns>
        private static string ResolveConfigurationDirectory(string sourceDirectory, string remoteUpdateStatusPath)
        {
            return string.IsNullOrWhiteSpace(remoteUpdateStatusPath)
                 ? HardwareMonitorStoragePaths.GetConfigurationDirectory(sourceDirectory)
                 : Path.GetDirectoryName(Path.GetFullPath(remoteUpdateStatusPath));
        }

        /// <summary>
        /// Reads the random suffix of a directory named for a temporary updater copy.
        /// </summary>
        /// <param name="directory">The updater deployment's directory path.</param>
        /// <returns>The suffix or an empty string when the name lacks the updater prefix.</returns>
        private static string GetTemporaryCopySuffix(string directory)
        {
            var name   = Path.GetFileName(directory);
            var prefix = HardwareMonitorUpdateDefaults.UpdaterTemporaryDirectoryName + "-";

            return name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : string.Empty;
        }

        /// <summary>
        /// Reads the process's executable path.
        /// </summary>
        /// <param name="process">The candidate application process.</param>
        /// <returns>The executable path, or an empty string if it cannot be read.</returns>
        private static string GetProcessPath(Process process)
        {
            try
            {
                return process.MainModule?.FileName ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Checks whether a process is an installed application that can be closed directly.
        /// </summary>
        /// <param name="process">The candidate application process.</param>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <returns>Whether the executable is installed here and is not the monitoring service.</returns>
        private static bool IsInstalledApplicationProcess(Process process, string sourceDirectory)
        {
            var path = GetProcessPath(process);

            return process.Id != Environment.ProcessId
                && PathUtilities.IsUnderDirectory(path, sourceDirectory)
                && !string.Equals(Path.GetFileName(path), HardwareMonitorUpdateDefaults.ServiceExecutableName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Waits for the process exit until the specified timeout expires.
        /// </summary>
        /// <param name="process">The process to wait for.</param>
        /// <param name="timeout">The maximum wait time.</param>
        /// <returns>Whether the process exited before the timeout.</returns>
        private static async Task<bool> WaitForProcessExitAsync(Process process, TimeSpan timeout)
        {
            using var timeoutSource = new CancellationTokenSource(timeout);

            try
            {
                await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);

                return true;
            }
            catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
            {
                return process.HasExited;
            }
        }

        #endregion
    }
}
