// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using SHA3_512 = BlackSharp.Core.Security.Cryptography.SHA3_512;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Implements complete hardware export folders using Avalonia folder selection and screenshot rendering.
    /// </summary>
    public sealed class AvaloniaHardwareExportService : IHardwareExportService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new Avalonia hardware export service.
        /// </summary>
        /// <param name="owner">The window that owns export dialogs.</param>
        public AvaloniaHardwareExportService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the default screenshot width in pixels.
        /// </summary>
        private const double ScreenshotFallbackWidth = 1100.0;

        /// <summary>
        /// References the window that owns the export dialogs.
        /// </summary>
        private readonly Window _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<string> SelectSensorRecordingFolderAsync(CancellationToken cancellationToken)
            => SelectLocalFolderAsync(LanguageResources.SensorRecordingFolderTitle, cancellationToken);

        /// <inheritdoc/>
        public async Task<HardwareExportOptions> SelectOptionsAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var options = await new ExportWindow().ShowDialog<HardwareExportOptions>(_owner);

            cancellationToken.ThrowIfCancellationRequested();

            return options;
        }

        /// <inheritdoc/>
        public async Task<bool> SaveExportAsync(
            HardwareExportOptions options,
            SensorScreenshotExportRequest screenshotRequest,
            IHardwareExportSource source,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(source);

            if (options.IncludeScreenshot != (screenshotRequest != null)
             || (screenshotRequest != null && screenshotRequest.ReportKind != options.ReportKind))
            {
                throw new ArgumentException("The export options and requests are inconsistent.", nameof(options));
            }

            var parentFolderPath = await SelectLocalFolderAsync(LanguageResources.ExportFolderDialogTitle, cancellationToken);

            if (parentFolderPath == null)
            {
                return false;
            }

            await WriteExportAsync(parentFolderPath, options, screenshotRequest, source, cancellationToken);

            return true;
        }

        #endregion

        #region Internal

        /// <summary>
        /// Writes the report and selected artifacts into a new subdirectory of the chosen folder.
        /// </summary>
        /// <param name="parentFolderPath">The chosen local directory for the export.</param>
        /// <param name="options">The selected contents of the export.</param>
        /// <param name="screenshotRequest">The matching screenshot request when a screenshot is included.</param>
        /// <param name="source">The report and firmware data source.</param>
        /// <param name="cancellationToken">A token that cancels data collection or file writes.</param>
        /// <returns>A task that completes when the selected artifacts have been written.</returns>
        /// <exception cref="InvalidOperationException">The report detail level does not match the export options.</exception>
        internal async Task WriteExportAsync(
            string parentFolderPath,
            HardwareExportOptions options,
            SensorScreenshotExportRequest screenshotRequest,
            IHardwareExportSource source,
            CancellationToken cancellationToken)
        {
            // Generate the selected hardware report.
            var report = await source.CreateReportAsync(options, cancellationToken);

            if (report?.Report?.ReportKind != options.ReportKind)
            {
                throw new InvalidOperationException("The report detail level does not match the selected export.");
            }

            var acpiTables = options.IncludeACPITables
                ? await source.GetACPITablesAsync(cancellationToken)
                : null;

            cancellationToken.ThrowIfCancellationRequested();

            var timestamp = CreateTimestamp();
            var outputFolderPath = CreateUniqueDirectoryPath(
                parentFolderPath,
                CreateExportFolderName(timestamp));

            Directory.CreateDirectory(outputFolderPath);

            var reportPath = Path.Combine(outputFolderPath, CreateHardwareReportFileName(timestamp));

            await SaveHardwareReportAsync(reportPath, report.Report.ReportText, cancellationToken);

            await File.WriteAllTextAsync(
                Path.ChangeExtension(reportPath, ".html"),
                HardwareHTMLReport.Build(report.Report.ReportText),
                new UTF8Encoding(true),
                cancellationToken);

            if (options.IncludeHardwareData)
            {
                var hardwareDataPath = Path.Combine(outputFolderPath, "MOSAIC-HardwareData-" + timestamp + ".json");

                await SaveHardwareDataAsync(hardwareDataPath, report, cancellationToken);
            }

            if (options.IncludeSensorHistory)
            {
                var historyPath = Path.Combine(outputFolderPath, "MOSAIC-SensorHistory-" + timestamp + ".db");

                var metadata = new SensorHistoryDatabaseMetadata
                {
                    SourceDisplayName     = report.SourceDisplayName,
                    SourceOperatingSystem = report.SourceOperatingSystem,
                    Snapshot              = report.Report.Snapshot,
                };

                await SensorHistoryDatabase.ExportAsync(
                    historyPath,
                    metadata,
                    report.SensorHistories,
                    cancellationToken);
            }

            if (options.IncludeACPITables)
            {
                await SaveACPITablesAsync(outputFolderPath, acpiTables, cancellationToken);
            }

            if (options.IncludeScreenshot)
            {
                var screenshotPath = Path.Combine(outputFolderPath, CreateSensorScreenshotFileName(timestamp));

                await SaveSensorScreenshotAsync(screenshotPath, screenshotRequest, options, cancellationToken);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Opens the platform picker for one folder and reads its local path.
        /// </summary>
        /// <param name="title">The folder picker title.</param>
        /// <param name="cancellationToken">The token checked before opening the picker and after it closes.</param>
        /// <returns>The local directory path, or <see langword="null"/> if the picker closes with no selection.</returns>
        /// <exception cref="OperationCanceledException">The cancellation token is signaled at either check.</exception>
        /// <exception cref="InvalidOperationException">The selected folder has no usable local path.</exception>
        private async Task<string> SelectLocalFolderAsync(string title, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var folders = await _owner.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title         = title,
                    AllowMultiple = false
                });

            cancellationToken.ThrowIfCancellationRequested();

            using var folder = folders.FirstOrDefault();

            if (folder == null)
            {
                return null;
            }

            var path = folder.TryGetLocalPath();

            return !string.IsNullOrWhiteSpace(path)
                 ? path
                 : throw new InvalidOperationException(LanguageResources.SelectedFolderPathUnavailable);
        }

        /// <summary>
        /// Formats the text-report file name with the supplied timestamp.
        /// </summary>
        /// <param name="timestamp">The formatted timestamp to include in the file name.</param>
        /// <returns>The text-report file name.</returns>
        private static string CreateHardwareReportFileName(string timestamp)
        {
            return "MOSAIC-Report-" + timestamp + ".txt";
        }

        /// <summary>
        /// Creates the folder name for one complete hardware export.
        /// </summary>
        /// <param name="timestamp">The formatted timestamp to include in the folder name.</param>
        /// <returns>The export folder name.</returns>
        private static string CreateExportFolderName(string timestamp)
        {
            return "MOSAIC-Export-" + timestamp;
        }

        /// <summary>
        /// Formats the sensor screenshot file name with the supplied timestamp.
        /// </summary>
        /// <param name="timestamp">The formatted timestamp to include in the file name.</param>
        /// <returns>The PNG screenshot file name.</returns>
        private static string CreateSensorScreenshotFileName(string timestamp)
        {
            return "MOSAIC-Sensors-" + timestamp + ".png";
        }

        /// <summary>
        /// Formats the current local time as an invariant export timestamp.
        /// </summary>
        /// <returns>The local timestamp in yyyyMMdd-HHmmss format.</returns>
        private static string CreateTimestamp()
        {
            return DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Finds an unused directory path, adding a numeric suffix when needed.
        /// </summary>
        /// <param name="parentFolderPath">The parent directory path.</param>
        /// <param name="folderName">The requested directory name.</param>
        /// <returns>An unused directory path.</returns>
        /// <exception cref="InvalidOperationException">
        /// The requested name and all supported numeric suffixes already exist.
        /// </exception>
        private static string CreateUniqueDirectoryPath(string parentFolderPath, string folderName)
        {
            var directoryPath = Path.Combine(parentFolderPath, folderName);

            if (!Directory.Exists(directoryPath))
            {
                return directoryPath;
            }

            for (int index = 2; index < 1000; ++index)
            {
                var candidatePath = Path.Combine(parentFolderPath, folderName + "-" + index.ToString(CultureInfo.InvariantCulture));

                if (!Directory.Exists(candidatePath))
                {
                    return candidatePath;
                }
            }

            throw new InvalidOperationException("A unique output folder name could not be created.");
        }

        /// <summary>
        /// Creates a hardware data document containing the snapshot, source metadata, and report hash.
        /// </summary>
        /// <param name="request">The report export request.</param>
        /// <returns>The hardware data document.</returns>
        private static HardwareMonitorDataFile CreateHardwareDataFile(HardwareReportExportRequest request)
        {
            var reportText = request.Report.ReportText ?? string.Empty;

            return new HardwareMonitorDataFile
            {
                CaptureID             = Guid.NewGuid().ToString("D"),
                CapturedUtc           = request.Report.Snapshot.TimestampUtc,
                ApplicationVersion    = GetApplicationVersion(),
                SourceCulture         = Localization.Culture.GetCurrent().Name,
                SourceDisplayName     = request.SourceDisplayName,
                SourceOperatingSystem = request.SourceOperatingSystem,
                ReportKind            = request.Report.ReportKind,
                ReportHash            = Convert.ToHexString(SHA3_512.HashData(Encoding.UTF8.GetBytes(reportText))),
                Snapshot              = request.Report.Snapshot,
            };
        }

        /// <summary>
        /// Retrieves the informational version of the running application.
        /// </summary>
        /// <returns>The informational version, assembly version, or an empty string when unavailable.</returns>
        private static string GetApplicationVersion()
        {
            var assembly = Assembly.GetEntryAssembly();

            return assembly
                ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion
                ?? assembly?.GetName().Version?.ToString()
                ?? string.Empty;
        }

        /// <summary>
        /// Checks whether the requested report kind is extended.
        /// </summary>
        /// <param name="reportKind">The report detail level.</param>
        /// <returns>
        /// <see langword="true"/> for an extended report; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool ShouldIncludeSMBIOS(HardwareMonitorReportKind reportKind)
        {
            return reportKind == HardwareMonitorReportKind.Extended;
        }

        /// <summary>
        /// Writes the report text to the specified file.
        /// </summary>
        /// <param name="filePath">The text-report output path.</param>
        /// <param name="reportText">The report contents.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that completes when the report file has been written.</returns>
        private static async Task SaveHardwareReportAsync(string filePath, string reportText, CancellationToken cancellationToken)
        {
            await using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);

            await WriteHardwareReportAsync(stream, reportText, cancellationToken);
        }

        /// <summary>
        /// Serializes the hardware data document to the specified JSON file.
        /// </summary>
        /// <param name="filePath">The JSON output path.</param>
        /// <param name="request">The report and source metadata to serialize.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The asynchronous save operation.</returns>
        private static async Task SaveHardwareDataAsync(
            string filePath,
            HardwareReportExportRequest request,
            CancellationToken cancellationToken)
        {
            var data = CreateHardwareDataFile(request);

            await using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);

            await HardwareMonitorDataFileSerializer.SerializeAsync(stream, data, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        /// <summary>
        /// Writes the raw ACPI tables. The manifest records source names and read issues.
        /// </summary>
        /// <param name="outputFolderPath">The export folder.</param>
        /// <param name="snapshot">The tables captured on the selected service.</param>
        /// <param name="cancellationToken">A token used to cancel the write.</param>
        /// <returns>The asynchronous save operation.</returns>
        private static async Task SaveACPITablesAsync(
            string outputFolderPath,
            ACPITableSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            if (snapshot?.Tables == null || snapshot.Issues == null)
            {
                throw new InvalidDataException("The ACPI table snapshot is unavailable.");
            }

            var directoryPath = Path.Combine(outputFolderPath, "ACPI");

            Directory.CreateDirectory(directoryPath);

            // Write each table under a safe filename. Record its source name and signature in the manifest.
            for (int index = 0; index < snapshot.Tables.Length; ++index)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var table = snapshot.Tables[index];

                if (table?.Data == null || table.Data.Length != table.Length)
                {
                    throw new InvalidDataException("The ACPI table data does not match its manifest.");
                }

                var tablePath = Path.Combine(directoryPath, CreateACPITableFileName(index));

                await File.WriteAllBytesAsync(tablePath, table.Data, cancellationToken);
            }

            var manifest = new ACPIManifest(
                snapshot.Issues.Length == 0,
                snapshot.Tables.Select((table, index) => new ACPIManifestEntry(
                    CreateACPITableFileName(index), table.Name, table.Signature, table.Length)).ToArray(),
                snapshot.Issues);

            await using var stream = new FileStream(
                Path.Combine(directoryPath, "manifest.json"),
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);

            await JsonSerializer.SerializeAsync(
                stream,
                manifest,
                new JsonSerializerOptions { WriteIndented = true },
                cancellationToken);
        }

        /// <summary>
        /// Formats a numbered binary ACPI table file name.
        /// </summary>
        /// <param name="index">The zero-based table index.</param>
        /// <returns>The binary table file name.</returns>
        private static string CreateACPITableFileName(int index)
        {
            return "Table-" + (index + 1).ToString("D4", CultureInfo.InvariantCulture) + ".bin";
        }

        /// <summary>
        /// Writes and flushes report text to the supplied stream using BOM-enabled UTF-8.
        /// </summary>
        /// <param name="stream">The output stream.</param>
        /// <param name="reportText">The report contents.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that completes when the report text has been written and flushed.</returns>
        private static async Task WriteHardwareReportAsync(Stream stream, string reportText, CancellationToken cancellationToken)
        {
            using var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true);

            await writer.WriteAsync((reportText ?? string.Empty).AsMemory(), cancellationToken);
            await writer.FlushAsync(cancellationToken);
        }

        /// <summary>
        /// Renders and saves a complete sensor screenshot at the specified path.
        /// </summary>
        /// <param name="filePath">The screenshot output path.</param>
        /// <param name="request">The hardware and screenshot settings to render.</param>
        /// <param name="options">The selected export contents.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that completes when the screenshot file has been written.</returns>
        /// <exception cref="SensorScreenshotExportException">The screenshot failed to render or save.</exception>
        private async Task SaveSensorScreenshotAsync(
            string filePath,
            SensorScreenshotExportRequest request,
            HardwareExportOptions options,
            CancellationToken cancellationToken)
        {
            var temporaryPath = filePath + ".tmp";
            bool temporaryFileCreated = false;

            try
            {
                await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    temporaryFileCreated = true;

                    RenderSensorScreenshot(stream, request, options, cancellationToken);

                    await stream.FlushAsync(cancellationToken);
                }

                File.Move(temporaryPath, filePath);

                temporaryFileCreated = false;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                throw new SensorScreenshotExportException(exception);
            }
            finally
            {
                if (temporaryFileCreated)
                {
                    try
                    {
                        File.Delete(temporaryPath);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        // Preserve the original screenshot failure when temporary-file cleanup also fails.
                    }
                }
            }
        }

        /// <summary>
        /// Renders the requested hardware screenshot to the supplied stream.
        /// </summary>
        /// <param name="stream">The screenshot output stream.</param>
        /// <param name="request">The hardware and screenshot settings to render.</param>
        /// <param name="options">The selected export contents.</param>
        /// <param name="cancellationToken">A token used to cancel rendering.</param>
        private void RenderSensorScreenshot(
            Stream stream,
            SensorScreenshotExportRequest request,
            HardwareExportOptions options,
            CancellationToken cancellationToken)
        {
            SensorScreenshotRenderer.Render(
                request.Hardware,
                stream,
                new SensorScreenshotRenderOptions(
                    GetScreenshotWidth(),
                    request.FontSize,
                    request.FontFamily,
                    IsDarkThemeForScreenshot(request),
                    ShouldIncludeSMBIOS(request.ReportKind),
                    options.Categories),
                cancellationToken);
        }

        /// <summary>
        /// Calculates the screenshot width from the owner window, using the default for invalid dimensions.
        /// </summary>
        /// <returns>The screenshot width rounded up to whole pixels.</returns>
        private int GetScreenshotWidth()
        {
            // Use the arranged window width, falling back to Width and then the default for invalid dimensions.
            var width = _owner.Bounds.Width;

            if (double.IsNaN(width)
             || double.IsInfinity(width)
             || width <= 0.0)
            {
                width = _owner.Width;
            }

            if (double.IsNaN(width)
             || double.IsInfinity(width)
             || width <= 0.0)
            {
                width = ScreenshotFallbackWidth;
            }

            return (int)Math.Ceiling(width);
        }

        /// <summary>
        /// Checks whether the owner window or screenshot request selects the dark theme.
        /// </summary>
        /// <param name="request">The screenshot theme preference.</param>
        /// <returns>
        /// <see langword="true"/> when either source selects the dark theme; otherwise, <see langword="false"/>.
        /// </returns>
        private bool IsDarkThemeForScreenshot(SensorScreenshotExportRequest request)
        {
            return Equals(_owner.ActualThemeVariant, ThemeVariant.Dark)
                || request.IsDarkTheme;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Describes the files and issues in an ACPI export.
        /// </summary>
        private readonly struct ACPIManifest
        {
            #region Constructor

            /// <summary>
            /// Creates a value that describes the files and issues in an ACPI export.
            /// </summary>
            /// <param name="isComplete">Whether the export completed with no issues.</param>
            /// <param name="tables">The files in the export.</param>
            /// <param name="issues">The reported table issues.</param>
            public ACPIManifest(bool isComplete, ACPIManifestEntry[] tables, ACPITableSnapshotIssue[] issues)
            {
                IsComplete = isComplete;
                Tables     = tables;
                Issues     = issues;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the ACPI manifest schema version.
            /// </summary>
            public int FormatVersion => 1;

            /// <summary>
            /// Gets whether the export completed with no issues.
            /// </summary>
            public bool IsComplete { get; }

            /// <summary>
            /// Gets the files in the export.
            /// </summary>
            public ACPIManifestEntry[] Tables { get; }

            /// <summary>
            /// Gets the reported table issues.
            /// </summary>
            public ACPITableSnapshotIssue[] Issues { get; }

            #endregion
        }

        /// <summary>
        /// Identifies a file containing an exported ACPI table.
        /// </summary>
        private readonly struct ACPIManifestEntry
        {
            #region Constructor

            /// <summary>
            /// Creates a value that identifies a file containing an exported ACPI table.
            /// </summary>
            /// <param name="fileName">The name of the exported binary file.</param>
            /// <param name="name">The original table name.</param>
            /// <param name="signature">The table signature.</param>
            /// <param name="length">The table size in bytes.</param>
            public ACPIManifestEntry(string fileName, string name, string signature, int length)
            {
                FileName  = fileName;
                Name      = name;
                Signature = signature;
                Length    = length;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the name of the exported binary file.
            /// </summary>
            public string FileName { get; }

            /// <summary>
            /// Gets the original table name.
            /// </summary>
            public string Name { get; }

            /// <summary>
            /// Gets the table signature.
            /// </summary>
            public string Signature { get; }

            /// <summary>
            /// Gets the table size in bytes.
            /// </summary>
            public int Length { get; }

            #endregion
        }

        #endregion
    }
}
