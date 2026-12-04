// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.Updater.ViewModels;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitor.Updater.Tests
{
    /// <summary>
    /// Verifies presentation states for idle or invalid updater invocations.
    /// </summary>
    [TestClass]
    public sealed class UpdaterWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that manual launch displays guidance. Remote cancellation remains disabled.
        /// </summary>
        [TestMethod]
        public async Task ManualLaunchShowsGuidanceWhenActivatedAgain()
        {
            // Arrange
            var viewModel = new UpdaterWindowViewModel(Array.Empty<string>());
            var expectedStatus = HardwareMonitorTranslation.UpdaterManualStartWarning(AppContext.BaseDirectory);

            // Act
            await viewModel.StartAsync();
            await viewModel.StartAsync();

            // Assert
            Assert.AreEqual(expectedStatus, viewModel.StatusText);
            Assert.AreEqual(0.0, viewModel.Progress);
            Assert.IsFalse(viewModel.IsProgressIndeterminate);
            Assert.IsFalse(viewModel.CancelCommand.CanExecute(null));
            Assert.IsFalse(viewModel.CloseCommand.CanExecute(null));
        }

        /// <summary>
        /// Verifies that missing launch context reports an actionable error.
        /// </summary>
        /// <param name="mode">The automatic update mode.</param>
        /// <param name="expectedError">The diagnostic for the missing input.</param>
        [DataRow(UpdateCommandLine.StartUpdateArg, "Calling application was not found.")]
        [DataRow(UpdateCommandLine.StartSelfUpdateArg, "Update source directory was not provided.")]
        [TestMethod]
        public async Task MissingUpdateInputEnablesCloseAndDisablesCancel(string mode, string expectedError)
        {
            // Arrange
            var viewModel = new UpdaterWindowViewModel([mode]);

            // Act
            await viewModel.StartAsync();

            // Assert
            StringAssert.Contains(viewModel.StatusText, expectedError);
            Assert.AreEqual(0.0, viewModel.Progress);
            Assert.IsFalse(viewModel.IsProgressIndeterminate);
            Assert.IsFalse(viewModel.CancelCommand.CanExecute(null));
            Assert.IsTrue(viewModel.CloseCommand.CanExecute(null));
        }

        /// <summary>
        /// Verifies that an incomplete remote launch publishes its validation failure to the supplied status file.
        /// </summary>
        [TestMethod]
        public async Task RemoteLaunchWithoutAJobIDPublishesTerminalFailure()
        {
            // Arrange
            var root       = Directory.CreateTempSubdirectory();
            var statusPath = Path.Combine(root.FullName, "updates", "status.json");

            try
            {
                var viewModel = new UpdaterWindowViewModel(
                [
                    UpdateCommandLine.StartRemoteUpdateArg,
                    $"{UpdateCommandLine.RemoteUpdateStatusPathArg}={statusPath}",
                ]);

                var jsonOptions = new JsonSerializerOptions
                {
                    Converters = { new JsonStringEnumConverter() },
                };

                // Act
                await viewModel.StartAsync();

                // Assert
                var status = JsonSerializer.Deserialize<RemoteUpdateStatus>(File.ReadAllText(statusPath), jsonOptions);
                Assert.IsNotNull(status);
                Assert.AreEqual(RemoteUpdateJobState.Failed, status.State);
                Assert.AreEqual(viewModel.StatusText, status.Message);
                StringAssert.Contains(status.Message, "Remote update arguments are incomplete.");
                Assert.IsFalse(status.CanCancel);
                Assert.IsTrue(viewModel.CloseCommand.CanExecute(null));
            }
            finally
            {
                root.Delete(true);
            }
        }

        #endregion
    }
}
