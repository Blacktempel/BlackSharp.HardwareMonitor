// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the behavior of hardware monitor credential editor view model.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorCredentialEditorViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that mark persisted notifies is new and dependent property once.
        /// </summary>
        [TestMethod]
        public void MarkPersisted_NotifiesIsNewAndDependentPropertyOnce()
        {
            // Arrange
            var viewModel     = HardwareMonitorCredentialEditorViewModel.CreateNew();
            var notifications = new List<string>();
            viewModel.PropertyChanged += (sender, eventArgs) =>
                notifications.Add(eventArgs.PropertyName);

            // Act
            viewModel.MarkPersisted();

            // Assert
            CollectionAssert.AreEquivalent(
                new[]
                {
                    nameof(HardwareMonitorCredentialEditorViewModel.IsNew),
                    nameof(HardwareMonitorCredentialEditorViewModel.CanEditID),
                },
                notifications);
        }

        /// <summary>
        /// Verifies that role selection preserves the selected access role value.
        /// </summary>
        [TestMethod]
        public void CreateUpdate_RoleSelectionPreservesSelectedAccessRoleValue()
        {
            // Arrange
            var viewModel = new HardwareMonitorCredentialEditorViewModel(
                new HardwareMonitorCredentialInfo
                {
                    Role = HardwareMonitorAccessRole.Administrator,
                });

            // Act
            var selectedRole = viewModel.SelectedRole;
            viewModel.SelectedRole = viewModel.Roles.First(item => item.Value == HardwareMonitorAccessRole.User);
            var update = viewModel.CreateUpdate();

            // Assert
            Assert.AreEqual(HardwareMonitorAccessRole.Administrator, selectedRole.Value);
            Assert.AreEqual(HardwareMonitorAccessRole.User         , update.Role       );
        }

        #endregion
    }
}
