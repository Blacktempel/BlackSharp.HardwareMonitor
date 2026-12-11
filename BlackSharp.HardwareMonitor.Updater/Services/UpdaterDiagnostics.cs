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
    /// Writes updater diagnostics.
    /// </summary>
    internal sealed class UpdaterDiagnostics
    {
        #region Constructor

        /// <summary>
        /// Records the invocation details for diagnostic entries.
        /// </summary>
        /// <param name="mode">The updater launch mode.</param>
        /// <param name="applicationPath">The application path supplied to the updater.</param>
        public UpdaterDiagnostics(UpdaterLaunchMode mode, string applicationPath)
        {
            _mode            = mode;
            _applicationPath = applicationPath;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the updater diagnostic log file name.
        /// </summary>
        private const string LogFileName = "updater.log";

        /// <summary>
        /// Names private temporary directories for fallback diagnostics.
        /// </summary>
        private const string FallbackDirectoryPrefix = "MOSAIC-UpdaterLog-";

        /// <summary>
        /// Stores the application path supplied to this updater invocation.
        /// </summary>
        private readonly string _applicationPath;

        /// <summary>
        /// Stores the launch mode of this updater invocation.
        /// </summary>
        private readonly UpdaterLaunchMode _mode;

        /// <summary>
        /// Serializes diagnostic writes and fallback selection.
        /// </summary>
        private readonly object _logLock = new();

        /// <summary>
        /// Stores the private fallback log path selected for this updater invocation.
        /// </summary>
        private string _fallbackLogPath;

        #endregion

        #region Public

        /// <summary>
        /// Creates a concise failure description and writes the complete exception to the updater diagnostic log.
        /// </summary>
        /// <param name="exception">The update failure.</param>
        /// <returns>The user-visible failure details.</returns>
        public string CreateUserMessage(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            var summary = CreateExceptionSummary(exception);
            var logPath = TryWriteLog(LogLevel.Error, "The update failed.", exception);

            return string.IsNullOrWhiteSpace(logPath)
                 ? summary
                 : summary + Environment.NewLine + "Diagnostic log: " + logPath;
        }

        /// <summary>
        /// Attempts to persist an updater warning with its exception details.
        /// </summary>
        /// <param name="message">The warning description.</param>
        /// <param name="exception">The exception associated with the warning.</param>
        public void LogWarning(string message, Exception exception)
        {
            TryWriteLog(LogLevel.Warn, message, exception);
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
        /// Attempts to append an entry to the installation log or the invocation's private fallback log.
        /// </summary>
        /// <param name="level">The diagnostic severity.</param>
        /// <param name="message">The diagnostic description.</param>
        /// <param name="exception">The associated exception.</param>
        /// <returns>The log path when writing succeeds; otherwise, <see langword="null"/>.</returns>
        private string TryWriteLog(LogLevel level, string message, Exception exception)
        {
            try
            {
                var configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory(
                    Path.GetDirectoryName(Path.GetFullPath(_applicationPath)));

                var entry = FormatLogEntry(level, message, exception);

                lock (_logLock)
                {
                    if (_fallbackLogPath != null)
                    {
                        return new Logger(_fallbackLogPath).TryWriteRaw(entry) ? _fallbackLogPath : null;
                    }

                    var installationLogPath = TryWriteInstallationLog(configurationDirectory, entry);

                    if (installationLogPath != null)
                    {
                        return installationLogPath;
                    }

                    _fallbackLogPath = TryWriteFallbackLog(entry);

                    return _fallbackLogPath;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Formats a diagnostic entry with its invocation details and exception.
        /// </summary>
        /// <param name="level">The diagnostic severity.</param>
        /// <param name="message">The diagnostic description.</param>
        /// <param name="exception">The associated exception.</param>
        /// <returns>The complete log entry.</returns>
        private string FormatLogEntry(LogLevel level, string message, Exception exception)
        {
            var updaterVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "Unknown";
            var builder        = new StringBuilder();

            builder.AppendLine("============================================================");
            builder.AppendLine($"Timestamp: {DateTimeOffset.Now:O}");
            builder.AppendLine($"Updater version: {updaterVersion}");
            builder.AppendLine($"Launch mode: {_mode}");
            builder.AppendLine($"Application path: {_applicationPath}");
            builder.AppendLine($"Operating system: {Environment.OSVersion}");
            builder.AppendLine($"Process architecture: {RuntimeInformation.ProcessArchitecture}");
            builder.AppendLine();
            builder.AppendLine($"{Logger.GetStringForLogLevel(level)} {message}");
            builder.AppendLine(exception.ToString());
            builder.AppendLine();

            return builder.ToString();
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
