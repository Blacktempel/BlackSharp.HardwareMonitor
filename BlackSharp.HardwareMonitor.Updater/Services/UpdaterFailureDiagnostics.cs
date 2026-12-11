// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Linux.Native;
using BlackSharp.Core.IO;
using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Creates user-visible updater failure details and persists the complete exception for later diagnosis.
    /// </summary>
    internal static class UpdaterFailureDiagnostics
    {
        #region Fields

        /// <summary>
        /// Defines the updater diagnostic log file name.
        /// </summary>
        private const string LogFileName = "updater.log";

        /// <summary>
        /// Names private temporary directories for fallback diagnostics.
        /// </summary>
        private const string FallbackDirectoryPrefix = "MOSAIC-UpdaterLog-";

        #endregion

        #region Public

        /// <summary>
        /// Creates a concise failure description and writes the complete exception to the updater diagnostic log.
        /// </summary>
        /// <param name="exception">The update failure.</param>
        /// <param name="mode">The updater launch mode.</param>
        /// <param name="applicationPath">The application path being updated.</param>
        /// <returns>The user-visible failure details.</returns>
        public static string CreateUserMessage(
            Exception exception,
            UpdaterLaunchMode mode,
            string applicationPath)
        {
            ArgumentNullException.ThrowIfNull(exception);

            var summary = CreateExceptionSummary(exception);
            var logPath = TryWriteLog(exception, mode, applicationPath);

            return string.IsNullOrWhiteSpace(logPath)
                 ? summary
                 : summary + Environment.NewLine + "Diagnostic log: " + logPath;
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a readable summary of the complete exception chain.
        /// </summary>
        /// <param name="exception">The exception to summarize.</param>
        /// <returns>The exception-chain summary.</returns>
        private static string CreateExceptionSummary(Exception exception)
        {
            var messages = new List<string>();
            var seenMessages = new HashSet<string>(StringComparer.Ordinal);

            AddExceptionMessages(exception, messages, seenMessages);

            return string.Join(Environment.NewLine + "Caused by: ", messages);
        }

        /// <summary>
        /// Adds every distinct exception message from a nested or aggregate exception.
        /// </summary>
        /// <param name="exception">The exception to inspect.</param>
        /// <param name="messages">The destination message list.</param>
        /// <param name="seenMessages">The messages already added.</param>
        private static void AddExceptionMessages(
            Exception exception,
            ICollection<string> messages,
            ISet<string> seenMessages)
        {
            if (!string.IsNullOrWhiteSpace(exception.Message)
             && seenMessages.Add(exception.Message))
            {
                messages.Add(exception.Message);
            }

            if (exception is AggregateException aggregateException)
            {
                // Add the messages from each flattened cause.
                foreach (var innerException in aggregateException.Flatten().InnerExceptions)
                {
                    AddExceptionMessages(innerException, messages, seenMessages);
                }

                return;
            }

            if (exception.InnerException != null)
            {
                AddExceptionMessages(exception.InnerException, messages, seenMessages);
            }
        }

        /// <summary>
        /// Attempts to append the complete failure information to a persistent diagnostic log.
        /// </summary>
        /// <param name="exception">The update failure.</param>
        /// <param name="mode">The updater launch mode.</param>
        /// <param name="applicationPath">The application path being updated.</param>
        /// <returns>The log path when writing succeeds; otherwise, <see langword="null"/>.</returns>
        private static string TryWriteLog(
            Exception exception,
            UpdaterLaunchMode mode,
            string applicationPath)
        {
            string configurationDirectory;

            try
            {
                configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory(
                    Path.GetDirectoryName(Path.GetFullPath(applicationPath)));
            }
            catch (Exception pathError) when (pathError is ArgumentException or IOException or NotSupportedException)
            {
                return null;
            }

            var updaterVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "Unknown";
            var builder        = new StringBuilder();

            builder.AppendLine("============================================================");
            builder.AppendLine($"Timestamp: {DateTimeOffset.Now:O}");
            builder.AppendLine($"Updater version: {updaterVersion}");
            builder.AppendLine($"Launch mode: {mode}");
            builder.AppendLine($"Application path: {applicationPath}");
            builder.AppendLine($"Operating system: {Environment.OSVersion}");
            builder.AppendLine($"Process architecture: {RuntimeInformation.ProcessArchitecture}");
            builder.AppendLine();
            builder.AppendLine(exception.ToString());
            builder.AppendLine();

            var entry = builder.ToString();

            return TryWriteInstallationLog(configurationDirectory, entry) ?? TryWriteFallbackLog(entry);
        }

        /// <summary>
        /// Attempts to append the diagnostic entry to the installation's log.
        /// </summary>
        /// <param name="configurationDirectory">The installation's configuration directory.</param>
        /// <param name="entry">The formatted diagnostic entry.</param>
        /// <returns>The displayed log path, or <see langword="null"/> when the entry could not be written.</returns>
        private static string TryWriteInstallationLog(string configurationDirectory, string entry)
        {
            try
            {
                var useProtectedDirectory = PlatformOperatingSystem.IsLinux() && LibC.geteuid() == 0;

                var logDirectory = useProtectedDirectory
                    ? HardwareMonitorConfigurationPaths.GetServiceLogDirectory(configurationDirectory)
                    : HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory);

                var logPath = Path.Combine(logDirectory, LogFileName);

                if (!new Logger(logPath).TryWriteRaw(entry))
                {
                    return null;
                }

                var displayDirectory = useProtectedDirectory
                    ? Directory.ResolveLinkTarget(logDirectory, false)?.FullName ?? logDirectory
                    : logDirectory;

                return Path.Combine(displayDirectory, LogFileName);
            }
            catch
            {
                // Failure reporting must remain actionable even when its persistent log cannot be written.
                return null;
            }
        }

        /// <summary>
        /// Attempts to write the diagnostic entry to a private temporary directory.
        /// </summary>
        /// <param name="entry">The formatted diagnostic entry.</param>
        /// <returns>The fallback log path, or <see langword="null"/> when the entry could not be written.</returns>
        private static string TryWriteFallbackLog(string entry)
        {
            try
            {
                var directory = SecureTemporaryDirectory.Create(FallbackDirectoryPrefix);
                var logPath   = Path.Combine(directory, LogFileName);

                if (new Logger(logPath).TryWriteRaw(entry))
                {
                    return logPath;
                }

                Directory.Delete(directory);
            }
            catch
            {
                // The exception summary remains available if diagnostic persistence fails.
            }

            return null;
        }

        #endregion
    }
}
