// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests
{
    /// <summary>
    /// Provides deterministic remote-update responses for view-model tests.
    /// </summary>
    internal sealed class TestRemoteUpdateClient : IRemoteUpdateClient
    {
        #region Properties

        /// <summary>
        /// Gets or sets the check response.
        /// </summary>
        public RemoteUpdateStatus CheckResult { get; set; } = new();

        /// <summary>
        /// Gets or sets the exception raised by check.
        /// </summary>
        public Exception CheckException { get; set; }

        /// <summary>
        /// Gets or sets the start response.
        /// </summary>
        public RemoteUpdateStatus StartResult { get; set; } = new();

        /// <summary>
        /// Gets or sets the exception raised by start.
        /// </summary>
        public Exception StartException { get; set; }

        /// <summary>
        /// Gets queued status responses returned by polling.
        /// </summary>
        public Queue<RemoteUpdateStatus> StatusResults { get; } = new();

        /// <summary>
        /// Gets or sets the last cancellation timeout supplied to start.
        /// </summary>
        public int LastUserCancellationTimeoutSeconds { get; private set; }

        /// <summary>
        /// Gets the number of check calls.
        /// </summary>
        public int CheckCount { get; private set; }

        /// <summary>
        /// Gets the number of start calls.
        /// </summary>
        public int StartCount { get; private set; }

        /// <summary>
        /// Gets the number of status calls.
        /// </summary>
        public int StatusCount { get; private set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> CheckAsync(bool repair, CancellationToken cancellationToken)
        {
            ++CheckCount;

            cancellationToken.ThrowIfCancellationRequested();

            if (CheckException != null)
            {
                throw CheckException;
            }

            return Task.FromResult(CheckResult);
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> GetStatusAsync(CancellationToken cancellationToken)
        {
            ++StatusCount;

            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                StatusResults.Count > 0
                    ? StatusResults.Dequeue()
                    : new RemoteUpdateStatus { State = RemoteUpdateJobState.Completed });
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> StartAsync(
            string clientRequestID,
            bool repair,
            CancellationToken cancellationToken,
            int userCancellationTimeoutSeconds = 30)
        {
            ++StartCount;

            LastUserCancellationTimeoutSeconds = userCancellationTimeoutSeconds;

            cancellationToken.ThrowIfCancellationRequested();

            if (StartException != null)
            {
                throw StartException;
            }

            return Task.FromResult(StartResult);
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> CancelAsync(string jobID, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new RemoteUpdateStatus { State = RemoteUpdateJobState.Canceled });
        }

        #endregion
    }
}
