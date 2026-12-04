// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Provides the updater arguments implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class UpdaterArguments
    {
        #region Properties

        /// <summary>
        /// Gets or sets the calling application path.
        /// </summary>
        public string CallingApplicationPath { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the calling process ID.
        /// </summary>
        public int? CallingProcessID { get; init; }

        /// <summary>
        /// Gets or sets the language.
        /// </summary>
        public string Language { get; init; } = Culture.DefaultName;

        /// <summary>
        /// Gets or sets the mode.
        /// </summary>
        public UpdaterLaunchMode Mode { get; init; } = UpdaterLaunchMode.Manual;

        /// <summary>
        /// Gets or sets the signature verification.
        /// </summary>
        public SignatureVerificationOptions SignatureVerification { get; init; } = new();

        /// <summary>
        /// Gets or sets the source directory.
        /// </summary>
        public string SourceDirectory { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the remote update job identifier.
        /// </summary>
        public string RemoteUpdateJobID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the remote update status path.
        /// </summary>
        public string RemoteUpdateStatusPath { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the remote update cancellation path.
        /// </summary>
        public string RemoteUpdateCancellationPath { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether r cancellation timeout seconds is enabled.
        /// </summary>
        public int UserCancellationTimeoutSeconds { get; init; } = 30;

        /// <summary>
        /// Gets or sets the skip user opt out.
        /// </summary>
        public bool SkipUserOptOut { get; init; }

        /// <summary>
        /// Gets or sets the repair.
        /// </summary>
        public bool Repair { get; init; }

        #endregion
    }
}
