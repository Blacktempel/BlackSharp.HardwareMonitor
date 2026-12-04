// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Coalesces favorite setting writes and flushes edits on disposal.
    /// </summary>
    internal sealed class FavoriteSettingsSaveScheduler : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes the scheduler with an optional delay function.
        /// </summary>
        /// <param name="delayAsync">The delay function, or <see langword="null"/> for the default 500 ms delay.</param>
        public FavoriteSettingsSaveScheduler(Func<CancellationToken, Task> delayAsync = null)
        {
            _delayAsync = delayAsync ?? (token => Task.Delay(s_saveDelay, token));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the duration used to coalesce favorite edits.
        /// </summary>
        private static readonly TimeSpan s_saveDelay = TimeSpan.FromMilliseconds(500);

        /// <summary>
        /// Contains the cancellable delay function for a save request.
        /// </summary>
        private readonly Func<CancellationToken, Task> _delayAsync;

        /// <summary>
        /// Serializes save actions and transitions of the pending request.
        /// </summary>
        private readonly Lock _saveLock = new();

        /// <summary>
        /// Contains the cancellation source for the pending delay.
        /// </summary>
        private CancellationTokenSource _pendingSave;

        /// <summary>
        /// Indicates that the scheduler is disposed.
        /// </summary>
        private bool _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Replaces a pending save delay with a new delay for the current request.
        /// </summary>
        /// <returns>A task representing the request, or a completed task if the scheduler is disposed.</returns>
        public Task ScheduleAsync()
        {
            lock (_saveLock)
            {
                if (_disposed)
                {
                    return Task.CompletedTask;
                }

                CancelPendingSave();
                _pendingSave = new CancellationTokenSource();

                return SaveAfterDelayAsync(_pendingSave.Token);
            }
        }

        /// <summary>
        /// Cancels the pending delay and requests a save on an active scheduler.
        /// </summary>
        public void Flush()
        {
            lock (_saveLock)
            {
                if (_disposed)
                {
                    return;
                }

                CancelPendingSave();
                SaveRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Marks the scheduler disposed, cancels the pending delay and requests a save once.
        /// </summary>
        public void Dispose()
        {
            lock (_saveLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                CancelPendingSave();
                SaveRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Cancels and releases the token source for the pending save.
        /// </summary>
        private void CancelPendingSave()
        {
            if (_pendingSave is { } pendingSave)
            {
                _pendingSave = null;
                pendingSave.Cancel();
                pendingSave.Dispose();
            }
        }

        /// <summary>
        /// Waits for the save delay and requests a save for a current request on an active scheduler.
        /// </summary>
        /// <param name="cancellationToken">The token for this save request.</param>
        /// <returns>A task representing the delayed save request.</returns>
        private async Task SaveAfterDelayAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _delayAsync(cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            lock (_saveLock)
            {
                if (_disposed || cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                _pendingSave?.Dispose();
                _pendingSave = null;

                SaveRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        #endregion

        #region Events

        /// <summary>
        /// Requests persistence of the current favorites.
        /// </summary>
        public event EventHandler SaveRequested;

        #endregion
    }
}
