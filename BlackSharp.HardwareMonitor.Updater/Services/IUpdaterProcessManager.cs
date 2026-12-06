// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Coordinates the installed application and the temporary updater processes.
    /// </summary>
    internal interface IUpdaterProcessManager
    {
        #region Public

        /// <summary>
        /// Stops the application processes from the specified installation and waits for the local service to exit.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="callingProcessID">The optional process that requested the update.</param>
        /// <param name="remoteUpdateStatusPath">The optional remote status file beside the service configuration.</param>
        /// <returns>A task that completes when the processes are stopped.</returns>
        Task StopApplicationProcessesAsync(string sourceDirectory, int? callingProcessID, string remoteUpdateStatusPath);

        /// <summary>
        /// Starts the installed application and checks that it remains running.
        /// </summary>
        /// <param name="sourceDirectory">The installation directory.</param>
        /// <param name="callingApplicationPath">The entry point from the original invocation.</param>
        /// <param name="remoteUpdateStatusPath">The optional remote status file beside the service configuration.</param>
        /// <returns>A task that completes when the process passes the startup check.</returns>
        Task RestartApplicationAsync(string sourceDirectory, string callingApplicationPath, string remoteUpdateStatusPath);

        /// <summary>
        /// Copies the updater deployment into a temporary directory and starts that copy.
        /// </summary>
        /// <param name="arguments">The arguments passed to the copy.</param>
        void LaunchTemporaryUpdater(IReadOnlyList<string> arguments);

        /// <summary>
        /// Cleans up the temporary updater deployment using the platform's file lifetime behavior.
        /// </summary>
        /// <param name="directory">The directory of the running updater deployment.</param>
        void ScheduleTemporaryDirectoryCleanup(string directory);

        #endregion
    }
}
