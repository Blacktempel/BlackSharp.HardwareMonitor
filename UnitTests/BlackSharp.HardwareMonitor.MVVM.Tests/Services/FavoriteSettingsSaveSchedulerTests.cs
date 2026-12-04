// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies deferred and final favorite settings saves.
    /// </summary>
    [TestClass]
    public sealed class FavoriteSettingsSaveSchedulerTests
    {
        #region Public

        /// <summary>
        /// Verifies that only the most recently scheduled save runs.
        /// </summary>
        [TestMethod]
        public async Task LatestFavoriteEditReplacesPendingSave()
        {
            // Arrange
            int saveCount = 0;

            var firstDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var delays = new Queue<Task>(new[] { firstDelay.Task, secondDelay.Task });
            using var scheduler = new FavoriteSettingsSaveScheduler(_ => delays.Dequeue());

            scheduler.SaveRequested += (_, _) => ++saveCount;

            // Act
            var firstSave = scheduler.ScheduleAsync();
            var secondSave = scheduler.ScheduleAsync();

            firstDelay.SetResult();
            await firstSave;

            // Assert
            Assert.AreEqual(0, saveCount);

            // Act
            secondDelay.SetResult();
            await secondSave;

            // Assert
            Assert.AreEqual(1, saveCount);
        }

        /// <summary>
        /// Verifies that disposal and subsequent save requests invoke the save callback only once in total.
        /// </summary>
        [TestMethod]
        public async Task DisposeFlushesPendingSaveOnce()
        {
            // Arrange
            int saveCount = 0;

            var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var scheduler = new FavoriteSettingsSaveScheduler(_ => delay.Task);

            scheduler.SaveRequested += (_, _) => ++saveCount;

            // Act
            var pendingSave = scheduler.ScheduleAsync();
            scheduler.Dispose();

            delay.SetResult();
            await pendingSave;

            scheduler.Flush();
            await scheduler.ScheduleAsync();

            // Assert
            Assert.AreEqual(1, saveCount);
        }

        #endregion
    }
}
