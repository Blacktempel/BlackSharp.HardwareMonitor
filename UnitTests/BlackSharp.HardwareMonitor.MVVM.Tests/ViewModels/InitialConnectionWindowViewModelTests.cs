// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the first-start connection choice.
    /// </summary>
    [TestClass]
    public sealed class InitialConnectionWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies selection aliases, property notifications and both close results.
        /// </summary>
        [TestMethod]
        public void CommandsReturnTheSelectedInitialConnectionMode()
        {
            // Arrange
            var results       = new List<InitialConnectionMode?>();
            var notifications = new List<string>();
            var viewModel     = new InitialConnectionWindowViewModel();

            viewModel.CloseRequested += (_, mode) => results.Add(mode);

            // Act and assert
            viewModel.PropertyChanged += (_, eventArgs) => notifications.Add(eventArgs.PropertyName);

            Assert.AreEqual(InitialConnectionMode.Local, viewModel.SelectedMode);

            Assert.IsTrue(viewModel.IsLocalSelected);

            Assert.IsFalse(viewModel.IsRemoteSelected);

            viewModel.IsLocalSelected  = false;
            viewModel.IsRemoteSelected = true;

            Assert.AreEqual(InitialConnectionMode.Remote, viewModel.SelectedMode);

            Assert.IsFalse(viewModel.IsLocalSelected);

            Assert.IsTrue(viewModel.IsRemoteSelected);

            CollectionAssert.Contains(notifications, nameof(viewModel.IsLocalSelected));
            CollectionAssert.Contains(notifications, nameof(viewModel.IsRemoteSelected));

            viewModel.ContinueCommand.Execute(null);
            viewModel.CancelCommand.Execute(null);

            CollectionAssert.AreEqual(
                new InitialConnectionMode?[] { InitialConnectionMode.Remote, null },
                results);

        }

        #endregion
    }
}
