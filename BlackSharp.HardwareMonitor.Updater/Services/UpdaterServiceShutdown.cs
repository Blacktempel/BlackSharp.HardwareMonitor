// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.Core.Network;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Requests a local service shutdown.
    /// </summary>
    internal static class UpdaterServiceShutdown
    {
        #region Fields

        /// <summary>
        /// Limits the wait for the service process to finish its shutdown.
        /// </summary>
        private static readonly TimeSpan s_exitTimeout = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Limits the local IPC handshake and shutdown request.
        /// </summary>
        private static readonly TimeSpan s_requestTimeout = TimeSpan.FromSeconds(5);

        #endregion

        #region Internal

        /// <summary>
        /// Connects to the configured local service. Requests shutdown from the service in the installation.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="configurationDirectory">The directory containing the service settings.</param>
        /// <returns>A task that completes once the installation's known service processes have exited.</returns>
        /// <exception cref="InvalidOperationException">The service could not be identified or rejected shutdown.</exception>
        /// <exception cref="TimeoutException">A service process did not exit within the shutdown timeout.</exception>
        internal static async Task StopAsync(string sourceDirectory, string configurationDirectory)
        {
            using var timeout = new CancellationTokenSource(s_exitTimeout);

            try
            {
                var port = ReadServicePort(configurationDirectory);

                await StopConnectedServiceAsync(sourceDirectory, port, timeout.Token).ConfigureAwait(false);
                await WaitForInstalledServicesAsync(sourceDirectory, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
            {
                throw new TimeoutException("The monitoring service did not finish shutting down.", exception);
            }
        }

        /// <summary>
        /// Reads the local IPC port from the service settings.
        /// </summary>
        /// <param name="configurationDirectory">The directory containing the service settings.</param>
        /// <returns>The configured port, or the protocol default when the setting is absent.</returns>
        /// <exception cref="InvalidDataException">The configured port is invalid.</exception>
        internal static int ReadServicePort(string configurationDirectory)
        {
            using var settings = ReadServiceSettings(configurationDirectory);

            if (settings == null || !settings.RootElement.TryGetProperty(nameof(HardwareMonitorServiceOptions.Port), out var value))
            {
                return HardwareMonitorProtocolDefaults.Port;
            }

            return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var port) && PortValidation.IsValid(port)
                 ? port
                 : throw new InvalidDataException("The configured monitoring service port is invalid.");
        }

        /// <summary>
        /// Sends a shutdown request on an identified service connection.
        /// </summary>
        /// <param name="stream">The authenticated service connection.</param>
        /// <param name="cancellationToken">Cancels the protocol exchange.</param>
        /// <returns>A task that completes once the service accepts the request.</returns>
        /// <exception cref="InvalidOperationException">The service rejected shutdown or did not acknowledge the request.</exception>
        /// <exception cref="EndOfStreamException">The service closed the connection before replying.</exception>
        internal static async Task RequestShutdownAsync(Stream stream, CancellationToken cancellationToken)
        {
            const long requestID = 2;

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream, new ShutdownServiceProtocolMessage { RequestID = requestID }, cancellationToken).ConfigureAwait(false);

            var result = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

            if (result == null)
            {
                throw new EndOfStreamException("The monitoring service disconnected during shutdown.");
            }

            if (result is not CommandResultProtocolMessage { RequestID: requestID, Result.IsSuccess: true })
            {
                var reason = (result as CommandResultProtocolMessage)?.Result?.Message;
                var details = string.IsNullOrWhiteSpace(reason) ? string.Empty : $" {reason}";

                throw new InvalidOperationException("The monitoring service did not accept the shutdown request." + details);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Opens the settings file if present.
        /// </summary>
        /// <param name="configurationDirectory">The directory containing the service settings.</param>
        /// <returns>The settings document, or <see langword="null"/> when the file is absent.</returns>
        private static JsonDocument ReadServiceSettings(string configurationDirectory)
        {
            var path = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(configurationDirectory);

            try
            {
                using var file = File.OpenRead(path);

                return JsonDocument.Parse(file);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        /// <summary>
        /// Requests shutdown for the installation's service.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="port">The identifier of the local IPC endpoint.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>A task that completes after waiting for the matching service to exit.</returns>
        private static async Task StopConnectedServiceAsync(string sourceDirectory, int port, CancellationToken cancellationToken)
        {
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            requestTimeout.CancelAfter(s_requestTimeout);

            using var stream = await HardwareMonitorLocalTransport.TryConnectAsync(port, requestTimeout.Token).ConfigureAwait(false);

            if (stream == null)
            {
                return;
            }

            var pipeProcessID = PlatformOperatingSystem.IsWindows()
                ? UpdaterWindowsProcessIdentity.GetServerProcessID((NamedPipeClientStream)stream)
                : (int?)null;

            using var pipeService = pipeProcessID.HasValue
                ? TryOpenInstalledWindowsService(pipeProcessID.Value, sourceDirectory)
                : null;

            if (pipeProcessID.HasValue && pipeService == null)
            {
                return;
            }

            HelloResultProtocolMessage hello;

            try
            {
                hello = await ReadServiceIdentityAsync(stream, requestTimeout.Token).ConfigureAwait(false);
            }
            catch (IOException) when (pipeService != null)
            {
                // A service already exiting can close its pipe during the handshake.
                await UpdaterWindowsProcessIdentity.WaitForExitAsync(pipeService, cancellationToken).ConfigureAwait(false);

                return;
            }

            if (pipeProcessID.HasValue && hello.Capabilities.ServiceProcessID != pipeProcessID.Value)
            {
                throw new InvalidOperationException("The local monitoring service identity could not be verified.");
            }

            using var socketService = pipeService == null ? GetProcess(hello.Capabilities.ServiceProcessID) : null;

            if (pipeService == null && (socketService == null || !BelongsToInstallation(socketService, sourceDirectory)))
            {
                return;
            }

            try
            {
                await RequestShutdownAsync(stream, requestTimeout.Token).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // The service can close the connection during a concurrent shutdown.
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A missing acknowledgement still requires confirmation that the process exits.
            }

            if (pipeService != null)
            {
                await UpdaterWindowsProcessIdentity.WaitForExitAsync(pipeService, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await socketService.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Reads the process identifier reported by the authenticated local service.
        /// </summary>
        /// <param name="stream">The authenticated service connection.</param>
        /// <param name="cancellationToken">Cancels the protocol exchange.</param>
        /// <returns>The hello response with the service process identifier.</returns>
        /// <exception cref="InvalidOperationException">The response does not identify a service process.</exception>
        /// <exception cref="EndOfStreamException">The service closed the connection before replying.</exception>
        private static async Task<HelloResultProtocolMessage> ReadServiceIdentityAsync(Stream stream, CancellationToken cancellationToken)
        {
            const long requestID = 1;

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream, new HelloProtocolMessage { RequestID = requestID }, cancellationToken).ConfigureAwait(false);

            var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

            if (response == null)
            {
                throw new EndOfStreamException("The monitoring service disconnected during the handshake.");
            }

            return response is HelloResultProtocolMessage { RequestID: requestID, Capabilities.ServiceProcessID: > 0 } hello
                 ? hello
                 : throw new InvalidOperationException("The local monitoring service identity could not be verified.");
        }

        /// <summary>
        /// Waits for service apphosts from the installation to exit.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="cancellationToken">Cancels the exit wait.</param>
        /// <returns>A task that completes once the matching apphosts have stopped.</returns>
        private static async Task WaitForInstalledServicesAsync(string sourceDirectory, CancellationToken cancellationToken)
        {
            var candidates = Process.GetProcessesByName(HardwareMonitorUpdateDefaults.ServiceExecutableBaseName);

            try
            {
                // Resolve each service apphost's image path. Wait only for apphosts in this installation.
                foreach (var candidate in candidates)
                {
                    if (PlatformOperatingSystem.IsWindows())
                    {
                        using var handle = TryOpenInstalledWindowsService(candidate.Id, sourceDirectory);

                        if (handle != null)
                        {
                            await UpdaterWindowsProcessIdentity.WaitForExitAsync(handle, cancellationToken).ConfigureAwait(false);
                        }
                    }
                    else if (BelongsToInstallation(candidate, sourceDirectory))
                    {
                        await candidate.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                // Release each enumerated process reference, including those skipped after a failure.
                foreach (var candidate in candidates)
                {
                    candidate.Dispose();
                }
            }
        }

        /// <summary>
        /// Opens a running Windows service whose image belongs to the installation.
        /// </summary>
        /// <param name="processID">The service process identifier.</param>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <returns>The verified process handle, or <see langword="null"/> if the process exited or belongs elsewhere.</returns>
        private static SafeProcessHandle TryOpenInstalledWindowsService(int processID, string sourceDirectory)
        {
            var handle = UpdaterWindowsProcessIdentity.TryOpenProcess(processID);

            if (handle == null)
            {
                return null;
            }

            try
            {
                if (!UpdaterWindowsProcessIdentity.HasExited(handle)
                 && IsInstalledServiceImage(UpdaterWindowsProcessIdentity.GetImagePath(handle), sourceDirectory))
                {
                    var service = handle;
                    handle      = null;

                    return service;
                }
            }
            catch (Win32Exception) when (UpdaterWindowsProcessIdentity.HasExited(handle))
            {
                // The process exited during its image query.
            }
            finally
            {
                handle?.Dispose();
            }

            return null;
        }

        /// <summary>
        /// Opens a process reference for a service identity reported by the local endpoint.
        /// </summary>
        /// <param name="processID">The process identifier.</param>
        /// <returns>The process reference, or <see langword="null"/> after the process has exited.</returns>
        private static Process GetProcess(int processID)
        {
            try
            {
                return Process.GetProcessById(processID);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// Compares the service apphost image path with the installation directory.
        /// </summary>
        /// <param name="process">The service process reference.</param>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <returns>Whether a running apphost belongs to the installation.</returns>
        /// <exception cref="InvalidOperationException">The running service's deployment cannot be verified.</exception>
        private static bool BelongsToInstallation(Process process, string sourceDirectory)
        {
            try
            {
                if (process.HasExited)
                {
                    return false;
                }

                return IsInstalledServiceImage(process.MainModule?.FileName, sourceDirectory);
            }
            catch (Exception exception) when (exception is (Win32Exception or InvalidOperationException) && process.HasExited)
            {
                return false;
            }
        }

        /// <summary>
        /// Checks the executable name and installation directory of a service image.
        /// </summary>
        /// <param name="path">The process image path.</param>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <returns>Whether the service image belongs to the installation.</returns>
        /// <exception cref="InvalidOperationException">The image path is missing or names a different executable.</exception>
        private static bool IsInstalledServiceImage(string path, string sourceDirectory)
        {
            if (string.IsNullOrWhiteSpace(path)
             || !string.Equals(Path.GetFileName(path), HardwareMonitorUpdateDefaults.ServiceExecutableName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The monitoring service executable could not be matched to an installation. Stop the service and retry the update.");
            }

            return PathUtilities.IsUnderDirectory(path, sourceDirectory);
        }

        #endregion
    }
}
