// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies paired CSV and SQLite sensor recording.
    /// </summary>
    [TestClass]
    public sealed class SensorRecordingTests
    {
        #region Public

        /// <summary>
        /// Checks that the SQLite and CSV recordings contain matching readings, including gaps.
        /// The CSV must quote sensor labels and neutralize formula prefixes.
        /// </summary>
        [TestMethod]
        public async Task RecordingFinalizesBothFormatsWithMatchingObservations()
        {
            // Arrange
            var folder = Directory.CreateTempSubdirectory("mosaic-recording-test-");

            try
            {
                // Act
                var recording = await SensorRecording.StartAsync(folder.FullName, "Test system", "Test OS");
                var initial   = CreateSnapshot(1, 12.5, includeChild: true);

                // Submit a normal frame twice, then a stale reading, a disconnect and a fresh reading.
                recording.Capture(initial);
                recording.Capture(initial);
                recording.Capture(CreateSnapshot(2, 12.5, stale: true));
                recording.Capture(null);
                recording.Capture(CreateSnapshot(3, 15.5));

                await recording.StopAsync();

                // Assert
                Assert.HasCount(1, folder.GetDirectories());

                Assert.IsFalse(Directory.Exists(recording.OutputFolder + ".partial"));

                Assert.HasCount(2, Directory.GetFiles(recording.OutputFolder));

                var csv      = await File.ReadAllLinesAsync(Path.Combine(recording.OutputFolder, SensorRecording.CsvFileName));
                var database = SensorHistoryDatabase.Open(Path.Combine(recording.OutputFolder, SensorRecording.SqliteFileName));

                var cpu   = database.Metadata.Snapshot.Hardware.Single();
                var child = cpu.SubHardware.Single();

                Assert.AreEqual("Test system", database.Metadata.SourceDisplayName);
                Assert.AreEqual("Test OS", database.Metadata.SourceOperatingSystem);
                Assert.AreEqual("secondary", child.Sensors.Single().SensorID);

                var maximumSamples = HardwareMonitorProtocolDefaults.MinimumRecordedHistorySamples;

                var cpuSamples   = await database.ReadAsync("cpu"  , "temperature", recording.StartedUtc, database.LatestTimestampUtc, maximumSamples, CancellationToken.None);
                var childSamples = await database.ReadAsync("child", "secondary"  , recording.StartedUtc, database.LatestTimestampUtc, maximumSamples, CancellationToken.None);

                CollectionAssert.AreEqual(new double?[] { 12.5, null, null, 15.5 }, cpuSamples.Select(sample => sample.Value).ToArray());
                CollectionAssert.AreEqual(new double?[] { 7.25, null }, childSamples.Select(sample => sample.Value).ToArray());

                Assert.AreEqual(1 + cpuSamples.Count + childSamples.Count, csv.Length);

                Assert.Contains("\"CPU, \"\"Package\"\"\"", csv[1]);
                Assert.Contains("\"'=Example\""           , csv[2]);

                Assert.AreEqual(cpuSamples[0].TimestampUtc.ToString("O", CultureInfo.InvariantCulture), csv[1].Split(',', 2)[0]);

                Assert.IsTrue(csv[1].EndsWith(",12.5", StringComparison.Ordinal));
                Assert.IsTrue(csv[3].EndsWith(",", StringComparison.Ordinal));
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        /// <summary>
        /// Verifies that startup rejects a missing parent directory and leaves that path absent.
        /// </summary>
        [TestMethod]
        public async Task RecordingRejectsMissingParentFolder()
        {
            // Arrange
            var folder = Directory.CreateTempSubdirectory("mosaic-recording-test-");

            try
            {
                var missingPath = Path.Combine(folder.FullName, "missing");

                // Act
                var task = SensorRecording.StartAsync(missingPath, "Test system", "Test OS");

                // Assert
                await Assert.ThrowsExactlyAsync<DirectoryNotFoundException>(() => task);

                Assert.IsFalse(Directory.Exists(missingPath));
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        /// <summary>
        /// Checks that stopping an empty recording leaves a header-only CSV.
        /// The corresponding SQLite file must open with an empty hardware list.
        /// </summary>
        [TestMethod]
        public async Task RecordingWithNoReadingsStillFinalizesBothFiles()
        {
            // Arrange
            var folder = Directory.CreateTempSubdirectory("mosaic-recording-test-");

            try
            {
                // Act
                var recording = await SensorRecording.StartAsync(folder.FullName, "Empty", string.Empty);
                await recording.StopAsync();

                // Assert
                var csv      = await File.ReadAllLinesAsync(Path.Combine(recording.OutputFolder, SensorRecording.CsvFileName));
                var database = SensorHistoryDatabase.Open(Path.Combine(recording.OutputFolder, SensorRecording.SqliteFileName));

                Assert.HasCount(1, csv);

                Assert.IsEmpty(database.Metadata.Snapshot.Hardware);

                Assert.AreEqual(recording.StartedUtc, database.LatestTimestampUtc);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Builds a snapshot containing a temperature reading and an optional nested sensor.
        /// </summary>
        /// <param name="revision">The snapshot revision.</param>
        /// <param name="value">The temperature reading in degrees Celsius.</param>
        /// <param name="includeChild">Whether the nested sensor is present.</param>
        /// <param name="stale">Whether the temperature reading is stale.</param>
        /// <returns>The test snapshot.</returns>
        private static HardwareMonitorSnapshot CreateSnapshot(long revision, double value, bool includeChild = false, bool stale = false)
        {
            return new HardwareMonitorSnapshot
            {
                SnapshotRevision = revision,
                TimestampUtc     = DateTime.UtcNow,
                Hardware         =
                [
                    new HardwareModel
                    {
                        HardwareID  = "cpu",
                        Name        = "CPU, \"Package\"",
                        Sensors     = [new SensorModel { SensorID = "temperature", Name = "Temperature", Unit = "°C", Value = value, IsStale = stale }],
                        SubHardware = includeChild
                            ? [new HardwareModel
                            {
                                HardwareID = "child",
                                Name       = "Nested device",
                                Sensors    = [new SensorModel { SensorID = "secondary", Name = "=Example", Value = 7.25 }],
                            }]
                            : Array.Empty<HardwareModel>(),
                    },
                ],
            };
        }

        #endregion
    }
}
