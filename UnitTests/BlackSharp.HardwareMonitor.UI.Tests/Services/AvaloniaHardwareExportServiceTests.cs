// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using System.Text;
using System.Text.Json;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using SHA3_512 = BlackSharp.Core.Security.Cryptography.SHA3_512;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies hardware export with an isolated directory and a synthetic capture.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class AvaloniaHardwareExportServiceTests
    {
        #region Public

        /// <summary>
        /// Verifies the contents of the default export.
        /// </summary>
        [TestMethod]
        public async Task ExportWritesMatchingArtifactsToTheSelectedDirectory()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

                var exportDirectory = await session.Dispatch<DirectoryInfo>(async () =>
                {
                    // Arrange
                    var source     = new ExportSource();
                    var options    = new HardwareExportOptions();
                    var screenshot = new SensorScreenshotExportRequest(options.ReportKind, Array.Empty<HardwareTreeNodeViewModel>(), 12, "Inter", false);
                    var owner      = new Window { Width = 800 };
                    var service    = new AvaloniaHardwareExportService(owner);

                    try
                    {
                        // Act
                        await service.WriteExportAsync(root.FullName, options, screenshot, source, CancellationToken.None);

                        return root.GetDirectories("MOSAIC-Export-*").Single();
                    }
                    finally
                    {
                        owner.Close();
                    }
                }, CancellationToken.None);

                // Assert
                Assert.HasCount(6, exportDirectory.GetFileSystemInfos());
                Assert.HasCount(1, exportDirectory.GetFiles("MOSAIC-Report-*.html"));

                var reportBytes = await File.ReadAllBytesAsync(exportDirectory.GetFiles("MOSAIC-Report-*.txt").Single().FullName);
                var reportText  = Encoding.UTF8.GetString(reportBytes.AsSpan(3));

                CollectionAssert.AreEqual(Encoding.UTF8.GetPreamble(), reportBytes[..3]);
                Assert.AreEqual(ExportSource.ReportText, reportText);

                var dataBytes = await File.ReadAllBytesAsync(exportDirectory.GetFiles("MOSAIC-HardwareData-*.json").Single().FullName);
                var data      = HardwareMonitorDataFileSerializer.Deserialize(dataBytes);

                Assert.AreEqual(HardwareMonitorReportKind.Extended, data.ReportKind);
                Assert.AreEqual(ExportSource.TimestampUtc, data.CapturedUtc);
                Assert.AreEqual("Sample system", data.SourceDisplayName);
                Assert.AreEqual("device", data.Snapshot.Hardware.Single().HardwareID);
                Assert.AreEqual(Convert.ToHexString(SHA3_512.HashData(Encoding.UTF8.GetBytes(reportText))), data.ReportHash);

                var history = SensorHistoryDatabase.Open(exportDirectory.GetFiles("MOSAIC-SensorHistory-*.db").Single().FullName);
                var samples = await history.ReadAsync("device", "value", ExportSource.TimestampUtc.AddSeconds(-1),
                    ExportSource.TimestampUtc.AddSeconds(1), 16, CancellationToken.None);

                Assert.AreEqual(ExportSource.TimestampUtc, samples.Single().TimestampUtc);
                Assert.AreEqual(37.5, samples.Single().Value);

                var firmwareDirectory = exportDirectory.GetDirectories("ACPI").Single();
                var table             = await File.ReadAllBytesAsync(Path.Combine(firmwareDirectory.FullName, "Table-0001.bin"));

                CollectionAssert.AreEqual(new byte[] { 0x41, 0x42 }, table);

                using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(firmwareDirectory.FullName, "manifest.json")));
                var entry = manifest.RootElement.GetProperty("Tables")[0];

                Assert.IsFalse(manifest.RootElement.GetProperty("IsComplete").GetBoolean());
                Assert.AreEqual("fixture-table", entry.GetProperty("Name").GetString());
                Assert.AreEqual("Table-0001.bin", entry.GetProperty("FileName").GetString());
                Assert.AreEqual("Unavailable", manifest.RootElement.GetProperty("Issues")[0].GetProperty("Reason").GetString());

                var png = await File.ReadAllBytesAsync(exportDirectory.GetFiles("MOSAIC-Sensors-*.png").Single().FullName);

                CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
                Assert.IsEmpty(exportDirectory.GetFiles("*.tmp"));
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that the HTML report uses the same text as the TXT export.
        /// </summary>
        [TestMethod]
        public async Task HTMLExportUsesTheSelectedReport()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                var source  = new ExportSource();

                var options = new HardwareExportOptions
                {
                    Categories           = [HardwareKind.Memory],
                    IncludeUserName      = true,
                    IncludeHardwareData  = false,
                    IncludeSensorHistory = false,
                    IncludeScreenshot    = false,
                };

                await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

                // Act
                await session.Dispatch(async () =>
                {
                    var owner   = new Window();
                    var service = new AvaloniaHardwareExportService(owner);

                    try
                    {
                        await service.WriteExportAsync(root.FullName, options, null, source, CancellationToken.None);
                    }
                    finally
                    {
                        owner.Close();
                    }
                }, CancellationToken.None);

                // Assert
                Assert.AreEqual(1, source.ReportRequests);
                Assert.AreEqual(0, source.FirmwareRequests);

                Assert.IsNotNull(source.RequestedOptions);
                CollectionAssert.AreEqual(options.Categories, source.RequestedOptions.Categories);

                Assert.IsTrue(source.RequestedOptions.IncludeUserName);
                Assert.IsFalse(source.RequestedOptions.IncludeComputerName);

                var exportDirectory = root.GetDirectories("MOSAIC-Export-*").Single();
                var report          = exportDirectory.GetFiles("MOSAIC-Report-*.txt").Single();
                var html            = exportDirectory.GetFiles("MOSAIC-Report-*.html").Single();

                Assert.HasCount(2, exportDirectory.GetFileSystemInfos());

                Assert.AreEqual(Path.GetFileNameWithoutExtension(report.Name), Path.GetFileNameWithoutExtension(html.Name));
                Assert.AreEqual(ExportSource.ReportText, await File.ReadAllTextAsync(report.FullName));
                Assert.AreEqual(HardwareHTMLReport.Build(ExportSource.ReportText), await File.ReadAllTextAsync(html.FullName));
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a mismatched report cancels the export.
        /// </summary>
        [TestMethod]
        public async Task MismatchedReportAbortsBeforeWritingExportFiles()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

                var error = await session.Dispatch<InvalidOperationException>(async () =>
                {
                    // Arrange
                    var source  = new ExportSource { ReportKindOverride = HardwareMonitorReportKind.Standard };
                    var options = new HardwareExportOptions { IncludeScreenshot = false };
                    var owner   = new Window();
                    var service = new AvaloniaHardwareExportService(owner);

                    try
                    {
                        // Act and assert
                        var result = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
                            service.WriteExportAsync(root.FullName, options, null, source, CancellationToken.None));

                        // Assert
                        Assert.AreEqual(1, source.ReportRequests);
                        Assert.AreEqual(0, source.FirmwareRequests);

                        return result;
                    }
                    finally
                    {
                        owner.Close();
                    }
                }, CancellationToken.None);

                // Assert
                StringAssert.Contains(error.Message, "report detail level");
                Assert.IsEmpty(root.GetFileSystemInfos());
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Checks that confirming the export dialog returns the selected options.
        /// Canceling the dialog returns no selection.
        /// </summary>
        /// <param name="accept">Whether to accept the selected export contents.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ExportDialogReturnsTheSelectedOptionsOnlyWhenAccepted(bool accept)
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(async () =>
            {
                // Arrange
                var owner   = new Window();
                var service = new AvaloniaHardwareExportService(owner);

                try
                {
                    owner.Show();
                    Dispatcher.UIThread.RunJobs();

                    var selection = service.SelectOptionsAsync(CancellationToken.None);
                    Dispatcher.UIThread.RunJobs();

                    var dialog = owner.OwnedWindows.OfType<ExportWindow>().Single();
                    var categories = dialog.FindControl<Button>("SelectAllCategoriesButton");

                    Assert.IsNotNull(categories);
                    Assert.IsTrue(categories.IsFocused);

                    var smbios = dialog.GetVisualDescendants().OfType<CheckBox>()
                        .Single(box => Equals(box.Content, LanguageResources.ExportAllSMBIOSTablesOption));

                    var screenshot = dialog.GetVisualDescendants().OfType<CheckBox>()
                        .Single(box => Equals(box.Content, LanguageResources.ExportScreenshotOption));

                    // Act
                    smbios.IsChecked     = false;
                    screenshot.IsChecked = false;
                    dialog.KeyPressQwerty(accept ? PhysicalKey.Enter : PhysicalKey.Escape, RawInputModifiers.None);
                    var options = await selection.WaitAsync(TimeSpan.FromSeconds(5));

                    // Assert
                    Assert.IsEmpty(owner.OwnedWindows);

                    if (accept)
                    {
                        Assert.IsNotNull(options);
                        Assert.AreEqual(HardwareMonitorReportKind.Standard, options.ReportKind);
                        Assert.IsFalse(options.IncludeScreenshot);
                        Assert.IsTrue(options.IncludeHardwareData);
                    }
                    else
                    {
                        Assert.IsNull(options);
                    }
                }
                finally
                {
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Supplies deterministic report text, telemetry, history observations and firmware data.
        /// </summary>
        private sealed class ExportSource : IHardwareExportSource
        {
            /// <summary>
            /// Stores the text of the fixture's report.
            /// </summary>
            public const string ReportText = "Sample report λ";

            /// <summary>
            /// Stores the timestamp shared by the fixture's snapshot and observation.
            /// </summary>
            public static readonly DateTime TimestampUtc = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

            /// <summary>
            /// Gets the number of requests for the report fixture.
            /// </summary>
            public int ReportRequests { get; private set; }

            /// <summary>
            /// Gets the options supplied for the most recent report request.
            /// </summary>
            public HardwareExportOptions RequestedOptions { get; private set; }

            /// <summary>
            /// Gets the number of requests for the firmware fixture.
            /// </summary>
            public int FirmwareRequests { get; private set; }

            /// <summary>
            /// Gets the report kind returned in place of the requested kind, when configured.
            /// </summary>
            public HardwareMonitorReportKind? ReportKindOverride { get; init; }

            /// <inheritdoc/>
            public Task<HardwareReportExportRequest> CreateReportAsync(
                HardwareExportOptions options,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ++ReportRequests;
                RequestedOptions = options;

                var hardware = new HardwareModel
                {
                    HardwareID = "device",
                    Name       = "Device",
                    Sensors    = [new SensorModel { SensorID = "value", Name = "Reading", Value = 37.5 }],
                };
                var report = new HardwareMonitorReportResult
                {
                    ReportKind = ReportKindOverride ?? options.ReportKind,
                    ReportText = ReportText,
                    Snapshot   = new HardwareMonitorSnapshot { TimestampUtc = TimestampUtc, Hardware = [hardware] },
                };

                SensorHistorySeries[] history = options.IncludeSensorHistory
                    ?
                    [
                        new SensorHistorySeries
                        {
                            HardwareID = "device",
                            SensorID   = "value",
                            Samples    = [new SensorHistoryPoint { TimestampUtc = TimestampUtc, Value = 37.5 }],
                        },
                    ]
                    : Array.Empty<SensorHistorySeries>();

                return Task.FromResult(new HardwareReportExportRequest(report, "Sample system", "Sample OS", history));
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ++FirmwareRequests;

                return Task.FromResult(new ACPITableSnapshot
                {
                    Tables = [new ACPITableSnapshotEntry { Name = "fixture-table", Signature = "TEST", Length = 2, Data = [0x41, 0x42] }],
                    Issues = [new ACPITableSnapshotIssue { Name = "missing", Reason = "Unavailable" }],
                });
            }
        }

        #endregion
    }
}
