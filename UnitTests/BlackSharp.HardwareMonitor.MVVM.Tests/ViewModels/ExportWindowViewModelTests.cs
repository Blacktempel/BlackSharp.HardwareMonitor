// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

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
        /// Verifies that the default export includes every hardware category.
        /// The identity fields are disabled by default.
        /// </summary>
        [TestMethod]
        public void DefaultSelectionIncludesAllCategoriesAndOmitsIdentityFields()
        {
            // Arrange
            HardwareExportOptions selected = null;
            var viewModel = new ExportWindowViewModel();

            viewModel.CloseRequested += (_, options) => selected = options;

            // Act
            viewModel.ExportCommand.Execute(null);

            // Assert

            Assert.IsNotNull(selected);

            Assert.IsTrue(viewModel.AllSelected);
            CollectionAssert.AreEquivalent(Enum.GetValues<HardwareKind>().Where(kind => kind != HardwareKind.Unknown).ToArray(), selected.Categories);

            Assert.IsFalse(selected.ReportOptions.IncludeComputerName);
            Assert.IsFalse(selected.ReportOptions.IncludeUserName);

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

            Assert.IsNotNull(selected);

            Assert.IsFalse(selected.IncludeHardwareData);
            Assert.IsFalse(selected.IncludeSensorHistory);
            Assert.IsFalse(selected.IncludeScreenshot);
            Assert.IsFalse(selected.IncludeACPITables);
            Assert.IsFalse(selected.IncludeAllSMBIOSTables);

            Assert.AreEqual(HardwareMonitorReportKind.Standard, selected.ReportKind);
        }

        /// <summary>
        /// Verifies that an empty category selection prevents export.
        /// Selecting a category enables the export command.
        /// </summary>
        [TestMethod]
        public void ExportRequiresAtLeastOneCategory()
        {
            // Arrange
            var viewModel = new ExportWindowViewModel();
            bool closed   = false;

            viewModel.CloseRequested += (_, _) => closed = true;

            // Act
            viewModel.ClearAllCommand.Execute(null);

            var canExportEmpty = viewModel.ExportCommand.CanExecute(null);
            var emptySummary   = viewModel.SelectionSummary;

            viewModel.ExportCommand.Execute(null);
            viewModel.Categories.Single(category => category.HardwareKind == HardwareKind.Memory).IsSelected = true;

            // Assert
            Assert.IsFalse(canExportEmpty);
            Assert.IsFalse(closed);
            Assert.IsFalse(viewModel.AllSelected);

            Assert.AreEqual($"0 / {viewModel.Categories.Count}", emptySummary);
            Assert.AreEqual($"1 / {viewModel.Categories.Count}", viewModel.SelectionSummary);

            Assert.IsTrue(viewModel.ExportCommand.CanExecute(null));
        }

        /// <summary>
        /// Verifies that the report request uses the selected category.
        /// Each identity field has its own setting.
        /// </summary>
        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public void ReportRequestReflectsCategoryAndIdentitySelection(bool includeUserName, bool includeComputerName)
        {
            // Arrange
            HardwareExportOptions selected = null;

            var viewModel = new ExportWindowViewModel
            {
                AllSelected         = false,
                IncludeUserName     = includeUserName,
                IncludeComputerName = includeComputerName,
            };

            viewModel.Categories.Single(category => category.HardwareKind == HardwareKind.Memory).IsSelected = true;
            viewModel.CloseRequested += (_, options) => selected = options;

            // Act
            viewModel.ExportCommand.Execute(null);

            // Assert
            Assert.IsNotNull(selected);
            Assert.IsFalse(selected.IncludeACPITables);
            Assert.IsFalse(selected.IncludeAllSMBIOSTables);

            var request = selected.ReportOptions;
            CollectionAssert.AreEqual(new[] { HardwareKind.Memory }, request.Categories);

            Assert.AreEqual(includeUserName, request.IncludeUserName);
            Assert.AreEqual(includeComputerName, request.IncludeComputerName);
            Assert.AreEqual(HardwareMonitorReportKind.Standard, request.ReportKind);
        }

        /// <summary>
        /// Verifies that selecting every category restores the previous table choices.
        /// </summary>
        [TestMethod]
        public void SelectAllRestoresTableChoices()
        {
            // Arrange
            var viewModel = new ExportWindowViewModel { IncludeACPITables = false };
            viewModel.AllSelected = false;

            // Act
            viewModel.SelectAllCommand.Execute(null);

            // Assert
            Assert.IsTrue(viewModel.AllSelected);
            Assert.AreEqual($"{viewModel.Categories.Count} / {viewModel.Categories.Count}", viewModel.SelectionSummary);

            Assert.IsTrue(viewModel.IsACPISelected);
            Assert.IsTrue(viewModel.IsFirmwareSelected);
            Assert.IsFalse(viewModel.IncludeACPITables);
            Assert.IsTrue(viewModel.IncludeAllSMBIOSTables);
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
