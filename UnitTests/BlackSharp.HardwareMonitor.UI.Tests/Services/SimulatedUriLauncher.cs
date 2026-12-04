// SPDX-License-Identifier: MPL-2.0

using Avalonia.Platform.Storage;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Records requests to open URIs.
    /// </summary>
    internal sealed class SimulatedUriLauncher : ILauncher
    {
        #region Properties

        /// <summary>
        /// Gets or sets whether a URI launch is reported as successful.
        /// </summary>
        internal bool AcceptsUri { get; set; } = true;

        /// <summary>
        /// Gets or sets the exception returned by a URI launch.
        /// </summary>
        internal Exception LaunchFailure { get; set; }

        /// <summary>
        /// Gets the addresses passed to the launcher.
        /// </summary>
        internal List<Uri> Requests { get; } = new();

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<bool> LaunchUriAsync(Uri uri)
        {
            Requests.Add(uri);

            return LaunchFailure != null ? Task.FromException<bool>(LaunchFailure) : Task.FromResult(AcceptsUri);
        }

        /// <inheritdoc/>
        public Task<bool> LaunchFileAsync(IStorageItem storageItem)
        {
            throw new AssertFailedException("A URI-only request attempted to launch a file.");
        }

        #endregion
    }
}
