// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.Models;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Models
{
    /// <summary>
    /// Verifies small immutable models and export request validation.
    /// </summary>
    [TestClass]
    public sealed class MVVMModelCoverageTests
    {
        #region Public

        /// <summary>
        /// Verifies selection items and application update results retain their complete state.
        /// </summary>
        [TestMethod]
        public void SelectionAndUpdateModelsRetainValues()
        {
            // Act and assert
            var selection = new SelectionItem<TemperatureUnit>(TemperatureUnit.Kelvin, null, null);

            Assert.AreEqual(TemperatureUnit.Kelvin, selection.Value      );
            Assert.AreEqual(string.Empty          , selection.DisplayName);
            Assert.AreEqual(string.Empty          , selection.ToolTip    );

            Assert.IsTrue(selection.IsEnabled);

            var result = new ApplicationUpdateResult(true, "Ready")
            {
                IsUpdateAvailable = true,
                AvailableVersion  = new Version(2, 0),
                ReleaseNotes      = "Release notes",
            };

            Assert.IsTrue(result.UpdateStarted);

            Assert.AreEqual("Ready", result.Message);

            Assert.IsTrue(result.IsUpdateAvailable);

            Assert.AreEqual(new Version(2, 0), result.AvailableVersion);
            Assert.AreEqual("Release notes"  , result.ReleaseNotes    );

            var connectionOptions = new HardwareMonitorConnectionOptions { Host = "host", Port = 1234 };
            var target            = new RemoteUpdateTarget("id", "System", connectionOptions);

            Assert.AreEqual("id"    , target.ID         );
            Assert.AreEqual("System", target.DisplayName);

            Assert.AreSame(connectionOptions, target.ConnectionOptions);
        }

        /// <summary>
        /// Checks required inputs for report and screenshot export requests.
        /// Valid requests retain the supplied report or screenshot data.
        /// </summary>
        [TestMethod]
        public void ExportRequestsRetainValuesAndRejectMissingRequiredData()
        {
            // Act and assert
            var report = new HardwareMonitorReportResult
            {
                ReportKind = HardwareMonitorReportKind.Extended,
                ReportText = "Report",
                Snapshot   = HardwareMonitorSnapshot.Empty,
            };
            var reportRequest = new HardwareReportExportRequest(report, null, null);

            Assert.AreSame(report, reportRequest.Report);

            Assert.AreEqual(string.Empty, reportRequest.SourceDisplayName    );
            Assert.AreEqual(string.Empty, reportRequest.SourceOperatingSystem);

            var hardware = Array.Empty<HardwareTreeNodeViewModel>();
            var screenshotRequest = new SensorScreenshotExportRequest(
                HardwareMonitorReportKind.Standard,
                hardware,
                12.5,
                null,
                true);

            Assert.AreEqual(HardwareMonitorReportKind.Standard, screenshotRequest.ReportKind);

            Assert.AreSame(hardware, screenshotRequest.Hardware);

            Assert.AreEqual(12.5        , screenshotRequest.FontSize  );
            Assert.AreEqual(string.Empty, screenshotRequest.FontFamily);

            Assert.IsTrue(screenshotRequest.IsDarkTheme);

            Assert.ThrowsExactly<ArgumentNullException>(() => new HardwareReportExportRequest(null, null, null));
            Assert.ThrowsExactly<ArgumentNullException>(
                () => new SensorScreenshotExportRequest(
                    HardwareMonitorReportKind.Standard,
                    null,
                    12,
                    string.Empty,
                    false));
        }

        #endregion
    }
}
