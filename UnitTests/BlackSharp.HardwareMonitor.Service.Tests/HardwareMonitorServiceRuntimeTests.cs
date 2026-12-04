// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Service.Hosting;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies service composition with a simulated listener and an empty monitoring backend.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorServiceRuntimeTests
    {
        #region Public

        /// <summary>
        /// Verifies that the server selects the configured backend and stops it on listener cancellation.
        /// </summary>
        [TestMethod]
        public async Task ServerSessionUsesConfiguredOptionsAndDisposesOnlyItsBackend()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-runtime-");

            try
            {
                using var timeout  = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                using var shutdown = new CancellationTokenSource();
                using var listener = new SimulatedListener();

                var backend = new EmptyBackend();
                var runtime = new HardwareMonitorServiceRuntime("unused", new Logger());
                var options = new HardwareMonitorServiceOptions
                {
                    ConfigurationPath       = Path.Combine(directory.FullName, "service.json"),
                    BackendID               = backend.ID,
                    AllowRemoteConnections  = false,
                };

                // Act
                var session = runtime.RunServerSessionAsync(options, listener, [backend], shutdown.Token);
                try
                {
                    await listener.AcceptStarted.WaitAsync(timeout.Token);
                }
                finally
                {
                    await shutdown.CancelAsync();
                }

                var restart = await session.WaitAsync(timeout.Token);

                // Assert
                Assert.IsFalse(restart);
                Assert.AreSame(options, backend.ReceivedOptions);
                Assert.IsTrue(backend.IsDisposed);
                Assert.IsFalse(listener.IsDisposed);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides no connections and signals that the server reached its accept loop.
        /// </summary>
        private sealed class SimulatedListener : IHardwareMonitorLocalListener
        {
            #region Fields

            /// <summary>
            /// Signals that the accept loop has started.
            /// </summary>
            private readonly TaskCompletionSource _acceptStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

            #endregion

            #region Properties

            /// <summary>
            /// Gets the first accept-loop notification.
            /// </summary>
            internal Task AcceptStarted => _acceptStarted.Task;

            /// <summary>
            /// Gets whether the listener was disposed.
            /// </summary>
            internal bool IsDisposed { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public async Task<Stream> AcceptAsync(CancellationToken cancellationToken)
            {
                _acceptStarted.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

                throw new InvalidOperationException("The simulated listener never returns a connection.");
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                IsDisposed = true;
            }

            #endregion
        }

        /// <summary>
        /// Returns empty snapshots and captures the service options passed to the backend factory.
        /// </summary>
        private sealed class EmptyBackend : IHardwareMonitorBackend, IHardwareMonitorBackendFactory
        {
            #region Properties

            /// <inheritdoc/>
            public string ID => "simulated";

            /// <inheritdoc/>
            public HardwareMonitorSnapshot CurrentSnapshot => HardwareMonitorSnapshot.Empty;

            /// <inheritdoc/>
            public HardwareMonitorHardwareOptions HardwareOptions { get; set; }

            /// <inheritdoc/>
            public bool IncludeHiddenSensors { get; set; }

            /// <inheritdoc/>
            public TimeSpan RediscoveryInterval { get; set; }

            /// <summary>
            /// Gets the options received during composition.
            /// </summary>
            internal HardwareMonitorServiceOptions ReceivedOptions { get; private set; }

            /// <summary>
            /// Gets whether the server disposed the backend.
            /// </summary>
            internal bool IsDisposed { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public IHardwareMonitorBackend Create(HardwareMonitorServiceOptions options)
            {
                ReceivedOptions = options;

                return this;
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(
                IReadOnlyCollection<HardwareKind> hardwareKinds, CancellationToken cancellationToken)
            {
                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportKind reportKind, CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
                string hardwareID, string controlID, CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
                string hardwareID, string controlID, int dutyPercent, CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null)
            {
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                IsDisposed = true;
            }

            #endregion
        }

        #endregion
    }
}
