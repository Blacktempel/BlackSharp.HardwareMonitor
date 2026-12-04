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
            var name                  = "MOSAIC-Tray-Test-" + Guid.NewGuid().ToString("N");
            using var competingMutex  = new Mutex(false, name);
            using var ownerReady      = new ManualResetEventSlim();
            using var allowOwnerExit  = new ManualResetEventSlim();
            var timeout               = TimeSpan.FromSeconds(30);
            bool acquired             = false;
            Exception failure         = null;

            var worker = new Thread(() =>
            {
                try
                {
                    acquired = competingMutex.WaitOne(0);
                    ownerReady.Set();

                    allowOwnerExit.Wait();

                    if (acquired && !abandon)
                    {
                        competingMutex.ReleaseMutex();
                    }
                }
                catch (Exception exception)
                {
                    failure = exception;
                    ownerReady.Set();
                }
            }) { IsBackground = true };

            worker.Start();

            try
            {
                Assert.IsTrue(ownerReady.Wait(timeout));
                Assert.IsNull(failure);
                Assert.IsTrue(acquired);

                // Act
                using var duringContention = HardwareMonitorTrayInstanceLease.TryAcquire(name);

                // Assert
                Assert.IsNull(duringContention);
            }
            finally
            {
                allowOwnerExit.Set();
                Assert.IsTrue(worker.Join(timeout));
            }

            // Act
            using var recovered = HardwareMonitorTrayInstanceLease.TryAcquire(name);

            // Assert
            Assert.IsNull(failure);
            Assert.IsNotNull(recovered);
        }

        #endregion
    }
}
