// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Publishes remote update status to a JSON file.
    /// </summary>
    internal sealed class RemoteUpdateStatusWriter
    {
        #region Constructor

        /// <summary>
        /// Initializes the writer with the status path and job metadata.
        /// </summary>
        /// <param name="arguments">The arguments containing the status path and job metadata.</param>
        /// <param name="diagnostics">The diagnostic log for status write failures.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="arguments"/> or <paramref name="diagnostics"/> is <see langword="null"/>.
        /// </exception>
        public RemoteUpdateStatusWriter(UpdaterArguments arguments, UpdaterDiagnostics diagnostics)
        {
            _arguments   = arguments ?? throw new ArgumentNullException(nameof(arguments));
            _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Controls serialization of the update status file.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            WriteIndented = true,
            Converters    = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// Stores the status file path and job metadata supplied to the updater.
        /// </summary>
        private readonly UpdaterArguments _arguments;

        /// <summary>
        /// Stores the diagnostic log for this updater invocation.
        /// </summary>
        private readonly UpdaterDiagnostics _diagnostics;

        /// <summary>
        /// Indicates whether the current series of status write failures has been reported.
        /// </summary>
        private int _statusWriteFailed;

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value indicating whether a status path was supplied.
        /// </summary>
        public bool IsEnabled => !string.IsNullOrWhiteSpace(_arguments.RemoteUpdateStatusPath);

        #endregion

        #region Public

        /// <summary>
        /// Attempts to persist the current remote update status.
        /// </summary>
        /// <param name="state">The current phase of the update.</param>
        /// <param name="message">The phase description.</param>
        /// <param name="progressPercent">The completion percentage, or null for indeterminate progress.</param>
        /// <param name="currentVersion">The version installed at the start of the update.</param>
        /// <param name="availableVersion">The release version offered for the update.</param>
        /// <param name="canCancel">Whether cancellation is available in this phase.</param>
        public void Write(
            RemoteUpdateJobState state,
            string message,
            double? progressPercent = null,
            string currentVersion = "",
            string availableVersion = "",
            bool canCancel = false)
        {
            if (!IsEnabled)
            {
                return;
            }

            var status = new RemoteUpdateStatus
            {
                JobID            = _arguments.RemoteUpdateJobID,
                State            = state,
                ProgressPercent  = progressPercent,
                Message          = message ?? string.Empty,
                CurrentVersion   = currentVersion ?? string.Empty,
                AvailableVersion = availableVersion ?? string.Empty,
                Repair           = _arguments.Repair,
                CanCancel        = canCancel,
                UpdatedAt        = DateTimeOffset.UtcNow,
            };

            try
            {
                var path      = Path.GetFullPath(_arguments.RemoteUpdateStatusPath);
                var directory = Path.GetDirectoryName(path);

                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                FileUtilities.WriteAllTextAtomic(path, JsonSerializer.Serialize(status, s_jsonOptions));
                Interlocked.Exchange(ref _statusWriteFailed, 0);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (Interlocked.Exchange(ref _statusWriteFailed, 1) == 0)
                {
                    _diagnostics.LogWarning("Could not publish remote update status.", exception);
                }
            }
        }

        #endregion
    }
}
