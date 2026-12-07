// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Services;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies tray ownership with test-specific mutex names.
    /// </summary>
    /// <remarks>
    /// These tests share the single-process tray ownership flag.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
    public sealed class HardwareMonitorTrayInstanceLeaseTests
    {
        #region Public

        /// <summary>
        /// Verifies a held lease is not reentrant and disposal makes the session available exactly once.
        /// </summary>
        [TestMethod]
        public void ProcessRejectsRecursiveAcquisitionUntilLeaseIsReleased()
        {
            // Arrange
            var name = "MOSAIC-Tray-Test-" + Guid.NewGuid().ToString("N");
            using var first = HardwareMonitorTrayInstanceLease.TryAcquire(name);
            Assert.IsNotNull(first);

            // Act
            using var duplicate = HardwareMonitorTrayInstanceLease.TryAcquire(name);

            // Assert
            Assert.IsNull(duplicate);

            // Act
            first.Dispose();
            using var replacement = HardwareMonitorTrayInstanceLease.TryAcquire(name);
            first.Dispose();
            using var duringReplacement = HardwareMonitorTrayInstanceLease.TryAcquire(name);

            // Assert
            Assert.IsNotNull(replacement);
            Assert.IsNull(duringReplacement);
        }

        /// <summary>
        /// Checks that a held tray lease blocks acquisition until the owner releases or abandons it.
        /// </summary>
        /// <param name="abandon">Whether the competing thread abandons the acquired mutex.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void CanAcquireAfterAnotherThreadReleasesOrAbandonsTheMutex(bool abandon)
        {
            // Arrange
            var name                = "MOSAIC-Tray-Test-" + Guid.NewGuid().ToString("N");
            using var retainedMutex = new Mutex(false, name);

            var ownerReady     = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var allowOwnerExit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var timeout       = TimeSpan.FromSeconds(30);
            Exception failure = null;

            var worker = new Thread(() =>
            {
                try
                {
                    using var ownerMutex = new Mutex(false, name);

                    bool acquired = ownerMutex.WaitOne(0);
                    ownerReady.SetResult(acquired);

                    allowOwnerExit.Task.GetAwaiter().GetResult();

                    if (acquired && !abandon)
                    {
                        ownerMutex.ReleaseMutex();
                    }
                }
                catch (Exception exception)
                {
                    failure = exception;
                    ownerReady.TrySetException(exception);
                }
            }) { IsBackground = true };

            worker.Start();

            try
            {
                Assert.IsTrue(ownerReady.Task.WaitAsync(timeout).GetAwaiter().GetResult());

                // Act
                using var duringContention = HardwareMonitorTrayInstanceLease.TryAcquire(name);

                // Assert
                Assert.IsNull(duringContention);
            }
            finally
            {
                allowOwnerExit.TrySetResult();
                Assert.IsTrue(worker.Join(timeout));
            }

            // Act
            using var recovered = abandon
                ? WaitForAbandonedLease(name, timeout)
                : HardwareMonitorTrayInstanceLease.TryAcquire(name);

            // Assert
            Assert.IsNull(failure);
            Assert.IsNotNull(recovered);
        }

        #endregion

        #region Private

        /// <summary>
        /// Tries to acquire the tray lease until acquisition succeeds or the timeout expires.
        /// </summary>
        /// <param name="name">The name of the tray mutex.</param>
        /// <param name="timeout">The maximum time to wait for the lease.</param>
        /// <returns>The acquired lease, or <see langword="null"/> when the timeout expires.</returns>
        private static HardwareMonitorTrayInstanceLease WaitForAbandonedLease(string name, TimeSpan timeout)
        {
            HardwareMonitorTrayInstanceLease lease = null;

            // Linux can signal Thread.Join before the kernel marks the mutex owner as terminated.
            SpinWait.SpinUntil(() =>
            {
                lease = HardwareMonitorTrayInstanceLease.TryAcquire(name);

                return lease != null;
            }, timeout);

            return lease;
        }

        #endregion
    }
}
