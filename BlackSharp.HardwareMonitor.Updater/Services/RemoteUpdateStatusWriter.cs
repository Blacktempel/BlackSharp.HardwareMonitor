// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Writes remote update status data to the underlying device or platform.
    /// </summary>
    internal sealed class RemoteUpdateStatusWriter
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="RemoteUpdateStatusWriter"/> class.
        /// </summary>
        /// <param name="arguments">The arguments used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="arguments"/> is <see langword="null"/>.
        /// </exception>
        public RemoteUpdateStatusWriter(UpdaterArguments arguments)
        {
            _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the shared json options state used across component instances.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            WriteIndented = true,
            Converters    = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// Stores the arguments state associated with this instance.
        /// </summary>
        private readonly UpdaterArguments _arguments;

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value indicating whether the enabled condition is present.
        /// </summary>
        public bool IsEnabled => !string.IsNullOrWhiteSpace(_arguments.RemoteUpdateStatusPath);

        #endregion

        #region Public

        /// <summary>
        /// Processes write for the remote update status component.
        /// </summary>
        /// <param name="state">The state used by the operation.</param>
        /// <param name="message">The message used by the operation.</param>
        /// <param name="progressPercent">The progress percent used by the operation.</param>
        /// <param name="currentVersion">The current version used by the operation.</param>
        /// <param name="availableVersion">The available version used by the operation.</param>
        /// <param name="canCancel">The can cancel used by the operation.</param>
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

            var path      = Path.GetFullPath(_arguments.RemoteUpdateStatusPath);
            var directory = Path.GetDirectoryName(path);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            FileUtilities.WriteAllTextAtomic(path, JsonSerializer.Serialize(status, s_jsonOptions));
        }

        #endregion
    }
}
