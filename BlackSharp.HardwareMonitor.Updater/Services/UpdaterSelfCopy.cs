// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.Core.Security;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.Platform.Startup.Security;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Provides the updater self copy implementation used by the hardware monitoring system.
    /// </summary>
    internal static class UpdaterSelfCopy
    {
        #region Public

        /// <summary>
        /// Creates a private temporary copy of the current updater deployment.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The executable or managed entry assembly in the private copy.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        public static string CreateTemporaryCopy(CancellationToken cancellationToken = default)
        {
            var directory = AppContext.BaseDirectory;
            var entryPath = ResolveApplicationPath(directory, Assembly.GetEntryAssembly()?.GetName().Name, Environment.ProcessPath);

            return CreateTemporaryCopy(directory, entryPath, cancellationToken);
        }

        /// <summary>
        /// Starts the copied updater with the supplied arguments.
        /// </summary>
        /// <param name="updaterPath">The updater path used by the operation.</param>
        /// <param name="args">The arguments forwarded to the copied updater.</param>
        /// <returns>The caller-owned process handle, or null if no process handle is returned by the platform.</returns>
        public static Process StartTemporaryCopy(string updaterPath, IEnumerable<string> args)
        {
            var startInfo = CreateStartInfo(updaterPath, args);

            return Process.Start(startInfo);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Copies a deployment into a private directory.
        /// </summary>
        /// <param name="sourceDirectory">The deployment directory to copy.</param>
        /// <param name="applicationPath">The updater entry file within the source deployment.</param>
        /// <param name="cancellationToken">A token that cancels copying the deployment.</param>
        /// <returns>The updater entry file in the private temporary copy.</returns>
        /// <exception cref="FileNotFoundException">The updater entry file is missing from the copied deployment.</exception>
        internal static string CreateTemporaryCopy(
            string sourceDirectory,
            string applicationPath,
            CancellationToken cancellationToken = default)
        {
            var targetDirectory = SecureTemporaryDirectory.Create(
                HardwareMonitorUpdateDefaults.UpdaterTemporaryDirectoryName + "-");

            try
            {
                // Copy each application subdirectory but exclude the user's portable data directory.
                foreach (var directory in Directory.EnumerateDirectories(sourceDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (string.Equals(
                            Path.GetFileName(directory),
                            HardwareMonitorStoragePaths.DataDirectoryName,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    DirectoryUtilities.Copy(
                        directory,
                        Path.Combine(targetDirectory, Path.GetFileName(directory)),
                        cancellationToken);
                }

                // Copy the deployment's top-level files into the temporary updater directory.
                foreach (var file in Directory.EnumerateFiles(sourceDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    File.Copy(file, Path.Combine(targetDirectory, Path.GetFileName(file)));
                }

                var targetExecutablePath = Path.Combine(targetDirectory, Path.GetFileName(applicationPath));

                if (!File.Exists(targetExecutablePath))
                {
                    throw new FileNotFoundException("Temporary updater executable was not created.", targetExecutablePath);
                }

                return targetExecutablePath;
            }
            catch
            {
                try
                {
                    Directory.Delete(targetDirectory, true);
                }
                catch (IOException)
                {
                    // Preserve the original copy failure if the private directory cannot be removed.
                }
                catch (UnauthorizedAccessException)
                {
                    // Preserve the original copy failure if cleanup permissions have changed.
                }

                throw;
            }
        }

        /// <summary>
        /// Selects the deployment launcher, managed entry assembly or current executable.
        /// </summary>
        /// <param name="baseDirectory">The updater deployment directory.</param>
        /// <param name="entryAssemblyName">The managed entry assembly's simple name.</param>
        /// <param name="processPath">The current process executable path.</param>
        /// <returns>The path of the chosen entry point.</returns>
        /// <exception cref="FileNotFoundException">No entry point exists at the supplied locations.</exception>
        internal static string ResolveApplicationPath(string baseDirectory, string entryAssemblyName, string processPath)
        {
            var executablePath = Path.Combine(baseDirectory, entryAssemblyName + ".exe");

            if (!string.IsNullOrWhiteSpace(entryAssemblyName) && File.Exists(executablePath))
            {
                return executablePath;
            }

            // Retain a directly executing launcher in this deployment, including extensionless Unix launchers.
            if (!string.IsNullOrWhiteSpace(processPath) && !IsDotNetHost(processPath)
             && File.Exists(processPath)
             && string.Equals(Path.GetDirectoryName(processPath)?.TrimEnd(Path.DirectorySeparatorChar),
                 baseDirectory.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                return processPath;
            }

            var assemblyPath = Path.Combine(baseDirectory, entryAssemblyName + ".dll");

            if (!string.IsNullOrWhiteSpace(entryAssemblyName) && File.Exists(assemblyPath))
            {
                return assemblyPath;
            }

            if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
            {
                return processPath;
            }

            throw new FileNotFoundException("Current updater executable was not found.");
        }

        /// <summary>
        /// Builds the copied updater's process configuration and forwards its argument values.
        /// </summary>
        /// <param name="updaterPath">The copied updater entry point.</param>
        /// <param name="arguments">The argument values for the copied updater.</param>
        /// <returns>The process configuration for the copied updater.</returns>
        internal static ProcessStartInfo CreateStartInfo(string updaterPath, IEnumerable<string> arguments)
        {
            bool managed = string.Equals(Path.GetExtension(updaterPath), ".dll", StringComparison.OrdinalIgnoreCase);
            var start = new ProcessStartInfo
            {
                FileName         = managed ? GetDotNetHostPath() : updaterPath,
                UseShellExecute  = false,
                WorkingDirectory = Path.GetDirectoryName(updaterPath),
                CreateNoWindow   = true,
            };

            if (managed)
            {
                start.ArgumentList.Add(updaterPath);
            }

            // Forward each argument as a separate process argument value.
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            return start;
        }

        #endregion

        #region Private

        /// <summary>
        /// Resolves the host belonging to the running runtime.
        /// </summary>
        /// <returns>The absolute path of the runtime host, validated before elevated execution.</returns>
        private static string GetDotNetHostPath()
        {
            var processPath = Environment.ProcessPath;

            var hostPath = !string.IsNullOrWhiteSpace(processPath) && IsDotNetHost(processPath)
                ? processPath
                : Path.GetFullPath(Path.Combine(
                    RuntimeEnvironment.GetRuntimeDirectory(),
                    "..",
                    "..",
                    "..",
                    PlatformOperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));

            if (ProcessPrivilege.IsElevated)
            {
                TrustedExecutablePath.EnsureTrusted(hostPath);
            }

            return hostPath;
        }

        /// <summary>
        /// Determines whether a path identifies the dotnet runtime host.
        /// </summary>
        /// <param name="path">The process executable path to inspect.</param>
        /// <returns>
        /// <see langword="true"/> when the filename identifies dotnet; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsDotNetHost(string path)
        {
            return string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase);
        }

        #endregion
    }
}
