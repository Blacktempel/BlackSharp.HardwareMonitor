// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Provides platform-specific folder selection and persistence for hardware exports.
    /// </summary>
    public interface IHardwareExportService
    {
        #region Public

        /// <summary>
        /// Lets the user select the contents of one export.
        /// </summary>
        /// <param name="cancellationToken">A token used to cancel the selection.</param>
        /// <returns>The selected options, or <see langword="null"/> when canceled.</returns>
        Task<HardwareExportOptions> SelectOptionsAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Prompts for the directory that will contain the sensor recording folder.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token for the folder request.</param>
        /// <returns>The selected local directory path, or <see langword="null"/> if the picker closes with no selection.</returns>
        /// <exception cref="OperationCanceledException">The folder request observes cancellation.</exception>
        /// <exception cref="InvalidOperationException">The selected folder has no usable local path.</exception>
        Task<string> SelectSensorRecordingFolderAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Lets the user choose a folder, then creates one complete export folder within it.
        /// </summary>
        /// <param name="options">The selected export contents.</param>
        /// <param name="screenshotRequest">The sensor tree to render when a screenshot is requested.</param>
        /// <param name="source">Supplies the report and optional ACPI tables after folder selection.</param>
        /// <param name="cancellationToken">A token used to cancel the operation.</param>
        /// <returns><see langword="true"/> when the export was saved; otherwise, <see langword="false"/>.</returns>
        /// <exception cref="SensorScreenshotExportException">The selected screenshot failed to render or save.</exception>
        Task<bool> SaveExportAsync(
            HardwareExportOptions options,
            SensorScreenshotExportRequest screenshotRequest,
            IHardwareExportSource source,
            CancellationToken cancellationToken);

        #endregion
    }
}
