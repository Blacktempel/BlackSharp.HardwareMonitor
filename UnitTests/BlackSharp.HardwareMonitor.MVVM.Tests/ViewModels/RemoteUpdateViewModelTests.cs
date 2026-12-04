// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies remote-update target and window presentation behavior.
    /// </summary>
    [TestClass]
    public sealed class RemoteUpdateViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies target state, selection callbacks, progress, and failure presentation.
        /// </summary>
        [TestMethod]
        public void TargetAppliesRemoteUpdateStatusAndFailures()
        {
            // Act and assert
            int selectionChanges = 0;
            var target = new RemoteUpdateTarget(
                "id",
                "System",
                new HardwareMonitorConnectionOptions { Host = "host", Port = 1234 });
            var viewModel = new RemoteUpdateTargetViewModel(target);

            viewModel.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(RemoteUpdateTargetViewModel.IsSelected))
                {
                    ++selectionChanges;
                }
            };

            Assert.AreEqual("System"   , viewModel.DisplayName      );
            Assert.AreEqual("host:1234", viewModel.ConnectionSummary);

            Assert.AreSame(target, viewModel.Target);

            viewModel.ApplyStatus(null);
            viewModel.ApplyStatus(
                new RemoteUpdateStatus
                {
                    State           = RemoteUpdateJobState.UpdateAvailable,
                    ProgressPercent = 42.5,
                });

            Assert.IsTrue(viewModel.IsEligible);
            Assert.IsTrue(viewModel.IsSelected);

            Assert.AreEqual(42.5, viewModel.ProgressPercent);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            Assert.AreEqual(1, selectionChanges);

            viewModel.IsSelected = true;

            Assert.AreEqual(1, selectionChanges);

            var notSelected = new RemoteUpdateTargetViewModel(target);

            notSelected.ApplyStatus(
                new RemoteUpdateStatus { State = RemoteUpdateJobState.UpdateAvailable },
                false);

            Assert.IsTrue(notSelected.IsEligible);

            Assert.IsFalse(notSelected.IsSelected);

            viewModel.SetStatus(null);

            Assert.AreEqual(string.Empty, viewModel.StatusText);

            viewModel.SetFailure(new InvalidOperationException("Expected"));

            Assert.AreEqual("Expected", viewModel.StatusText);

            Assert.IsFalse(viewModel.IsEligible);
            Assert.IsFalse(viewModel.IsSelected);

            viewModel.SetFailure(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            Assert.ThrowsExactly<ArgumentNullException>(() => new RemoteUpdateTargetViewModel(null));
        }

        /// <summary>
        /// Verifies initialization, aggregate selection, terminal update execution, and close commands.
        /// </summary>
        [TestMethod]
        public async Task WindowChecksAndStartsEligibleTargetsAsync()
        {
            // Act and assert
            var client = new TestRemoteUpdateClient
            {
                CheckResult = new RemoteUpdateStatus { State = RemoteUpdateJobState.UpdateAvailable },
                StartResult = new RemoteUpdateStatus { State = RemoteUpdateJobState.Completed },
            };
            var factory = new TestRemoteUpdateClientFactory(client);
            int closed  = 0;
            var viewModel = new RemoteUpdateWindowViewModel(
                new[] { CreateTarget("one") },
                factory,
                CancellationToken.None,
                userCancellationTimeoutSeconds: 1);

            viewModel.CloseRequested += (_, _) => ++closed;

            Assert.IsFalse(viewModel.AllSelected);
            Assert.IsFalse(viewModel.StartCommand.CanExecute(null));
            Assert.IsFalse(viewModel.CloseCommand.CanExecute(null));

            await viewModel.InitializeAsync();

            Assert.IsFalse(viewModel.IsRunning);

            Assert.IsTrue(viewModel.AllSelected);
            Assert.IsTrue(viewModel.StartCommand.CanExecute(null));

            viewModel.AllSelected = false;

            Assert.IsFalse(viewModel.Targets[0].IsSelected);

            viewModel.AllSelected = true;

            Assert.IsTrue(viewModel.Targets[0].IsSelected);

            await viewModel.StartCommand.ExecuteAsync(null);

            Assert.IsTrue(viewModel.IsCompleted);

            Assert.IsFalse(viewModel.IsRunning);

            Assert.AreEqual(1, client.StartCount                        );
            Assert.AreEqual(5, client.LastUserCancellationTimeoutSeconds);

            Assert.IsTrue(viewModel.CloseCommand.CanExecute(null));

            viewModel.CloseCommand.Execute(null);

            Assert.AreEqual(1, closed);

            await viewModel.InitializeAsync();

            Assert.AreEqual(1, client.CheckCount);
        }

        /// <summary>
        /// Checks that the update window shows check and start errors in the target status.
        /// Canceling a check leaves the window idle.
        /// </summary>
        [TestMethod]
        public async Task WindowContainsCheckStartAndCancellationFailuresAsync()
        {
            // Arrange
            var failedClient = new TestRemoteUpdateClient
            {
                CheckException = new IOException("Check failed"),
            };
            var failedWindow = new RemoteUpdateWindowViewModel(
                new[] { CreateTarget("failed") },
                new TestRemoteUpdateClientFactory(failedClient),
                CancellationToken.None,
                false,
                500);

            // Act and assert
            await failedWindow.InitializeAsync();

            Assert.AreEqual("Check failed", failedWindow.Targets[0].StatusText);

            Assert.IsFalse(failedWindow.Targets[0].IsEligible);

            var startClient = new TestRemoteUpdateClient
            {
                CheckResult    = new RemoteUpdateStatus { State = RemoteUpdateJobState.UpdateAvailable },
                StartException = new IOException("Start failed"),
            };
            var startWindow = new RemoteUpdateWindowViewModel(
                new[] { CreateTarget("start") },
                new TestRemoteUpdateClientFactory(startClient),
                CancellationToken.None,
                userCancellationTimeoutSeconds: 500);

            await startWindow.InitializeAsync();
            await startWindow.StartCommand.ExecuteAsync(null);

            Assert.AreEqual("Start failed", startWindow.Targets[0].StatusText             );
            Assert.AreEqual(300           , startClient.LastUserCancellationTimeoutSeconds);

            using var cancellation = new CancellationTokenSource();

            cancellation.Cancel();

            var canceledWindow = new RemoteUpdateWindowViewModel(
                new[] { CreateTarget("canceled") },
                new TestRemoteUpdateClientFactory(new TestRemoteUpdateClient()),
                cancellation.Token);

            await canceledWindow.InitializeAsync();

            Assert.IsFalse(canceledWindow.IsRunning);

            canceledWindow.CancelCommand.Execute(null);

            Assert.ThrowsExactly<ArgumentNullException>(
                () => new RemoteUpdateWindowViewModel(null, null, CancellationToken.None));
        }

        /// <summary>
        /// Verifies active jobs are polled until a terminal status is returned.
        /// </summary>
        [TestMethod]
        public async Task WindowPollsActiveJobsUntilCompletionAsync()
        {
            // Arrange
            var client = new TestRemoteUpdateClient
            {
                CheckResult = new RemoteUpdateStatus { State = RemoteUpdateJobState.UpdateAvailable },
                StartResult = new RemoteUpdateStatus { State = RemoteUpdateJobState.Downloading },
            };

            client.StatusResults.Enqueue(new RemoteUpdateStatus { State = RemoteUpdateJobState.Completed });

            var viewModel = new RemoteUpdateWindowViewModel(
                new[] { CreateTarget("poll") },
                new TestRemoteUpdateClientFactory(client),
                CancellationToken.None);

            // Act
            await viewModel.InitializeAsync();
            await viewModel.StartCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(1, client.StatusCount);

            Assert.IsTrue(viewModel.IsCompleted);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates one remote-update target.
        /// </summary>
        /// <param name="id">The target identifier.</param>
        /// <returns>The created target.</returns>
        private static RemoteUpdateTarget CreateTarget(string id)
        {
            return new RemoteUpdateTarget(
                id,
                id,
                new HardwareMonitorConnectionOptions { Host = id, Port = 1234 });
        }

        #endregion
    }
}
