// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Contains import file paths and the remaining command-line arguments.
    /// </summary>
    public sealed class HardwareMonitorLaunchOptions
    {
        #region Constants

        /// <summary>
        /// Identifies the hardware-data JSON import argument.
        /// </summary>
        public const string HardwareDataArgument = "--hardware-data";

        /// <summary>
        /// Identifies the sensor-history SQLite import argument.
        /// </summary>
        public const string SensorHistoryArgument = "--sensor-history";

        #endregion

        #region Constructor

        /// <summary>
        /// Initializes a new hardware monitor launch options instance.
        /// </summary>
        /// <param name="hardwareDataFilePaths">The hardware-data JSON file paths.</param>
        /// <param name="sensorHistoryFilePaths">The sensor-history SQLite database paths.</param>
        /// <param name="frameworkArguments">The remaining command-line arguments.</param>
        HardwareMonitorLaunchOptions(
            IReadOnlyList<string> hardwareDataFilePaths,
            IReadOnlyList<string> sensorHistoryFilePaths,
            IReadOnlyList<string> frameworkArguments)
        {
            HardwareDataFilePaths  = hardwareDataFilePaths;
            SensorHistoryFilePaths = sensorHistoryFilePaths;
            FrameworkArguments     = frameworkArguments;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets launch options containing empty file-path and argument lists.
        /// </summary>
        public static HardwareMonitorLaunchOptions Empty { get; } =
            new(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

        /// <summary>
        /// Gets the hardware-data JSON file paths.
        /// </summary>
        public IReadOnlyList<string> HardwareDataFilePaths { get; }

        /// <summary>
        /// Gets the sensor-history SQLite database paths.
        /// </summary>
        public IReadOnlyList<string> SensorHistoryFilePaths { get; }

        /// <summary>
        /// Gets the command-line arguments not consumed as import options.
        /// </summary>
        public IReadOnlyList<string> FrameworkArguments { get; }

        /// <summary>
        /// Gets whether either import file-path list contains entries.
        /// </summary>
        public bool IsOfflineImport => HardwareDataFilePaths.Count > 0 || SensorHistoryFilePaths.Count > 0;

        #endregion

        #region Public

        /// <summary>
        /// Parses import file paths and collects the remaining command-line arguments.
        /// </summary>
        /// <param name="args">The command-line arguments to parse.</param>
        /// <returns>The parsed launch options.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when an import argument is not followed by a file path.
        /// </exception>
        public static HardwareMonitorLaunchOptions Parse(IReadOnlyList<string> args)
        {
            ArgumentNullException.ThrowIfNull(args);

            var hardwareDataFilePaths  = new List<string>();
            var sensorHistoryFilePaths = new List<string>();
            var frameworkArguments     = new List<string>();

            for (int index = 0; index < args.Count; ++index)
            {
                var argument = args[index];

                var isHardwareData  = string.Equals(argument, HardwareDataArgument , StringComparison.Ordinal);
                var isSensorHistory = string.Equals(argument, SensorHistoryArgument, StringComparison.Ordinal);

                if (!isHardwareData && !isSensorHistory)
                {
                    frameworkArguments.Add(argument);

                    continue;
                }

                if (++index >= args.Count || string.IsNullOrWhiteSpace(args[index])
                 || string.Equals(args[index], HardwareDataArgument , StringComparison.Ordinal)
                 || string.Equals(args[index], SensorHistoryArgument, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"{argument} requires a {(isHardwareData ? "JSON" : "SQLite")} file path.",
                        nameof(args));
                }

                var path = Path.GetFullPath(args[index]);

                if (isHardwareData)
                {
                    hardwareDataFilePaths.Add(path);
                }
                else
                {
                    sensorHistoryFilePaths.Add(path);
                }
            }

            return new HardwareMonitorLaunchOptions(
                hardwareDataFilePaths,
                sensorHistoryFilePaths,
                frameworkArguments);
        }

        #endregion
    }
}
