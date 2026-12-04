// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using System.Reflection;
using System.Text;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Writes hardware monitor exception log data to the underlying device or platform.
    /// </summary>
    internal sealed class HardwareMonitorExceptionLogWriter
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorExceptionLogWriter"/> class.
        /// </summary>
        /// <param name="logDirectory">The log directory used by the operation.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="logDirectory"/> is invalid.</exception>
        public HardwareMonitorExceptionLogWriter(string logDirectory)
        {
            _logDirectory = string.IsNullOrWhiteSpace(logDirectory)
                ? throw new ArgumentException("Log directory is required.", nameof(logDirectory))
                : Path.GetFullPath(logDirectory);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private readonly object _syncLock = new();

        /// <summary>
        /// Stores the log directory state associated with this instance.
        /// </summary>
        private readonly string _logDirectory;

        /// <summary>
        /// Stores the log file path state associated with this instance.
        /// </summary>
        private string          _logFilePath;

        /// <summary>
        /// Appends formatted crash reports through the shared file logger.
        /// </summary>
        private Logger          _logger;

        #endregion

        #region Public

        /// <summary>
        /// Writes unhandled exception to the underlying device or platform.
        /// </summary>
        /// <param name="source">The source object or buffer from which data is copied.</param>
        /// <param name="exception">The exception that describes the reported failure.</param>
        /// <param name="isTerminating">The is terminating used by the operation.</param>
        public void WriteUnhandledException(string source, Exception exception, bool isTerminating)
        {
            ArgumentNullException.ThrowIfNull(exception);

            WriteEntry(CreateExceptionEntry(source, exception, isTerminating));
        }

        /// <summary>
        /// Writes unhandled exception to the underlying device or platform.
        /// </summary>
        /// <param name="source">The source object or buffer from which data is copied.</param>
        /// <param name="exceptionObject">The exception object used by the operation.</param>
        /// <param name="isTerminating">The is terminating used by the operation.</param>
        public void WriteUnhandledException(string source, object exceptionObject, bool isTerminating)
        {
            if (exceptionObject is Exception exception)
            {
                WriteUnhandledException(source, exception, isTerminating);

                return;
            }

            WriteEntry(CreateExceptionObjectEntry(source, exceptionObject, isTerminating));
        }

        /// <summary>
        /// Writes a handled exception to the application exception log.
        /// </summary>
        /// <param name="source">The component and operation that reported the failure.</param>
        /// <param name="exception">The exception that describes the reported failure.</param>
        public void WriteException(string source, Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            WriteEntry(CreateExceptionEntry(source, exception, null));
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates application version text.
        /// </summary>
        /// <returns>A new application version text instance.</returns>
        private static string CreateApplicationVersionText()
        {
            var assembly             = Assembly.GetEntryAssembly();
            var version              = assembly?.GetName().Version;
            var informationalVersion = assembly
                ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;

            // Preserve both assembly and informational versions because packaged builds may share the former while the
            // latter includes a commit or channel identifier.
            if (version == null)
            {
                return string.IsNullOrWhiteSpace(informationalVersion)
                     ? string.Empty
                     : informationalVersion;
            }

            return string.IsNullOrWhiteSpace(informationalVersion)
                 ? version.ToString()
                 : $"{version} ({informationalVersion})";
        }

        /// <summary>
        /// Creates exception entry.
        /// </summary>
        /// <param name="source">The source object or buffer from which data is copied.</param>
        /// <param name="exception">The exception that describes the reported failure.</param>
        /// <param name="isTerminating">The is terminating used by the operation.</param>
        /// <returns>A new exception entry instance.</returns>
        private static string CreateExceptionEntry(string source, Exception exception, bool isTerminating)
        {
            return CreateExceptionEntry(source, exception, (bool?)isTerminating);
        }

        /// <summary>
        /// Creates an exception log entry.
        /// </summary>
        /// <param name="source">The component and operation that reported the failure.</param>
        /// <param name="exception">The exception that describes the reported failure.</param>
        /// <param name="isTerminating">
        /// Whether the exception terminates the process, or <see langword="null"/> for a handled exception.
        /// </param>
        /// <returns>A new exception log entry.</returns>
        private static string CreateExceptionEntry(string source, Exception exception, bool? isTerminating)
        {
            var builder = new StringBuilder();

            AppendHeader(builder, source, isTerminating);

            builder.AppendLine(exception.ToString());

            return builder.ToString();
        }

        /// <summary>
        /// Creates exception object entry.
        /// </summary>
        /// <param name="source">The source object or buffer from which data is copied.</param>
        /// <param name="exceptionObject">The exception object used by the operation.</param>
        /// <param name="isTerminating">The is terminating used by the operation.</param>
        /// <returns>A new exception object entry instance.</returns>
        private static string CreateExceptionObjectEntry(string source, object exceptionObject, bool isTerminating)
        {
            var builder = new StringBuilder();

            AppendHeader(builder, source, isTerminating);

            builder.AppendLine(exceptionObject?.ToString() ?? "<null>");

            return builder.ToString();
        }

        /// <summary>
        /// Processes append header for the hardware monitor exception log component.
        /// </summary>
        /// <param name="builder">The builder used by the operation.</param>
        /// <param name="source">The source object or buffer from which data is copied.</param>
        /// <param name="isTerminating">The is terminating used by the operation.</param>
        private static void AppendHeader(StringBuilder builder, string source, bool? isTerminating)
        {
            builder.AppendLine(isTerminating.HasValue ? "Unhandled exception" : "Handled exception");
            builder.AppendLine($"Timestamp: {DateTimeOffset.Now:O}");
            builder.AppendLine($"Source: {source ?? string.Empty}");

            if (isTerminating.HasValue)
            {
                builder.AppendLine($"IsTerminating: {isTerminating.Value}");
            }

            builder.AppendLine($"ProcessID: {Environment.ProcessId}");
            builder.AppendLine($"BaseDirectory: {AppContext.BaseDirectory}");

            var versionText = CreateApplicationVersionText();

            if (!string.IsNullOrWhiteSpace(versionText))
            {
                builder.AppendLine($"Version: {versionText}");
            }

            builder.AppendLine();
        }

        /// <summary>
        /// Retrieves log file path.
        /// </summary>
        /// <returns>The requested log file path.</returns>
        private string GetLogFilePath()
        {
            if (string.IsNullOrWhiteSpace(_logFilePath))
            {
                _logFilePath = Path.Combine(
                    _logDirectory,
                    $"{DateTime.Now:yyyyMMdd-HHmmss}_Log.txt");
            }

            return _logFilePath;
        }

        /// <summary>
        /// Writes entry to the underlying device or platform.
        /// </summary>
        /// <param name="entry">The entry used by the operation.</param>
        private void WriteEntry(string entry)
        {
            try
            {
                lock (_syncLock)
                {
                    _logger ??= new Logger(GetLogFilePath());

                    _logger.TryWriteRaw(entry + Environment.NewLine);
                }
            }
            catch
            {
                // Exception logging must not throw while handling an exception.
            }
        }

        #endregion
    }
}
