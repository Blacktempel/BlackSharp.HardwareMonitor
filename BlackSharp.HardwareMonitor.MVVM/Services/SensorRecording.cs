// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Records timestamped sensor readings in CSV and SQLite.
    /// </summary>
    internal sealed class SensorRecording
    {
        #region Constructor

        /// <summary>
        /// Builds the output path, stores the source description and starts the writer task.
        /// </summary>
        /// <param name="parentFolder">The directory in which to create the recording folder.</param>
        /// <param name="sourceName">The connection name, or <see langword="null"/> for an empty name.</param>
        /// <param name="operatingSystem">The source operating system description, or <see langword="null"/> if unknown.</param>
        /// <exception cref="ArgumentNullException"><paramref name="parentFolder"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="parentFolder"/> is empty or is not a valid path.</exception>
        private SensorRecording(string parentFolder, string sourceName, string operatingSystem)
        {
            StartedUtc       = DateTime.UtcNow;
            _parentFolder    = Path.GetFullPath(parentFolder);
            _sourceName      = sourceName;
            _operatingSystem = operatingSystem;

            var timestamp = StartedUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var suffix    = Guid.NewGuid().ToString("N")[..8];

            OutputFolder = Path.Combine(_parentFolder, $"MOSAIC-SensorRecording-{timestamp}-{suffix}");
            Completion   = Task.Run(WriteAsync);
        }

        #endregion

        #region Fields

        /// <summary>
        /// The maximum number of frames in the write queue.
        /// </summary>
        private const int QueueCapacity = 128;

        /// <summary>
        /// The maximum number of frames processed in one SQLite transaction.
        /// </summary>
        private const int MaximumFramesPerTransaction = 16;

        /// <summary>
        /// The CSV file name within the recording folder.
        /// </summary>
        internal const string CsvFileName = "Sensors.csv";

        /// <summary>
        /// The SQLite file name within the recording folder.
        /// </summary>
        internal const string SqliteFileName = "Sensors.sqlite";

        /// <summary>
        /// The absolute path of the parent directory.
        /// </summary>
        private readonly string _parentFolder;

        /// <summary>
        /// The connection name stored in the SQLite metadata.
        /// </summary>
        private readonly string _sourceName;

        /// <summary>
        /// The operating system description stored in the SQLite metadata.
        /// </summary>
        private readonly string _operatingSystem;

        /// <summary>
        /// The completion source for initializing the CSV writer and SQLite schema.
        /// </summary>
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// The queue of timestamped snapshots and disconnection markers awaiting the writer.
        /// </summary>
        private readonly Channel<Frame> _frames = Channel.CreateBounded<Frame>(
            new BoundedChannelOptions(QueueCapacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

        /// <summary>
        /// The latest device models and their sensor descriptors, indexed by hardware ID.
        /// </summary>
        private readonly Dictionary<string, Device> _devices = new(StringComparer.Ordinal);

        /// <summary>
        /// The hardware and sensor ID pairs present in the last accepted frame.
        /// </summary>
        private HashSet<SensorKey> _present = new();

        /// <summary>
        /// The last accepted snapshot, or <see langword="null"/> initially and after a disconnection marker.
        /// </summary>
        private HardwareMonitorSnapshot _lastSnapshot;

        /// <summary>
        /// The UTC timestamp assigned to the last accepted frame.
        /// </summary>
        private DateTime _lastObservationUtc;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the UTC start timestamp.
        /// </summary>
        public DateTime StartedUtc { get; }

        /// <summary>
        /// Gets the absolute destination path of the completed recording folder.
        /// </summary>
        public string OutputFolder { get; }

        /// <summary>
        /// Gets the writer task. It completes after the output folder is renamed and faults on write errors.
        /// </summary>
        public Task Completion { get; }

        #endregion

        #region Internal

        /// <summary>
        /// Starts the writer and awaits initialization of the CSV and SQLite files.
        /// </summary>
        /// <param name="parentFolder">An existing directory in which to create the recording folder.</param>
        /// <param name="sourceName">The connection name, or <see langword="null"/> for an empty name.</param>
        /// <param name="operatingSystem">The source operating system description, or <see langword="null"/> if unknown.</param>
        /// <returns>The recording with its CSV writer and SQLite schema initialized.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="parentFolder"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="parentFolder"/> is empty or is not a valid path.</exception>
        /// <exception cref="DirectoryNotFoundException">The selected parent directory is unavailable.</exception>
        /// <exception cref="UnauthorizedAccessException">The recording folder or CSV file cannot be created due to permissions.</exception>
        /// <exception cref="IOException">Creating the folder or opening the CSV file fails.</exception>
        /// <exception cref="SqliteException">Opening the SQLite database or creating its schema fails.</exception>
        internal static async Task<SensorRecording> StartAsync(string parentFolder, string sourceName, string operatingSystem)
        {
            var recording = new SensorRecording(parentFolder, sourceName, operatingSystem);

            try
            {
                await recording._ready.Task.ConfigureAwait(false);
                return recording;
            }
            catch
            {
                await recording.Completion.ConfigureAwait(false);
                throw;
            }
        }

        /// <summary>
        /// Queues a snapshot or disconnection marker with the current UTC timestamp.
        /// </summary>
        /// <param name="snapshot">The snapshot to record, or <see langword="null"/> to mark a disconnection.</param>
        /// <remarks>Completes the queue with an I/O error if it is open and has reached capacity.</remarks>
        internal void Capture(HardwareMonitorSnapshot snapshot)
        {
            if (!_frames.Writer.TryWrite(new Frame(snapshot, DateTime.UtcNow)))
            {
                _frames.Writer.TryComplete(new IOException("The sensor recording could not keep up with incoming snapshots."));
            }
        }

        /// <summary>
        /// Completes the recording queue.
        /// </summary>
        /// <returns>The writer task, which drains the queue and finalizes both files or faults on failure.</returns>
        internal Task StopAsync()
        {
            _frames.Writer.TryComplete();
            return Completion;
        }

        #endregion

        #region Private

        /// <summary>
        /// Writes queued frames and SQLite metadata, then renames the partial folder to <see cref="OutputFolder"/>.
        /// </summary>
        /// <returns>A task that completes after the folder is renamed.</returns>
        private async Task WriteAsync()
        {
            var workingFolder = OutputFolder + ".partial";

            try
            {
                if (!Directory.Exists(_parentFolder))
                {
                    throw new DirectoryNotFoundException(_parentFolder);
                }

                Directory.CreateDirectory(workingFolder);

                using (var stream = new FileStream(Path.Combine(workingFolder, CsvFileName), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                using (var csv    = new StreamWriter(stream, new UTF8Encoding(true)) { NewLine = "\r\n" })
                using (var database = new SqliteConnection(new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(workingFolder, SqliteFileName),
                    Mode       = SqliteOpenMode.ReadWriteCreate,
                    Pooling    = false,
                }.ToString()))
                {
                    database.Open();
                    SqliteSensorHistoryStore.CreateSchema(database);

                    csv.WriteLine("timestamp_utc,hardware_id,hardware_name,sensor_id,sensor_name,unit,value");
                    _ready.TrySetResult();

                    using var insert = CreateInsertCommand(database);

                    // Drain each available batch of frames in one SQLite transaction.
                    while (await _frames.Reader.WaitToReadAsync().ConfigureAwait(false))
                    {
                        using var transaction = database.BeginTransaction();
                        insert.Transaction = transaction;

                        // Process up to the transaction limit from the currently queued frames.
                        for (int count = 0; count < MaximumFramesPerTransaction && _frames.Reader.TryRead(out var frame); ++count)
                        {
                            WriteFrame(frame, csv, insert);
                        }

                        transaction.Commit();
                    }

                    WriteMetadata(database);
                }

                Directory.Move(workingFolder, OutputFolder);
            }
            catch (Exception exception)
            {
                _frames.Writer.TryComplete(exception);

                _ready.TrySetException(exception);
                throw;
            }
        }

        /// <summary>
        /// Creates a command that inserts a reading into the SQLite sample table.
        /// </summary>
        /// <param name="database">The open history database.</param>
        /// <returns>The insert command with parameters for both IDs, the timestamp in ticks and the value.</returns>
        private static SqliteCommand CreateInsertCommand(SqliteConnection database)
        {
            var command = database.CreateCommand();

            command.CommandText = """
                INSERT INTO sensor_samples (hardware_id, sensor_id, observed_ticks, value)
                VALUES ($hardware, $sensor, $ticks, $value);
                """;

            command.Parameters.Add("$hardware", SqliteType.Text   );
            command.Parameters.Add("$sensor"  , SqliteType.Text   );
            command.Parameters.Add("$ticks"   , SqliteType.Integer);
            command.Parameters.Add("$value"   , SqliteType.Real   );

            return command;
        }

        /// <summary>
        /// Writes the frame's readings and records gaps for sensors that are no longer present.
        /// </summary>
        /// <param name="frame">A timestamped snapshot or disconnection marker.</param>
        /// <param name="csv">The CSV writer.</param>
        /// <param name="insert">The SQLite insert command.</param>
        private void WriteFrame(Frame frame, StreamWriter csv, SqliteCommand insert)
        {
            var snapshot = frame.Snapshot;

            // Deduplicate snapshots by instance or by revision and source timestamp.
            if (ReferenceEquals(snapshot, _lastSnapshot)
             || (snapshot != null && _lastSnapshot != null
              && snapshot.SnapshotRevision == _lastSnapshot.SnapshotRevision
              && snapshot.TimestampUtc     == _lastSnapshot.TimestampUtc))
            {
                return;
            }

            // Keep timestamps increasing when the clock repeats a tick or moves backward.
            _lastSnapshot       = snapshot;
            _lastObservationUtc = frame.TimestampUtc > _lastObservationUtc
                ? frame.TimestampUtc
                : _lastObservationUtc.AddTicks(1);

            var present = new HashSet<SensorKey>();

            // Write readings for each root device by traversing its subhardware.
            foreach (var hardware in snapshot?.Hardware ?? Array.Empty<HardwareModel>())
            {
                WriteDevice(hardware, null, present, csv, insert);
            }

            // Write a missing reading for each prior sensor ID pair that is absent from this frame.
            foreach (var key in _present)
            {
                if (!present.Contains(key))
                {
                    var device = _devices[key.HardwareID];
                    WriteSample(device.Hardware, device.Sensors[key.SensorID], null, csv, insert);
                }
            }

            _present = present;
        }

        /// <summary>
        /// Updates the device and sensor descriptors and writes the device's readings recursively.
        /// </summary>
        /// <param name="hardware">The device to record.</param>
        /// <param name="parentID">The parent device ID, or <see langword="null"/> for a root device.</param>
        /// <param name="present">The hardware and sensor ID pairs already processed in this frame.</param>
        /// <param name="csv">The CSV writer.</param>
        /// <param name="insert">The SQLite insert command.</param>
        private void WriteDevice(HardwareModel hardware, string parentID, HashSet<SensorKey> present, StreamWriter csv, SqliteCommand insert)
        {
            if (!_devices.TryGetValue(hardware.HardwareID, out var device))
            {
                device = new Device();
                _devices.Add(hardware.HardwareID, device);
            }

            device.Hardware = hardware;
            device.ParentID = parentID;

            // Store the latest descriptor and write one reading per sensor ID on this device.
            foreach (var sensor in hardware.Sensors)
            {
                if (!present.Add(new SensorKey(hardware.HardwareID, sensor.SensorID)))
                {
                    continue;
                }

                device.Sensors[sensor.SensorID] = sensor;

                double? value = !sensor.IsStale && sensor.Value is double current && double.IsFinite(current) ? current : null;
                WriteSample(hardware, sensor, value, csv, insert);
            }

            // Record readings for each child and index it under this device's ID.
            foreach (var child in hardware.SubHardware)
            {
                WriteDevice(child, hardware.HardwareID, present, csv, insert);
            }
        }

        /// <summary>
        /// Writes one timestamped observation to SQLite and CSV.
        /// </summary>
        /// <param name="hardware">The sensor's owning device.</param>
        /// <param name="sensor">The sensor descriptor.</param>
        /// <param name="value">The measured value, or <see langword="null"/> for a SQL NULL and an empty CSV field.</param>
        /// <param name="csv">The CSV writer.</param>
        /// <param name="insert">The SQLite insert command.</param>
        private void WriteSample(HardwareModel hardware, SensorModel sensor, double? value, StreamWriter csv, SqliteCommand insert)
        {
            insert.Parameters["$hardware"].Value = hardware.HardwareID;
            insert.Parameters["$sensor"]  .Value = sensor.SensorID;
            insert.Parameters["$ticks"]   .Value = _lastObservationUtc.Ticks;
            insert.Parameters["$value"]   .Value = value.HasValue ? value.Value : DBNull.Value;
            insert.ExecuteNonQuery();

            csv.Write(_lastObservationUtc.ToString("O", CultureInfo.InvariantCulture));

            WriteCsvField(csv, hardware.HardwareID);
            WriteCsvField(csv, hardware.Name      );
            WriteCsvField(csv, sensor.SensorID    );
            WriteCsvField(csv, sensor.Name        );
            WriteCsvField(csv, sensor.Unit        );

            csv.Write(',');
            csv.WriteLine(value?.ToString("R", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Writes a comma-prefixed, quoted CSV text field and escapes embedded quotes.
        /// </summary>
        /// <param name="csv">The CSV writer.</param>
        /// <param name="value">The field text, or <see langword="null"/> for an empty field.</param>
        private static void WriteCsvField(StreamWriter csv, string value)
        {
            csv.Write(",\"");

            if (!string.IsNullOrEmpty(value))
            {
                var trimmed = value.AsSpan().TrimStart();

                // Prefix potential spreadsheet formulas with an apostrophe.
                if (value[0] is '\t' or '\r' or '\n'
                 || (!trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@'))
                {
                    csv.Write('\'');
                }

                csv.Write(value.Replace("\"", "\"\"", StringComparison.Ordinal));
            }

            csv.Write('"');
        }

        /// <summary>
        /// Writes the source description and recorded hardware hierarchy to the SQLite metadata row.
        /// </summary>
        /// <param name="database">The open history database.</param>
        private void WriteMetadata(SqliteConnection database)
        {
            var byParent = _devices.Values.ToLookup(device => device.ParentID, StringComparer.Ordinal);

            var metadata = new SensorHistoryDatabaseMetadata
            {
                SourceDisplayName     = _sourceName ?? string.Empty,
                SourceOperatingSystem = _operatingSystem ?? string.Empty,
                Snapshot              = new HardwareMonitorSnapshot
                {
                    TimestampUtc = _lastObservationUtc == default ? StartedUtc : _lastObservationUtc,
                    Hardware     = byParent[null].Select(device => CreateDeviceMetadata(device, byParent)).ToArray(),
                },
            };

            using var command = database.CreateCommand();
            command.CommandText = "INSERT INTO sensor_history_metadata (id, document) VALUES (1, $document);";
            command.Parameters.AddWithValue("$document", SensorHistoryDatabaseMetadataSerializer.Serialize(metadata));

            command.ExecuteNonQuery();
        }

        /// <summary>
        /// Creates import metadata for a device and its recorded descendants.
        /// </summary>
        /// <param name="device">The recorded device.</param>
        /// <param name="byParent">The lookup of recorded devices by parent ID.</param>
        /// <returns>The device's identity, sensor descriptors and recorded subhardware.</returns>
        private static HardwareModel CreateDeviceMetadata(Device device, ILookup<string, Device> byParent)
        {
            var hardware = device.Hardware;

            return new HardwareModel
            {
                HardwareID   = hardware.HardwareID,
                Name         = hardware.Name,
                HardwareKind = hardware.HardwareKind,
                Manufacturer = hardware.Manufacturer,
                Model        = hardware.Model,
                Sensors      = device.Sensors.Values.Select(sensor => new SensorModel
                {
                    SensorID   = sensor.SensorID,
                    Name       = sensor.Name,
                    SensorKind = sensor.SensorKind,
                    Unit       = sensor.Unit,
                }).ToArray(),
                SubHardware  = byParent[hardware.HardwareID].Select(child => CreateDeviceMetadata(child, byParent)).ToArray(),
            };
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies a sensor within the recorded hardware.
        /// </summary>
        /// <param name="HardwareID">The owning device ID.</param>
        /// <param name="SensorID">The sensor ID within the device.</param>
        private readonly record struct SensorKey(string HardwareID, string SensorID);

        /// <summary>
        /// Stores a timestamped queue entry.
        /// </summary>
        /// <param name="Snapshot">The snapshot, or <see langword="null"/> for a disconnection marker.</param>
        /// <param name="TimestampUtc">The UTC time at which the entry was queued.</param>
        private sealed record Frame(HardwareMonitorSnapshot Snapshot, DateTime TimestampUtc);

        /// <summary>
        /// Stores the latest device model and the sensors seen on that device.
        /// </summary>
        private sealed class Device
        {
            #region Properties

            /// <summary>
            /// Gets or sets the latest device model.
            /// </summary>
            public HardwareModel Hardware { get; set; }

            /// <summary>
            /// Gets or sets the parent hardware ID, or <see langword="null"/> for a root device.
            /// </summary>
            public string ParentID { get; set; }

            /// <summary>
            /// Gets the latest descriptor of each sensor recorded on the device.
            /// </summary>
            public Dictionary<string, SensorModel> Sensors { get; } = new(StringComparer.Ordinal);

            #endregion
        }

        #endregion
    }
}
