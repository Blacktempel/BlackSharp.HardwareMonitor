// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Windows;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Removes temporary recording directories owned by the UI tests.
    /// </summary>
    internal static class RecordingFixtureDirectory
    {
        #region Internal

        /// <summary>
        /// Removes the directory. Retries transient file-sharing violations on Windows.
        /// </summary>
        /// <param name="directory">The test-owned recording directory.</param>
        /// <returns>A task that completes when the directory is removed.</returns>
        internal static async Task DeleteAsync(DirectoryInfo directory)
        {
            const int maximumAttempts = 8;

            // Retry deletion of the test files when Windows still reports a sharing violation.
            for (int attempt = 1; ; ++attempt)
            {
                try
                {
                    directory.Delete(true);

                    return;
                }
                catch (IOException exception) when (attempt < maximumAttempts
                                                 && PlatformOperatingSystem.IsWindows()
                                                 && (exception.HResult & ushort.MaxValue) == Win32ErrorCodes.SharingViolation)
                {
                    await Task.Delay(25 * attempt);
                }
            }
        }

        #endregion
    }
}
