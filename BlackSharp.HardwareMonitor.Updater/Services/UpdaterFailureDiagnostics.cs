// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Linux.Native;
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
            try
            {
                var configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory(
                    Path.GetDirectoryName(Path.GetFullPath(applicationPath)));

                var useProtectedDirectory = PlatformOperatingSystem.IsLinux() && LibC.geteuid() == 0;
                var logDirectory = useProtectedDirectory
                    ? HardwareMonitorConfigurationPaths.GetServiceLogDirectory(configurationDirectory)
                    : HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory);

                var logPath = Path.Combine(logDirectory, LogFileName);

                var updaterVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "Unknown";

                var builder = new StringBuilder();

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

                if (!new Logger(logPath).TryWriteRaw(builder.ToString()))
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

        #endregion
    }
}
