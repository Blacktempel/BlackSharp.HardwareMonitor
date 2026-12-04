// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.StreamDeck.Logging
{
    /// <summary>
    /// Writes plugin diagnostics to a rotating log file.
    /// </summary>
    internal sealed class PluginLogger : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Configures the per-user Stream Deck plugin log file.
        /// </summary>
        internal PluginLogger()
            : this(
                Path.Combine(
                    HardwareMonitorConfigurationPaths.GetConfigurationDirectory(),
                    "StreamDeck",
                    "Logs",
                    "plugin.log"))
        {
        }

        /// <summary>
        /// Configures the specified log file.
        /// </summary>
        /// <param name="logPath">The complete log file path.</param>
        internal PluginLogger(string logPath)
        {
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("A log path is required.", nameof(logPath));
            }

            _logger = new Logger(logPath, LogLevel.Info, MaximumLogBytes, 1);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the log size at which the current file is rotated.
        /// </summary>
        private const long MaximumLogBytes = 2 * 1024 * 1024;

        /// <summary>
        /// Synchronizes log writes and disposal across worker threads.
        /// </summary>
        private readonly object _syncRoot = new();

        /// <summary>
        /// Delegates file output and rotation to the shared Core logger.
        /// </summary>
        private readonly Logger _logger;

        /// <summary>
        /// Tracks whether this adapter still accepts diagnostic entries.
        /// </summary>
        private bool _isDisposed;

        #endregion

        #region Public

        /// <summary>
        /// Stops accepting diagnostic entries.
        /// </summary>
        public void Dispose()
        {
            lock (_syncRoot)
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Writes one credential-safe diagnostic message.
        /// </summary>
        /// <param name="message">The diagnostic message.</param>
        internal void Write(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            lock (_syncRoot)
            {
                if (_isDisposed)
                {
                    return;
                }

                _logger.Log(LogLevel.Info, "StreamDeck", message);
            }
        }

        /// <summary>
        /// Writes an informational diagnostic message.
        /// </summary>
        /// <param name="message">The diagnostic message.</param>
        internal void Information(string message)
        {
            Write(message);
        }

        /// <summary>
        /// Writes a warning diagnostic message.
        /// </summary>
        /// <param name="message">The diagnostic message.</param>
        internal void Warning(string message)
        {
            lock (_syncRoot)
            {
                if (!_isDisposed)
                {
                    _logger.Log(LogLevel.Warn, "StreamDeck", message);
                }
            }
        }

        /// <summary>
        /// Writes one exception at a controlled process or worker boundary.
        /// </summary>
        /// <param name="message">The operation that failed.</param>
        /// <param name="exception">The captured exception.</param>
        internal void WriteException(string message, Exception exception)
        {
            lock (_syncRoot)
            {
                if (!_isDisposed)
                {
                    _logger.Log(LogLevel.Error, "StreamDeck", message, exception);
                }
            }
        }

        #endregion

    }
}
