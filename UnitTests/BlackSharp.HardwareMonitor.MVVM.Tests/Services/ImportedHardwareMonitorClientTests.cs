// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies the immutable client used for imported hardware-data files.
    /// </summary>
    [TestClass]
    public sealed class ImportedHardwareMonitorClientTests
    {
        #region Public

        /// <summary>
        /// Verifies immutable metadata and snapshot operations.
        /// </summary>
        [TestMethod]
        public async Task ReadOperationsExposeImportedSnapshot()
        {
            // Arrange
            var snapshot = new HardwareMonitorSnapshot { SnapshotRevision = 42 };

            // Act
            using var client = new ImportedHardwareMonitorClient(snapshot, null);

            // Assert
            Assert.AreSame(snapshot, client.CurrentSnapshot);
            Assert.AreSame(snapshot, await client.DiscoverHardwareAsync(CancellationToken.None));
            Assert.AreSame(snapshot, await client.RefreshHardwareAsync(CancellationToken.None));

            Assert.AreEqual(string.Empty, client.ServiceOperatingSystem);
            Assert.AreEqual(string.Empty, client.ConnectionOptions.Host);

            Assert.IsNotNull(client.HardwareOptions);

            Assert.IsTrue(client.IncludeHiddenSensors);

            Assert.AreEqual(TimeSpan.Zero, client.UpdateInterval);

            Assert.IsNull(client.RediscoveryInterval);

            Assert.AreEqual(HardwareMonitorAccessRole.None               , client.AccessRole           );
            Assert.AreEqual(HardwareMonitorPermissions.ReadMonitoringData, client.Permissions          );
            Assert.AreEqual(TimeSpan.Zero                                , client.ServiceUpdateInterval);

            Assert.IsFalse((await client.TrySetAutomaticFanControlAsync("hardware", "control", CancellationToken.None)).IsSuccess);
            Assert.IsFalse((await client.TrySetManualFanDutyPercentAsync("hardware", "control", 50, CancellationToken.None)).IsSuccess);
        }

        /// <summary>
        /// Verifies every mutation and unavailable report operation remains read-only.
        /// </summary>
        [TestMethod]
        public async Task MutatingOperationsAreRejected()
        {
            // Arrange
            using var client = new ImportedHardwareMonitorClient(HardwareMonitorSnapshot.Empty, "Linux");

            // Act and assert
            Assert.ThrowsExactly<NotSupportedException>(() => client.HardwareOptions = new HardwareMonitorHardwareOptions());
            Assert.ThrowsExactly<NotSupportedException>(() => client.IncludeHiddenSensors = false);
            Assert.ThrowsExactly<NotSupportedException>(() => client.UpdateInterval = TimeSpan.FromSeconds(1));
            Assert.ThrowsExactly<NotSupportedException>(() => client.RediscoveryInterval = TimeSpan.FromSeconds(1));
            Assert.ThrowsExactly<NotSupportedException>(() => client.ApplyConnectionOptions(new HardwareMonitorConnectionOptions()));

            await Assert.ThrowsExactlyAsync<NotSupportedException>(() =>
                client.GetHardwareReportAsync(HardwareMonitorReportKind.Extended, CancellationToken.None));
        }

        /// <summary>
        /// Verifies constructor and cancellation guards.
        /// </summary>
        [TestMethod]
        public async Task OperationsValidateSnapshotAndCancellation()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() => new ImportedHardwareMonitorClient(null, string.Empty));

            using var client = new ImportedHardwareMonitorClient(HardwareMonitorSnapshot.Empty, string.Empty);

            using var cancellation = new CancellationTokenSource();

            cancellation.Cancel();

            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => client.DiscoverHardwareAsync(cancellation.Token));
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => client.RefreshHardwareAsync(cancellation.Token));
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
                client.GetHardwareReportAsync(HardwareMonitorReportKind.Extended, cancellation.Token));
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
                client.TrySetAutomaticFanControlAsync(string.Empty, string.Empty, cancellation.Token));
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
                client.TrySetManualFanDutyPercentAsync(string.Empty, string.Empty, 0, cancellation.Token));
        }

        #endregion
    }
}
