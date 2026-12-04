// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the export selection defaults and the mandatory report.
    /// </summary>
    [TestClass]
    public sealed class ExportWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that a new export includes every optional component.
        /// </summary>
        [TestMethod]
        public void DefaultSelectionIncludesAllComponents()
        {
            // Arrange
            HardwareExportOptions selected = null;
            var viewModel = new ExportWindowViewModel();

            viewModel.CloseRequested += (_, options) => selected = options;

            // Act
            viewModel.ExportCommand.Execute(null);

            // Assert
            Assert.IsTrue(viewModel.IncludeReport);

            Assert.IsNotNull(selected);

            Assert.IsTrue(selected.IncludeHardwareData);
            Assert.IsTrue(selected.IncludeSensorHistory);
            Assert.IsTrue(selected.IncludeScreenshot);
            Assert.IsTrue(selected.IncludeACPITables);
            Assert.IsTrue(selected.IncludeAllSMBIOSTables);

            Assert.AreEqual(HardwareMonitorReportKind.Extended, selected.ReportKind);
        }

        /// <summary>
        /// Verifies that the report stays included when every optional component is disabled.
        /// </summary>
        [TestMethod]
        public void OptionalComponentsCanBeDisabled()
        {
            // Arrange
            HardwareExportOptions selected = null;

            var viewModel = new ExportWindowViewModel
            {
                IncludeHardwareData    = false,
                IncludeSensorHistory   = false,
                IncludeScreenshot      = false,
                IncludeACPITables      = false,
                IncludeAllSMBIOSTables = false,
            };

            viewModel.CloseRequested += (_, options) => selected = options;

            // Act
            viewModel.ExportCommand.Execute(null);

            // Assert
            Assert.IsTrue(viewModel.IncludeReport);

            Assert.IsNotNull(selected);

            Assert.IsFalse(selected.IncludeHardwareData);
            Assert.IsFalse(selected.IncludeSensorHistory);
            Assert.IsFalse(selected.IncludeScreenshot);
            Assert.IsFalse(selected.IncludeACPITables);
            Assert.IsFalse(selected.IncludeAllSMBIOSTables);

            Assert.AreEqual(HardwareMonitorReportKind.Standard, selected.ReportKind);
        }

        /// <summary>
        /// Verifies that canceling does not produce an export selection.
        /// </summary>
        [TestMethod]
        public void CancelReturnsNoSelection()
        {
            // Arrange
            HardwareExportOptions selected = new();

            var viewModel = new ExportWindowViewModel();

            viewModel.CloseRequested += (_, options) => selected = options;

            // Act
            viewModel.CancelCommand.Execute(null);

            // Assert
            Assert.IsNull(selected);
        }

        #endregion
    }
}
