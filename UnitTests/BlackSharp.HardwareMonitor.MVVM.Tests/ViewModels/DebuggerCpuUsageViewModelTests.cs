// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the CPU usage calculation for consecutive debugger samples.
    /// </summary>
    [TestClass]
    public sealed class DebuggerCpuUsageViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that a sample alone does not produce a CPU usage reading.
        /// </summary>
        [TestMethod]
        public void CalculateUsageRequiresPreviousSample()
        {
            // Arrange
            var current = CreateSample(300, 1200, 8);

            // Act
            var usage = DebuggerCpuUsageViewModel.CalculateUsage(null, current);

            // Assert
            Assert.IsNull(usage);
        }

        /// <summary>
        /// Verifies that CPU time is normalized to the available processor capacity.
        /// Verifies that an idle interval yields zero.
        /// Verifies that usage is capped at one.
        /// </summary>
        /// <param name="currentProcessorTime">The cumulative processor time of the second sample in ticks.</param>
        /// <param name="processorCount">The logical processor count reported by both samples.</param>
        /// <param name="expectedUsage">The expected fraction of processor capacity used.</param>
        [TestMethod]
        [DataRow(300L, 8, 0.125)]
        [DataRow(300L, 1, 1.0)]
        [DataRow(100L, 8, 0.0)]
        [DataRow(500L, 1, 1.0)]
        public void CalculateUsageReturnsFractionOfAvailableProcessorCapacity(
            long   currentProcessorTime,
            int    processorCount,
            double expectedUsage)
        {
            // Arrange
            var previous = CreateSample(100, 1000, processorCount);
            var current  = CreateSample(currentProcessorTime, 1200, processorCount);

            // Act
            var usage = DebuggerCpuUsageViewModel.CalculateUsage(previous, current);

            // Assert
            Assert.IsNotNull(usage);
            Assert.AreEqual(expectedUsage, usage.Value);
        }

        /// <summary>
        /// Verifies that invalid or incompatible sample pairs do not produce a CPU usage reading.
        /// </summary>
        /// <param name="currentProcessorTime">The cumulative processor time of the second sample in ticks.</param>
        /// <param name="currentElapsedTime">The elapsed time of the second sample in ticks.</param>
        /// <param name="previousProcessorCount">The logical processor count reported by the first sample.</param>
        /// <param name="currentProcessorCount">The logical processor count reported by the second sample.</param>
        [TestMethod]
        [DataRow(300L, 1000L,  8,  8)]
        [DataRow(300L,  900L,  8,  8)]
        [DataRow( 99L, 1200L,  8,  8)]
        [DataRow(300L, 1200L,  0,  0)]
        [DataRow(300L, 1200L, -1, -1)]
        [DataRow(300L, 1200L,  8,  4)]
        public void CalculateUsageRejectsInvalidSamplePairs(
            long currentProcessorTime,
            long currentElapsedTime,
            int  previousProcessorCount,
            int  currentProcessorCount)
        {
            // Arrange
            var previous = CreateSample(100, 1000, previousProcessorCount);
            var current  = CreateSample(currentProcessorTime, currentElapsedTime, currentProcessorCount);

            // Act
            var usage = DebuggerCpuUsageViewModel.CalculateUsage(previous, current);

            // Assert
            Assert.IsNull(usage);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a CPU usage sample with the supplied timing values.
        /// </summary>
        /// <param name="processorTime">The cumulative processor time in ticks.</param>
        /// <param name="elapsedTime">The elapsed time in ticks.</param>
        /// <param name="processorCount">The logical processor count.</param>
        /// <returns>The CPU sample with the supplied measurements.</returns>
        private static HardwareMonitorProcessCpuSample CreateSample(long processorTime, long elapsedTime, int processorCount)
        {
            return new HardwareMonitorProcessCpuSample
            {
                TotalProcessorTimeTicks = processorTime,
                ElapsedTimeTicks        = elapsedTime,
                ProcessorCount          = processorCount,
            };
        }

        #endregion
    }
}
