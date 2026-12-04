// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Represents application update result data.
    /// </summary>
    /// <param name="UpdateStarted">The update started used by the operation.</param>
    /// <param name="Message">The message used by the operation.</param>
    public sealed record ApplicationUpdateResult(bool UpdateStarted, string Message)
    {
        #region Properties

        /// <summary>
        /// Gets or sets a value indicating whether the update available condition is present.
        /// </summary>
        public bool IsUpdateAvailable { get; init; }

        /// <summary>
        /// Gets or sets the available version.
        /// </summary>
        public Version AvailableVersion { get; init; }

        /// <summary>
        /// Gets or sets the release notes.
        /// </summary>
        public string ReleaseNotes { get; init; } = string.Empty;

        /// <summary>
        /// Gets whether the release notes contain non-whitespace text.
        /// </summary>
        public bool HasReleaseNotes => !string.IsNullOrWhiteSpace(ReleaseNotes);

        #endregion
    }
}
