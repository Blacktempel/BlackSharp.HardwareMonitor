// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Network;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Contains the non-secret service location supplied to the desktop tray companion.
    /// </summary>
    internal sealed class HardwareMonitorTrayLaunchOptions
    {
        #region Constructor

        /// <summary>
        /// Initializes the connection information for a single service instance.
        /// </summary>
        /// <param name="configurationPath">The service configuration file path.</param>
        /// <param name="port">The service's TCP port.</param>
        /// <param name="useTLS">Whether the local endpoint requires TLS.</param>
        private HardwareMonitorTrayLaunchOptions(string configurationPath, int port, bool useTLS)
        {
            ConfigurationPath = configurationPath;
            Port              = port;
            UseTLS            = useTLS;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the absolute service configuration file path.
        /// </summary>
        public string ConfigurationPath { get; }

        /// <summary>
        /// Gets the TCP port on which the local service can be reached.
        /// </summary>
        public int Port { get; }

        /// <summary>
        /// Gets whether the local endpoint requires TLS.
        /// </summary>
        public bool UseTLS { get; }

        #endregion

        #region Public

        /// <summary>
        /// Parses the arguments supplied by the service launcher.
        /// </summary>
        /// <param name="args">The command-line arguments.</param>
        /// <returns>The validated tray launch options.</returns>
        public static HardwareMonitorTrayLaunchOptions Parse(IReadOnlyList<string> args)
        {
            ArgumentNullException.ThrowIfNull(args);

            string configurationPath = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(
                HardwareMonitorStoragePaths.GetConfigurationDirectory());

            int  port   = HardwareMonitorProtocolDefaults.Port;
            bool useTLS = false;

            // Check for the expected arguments.
            for (int index = 0; index < args.Count; ++index)
            {
                if (index + 1 >= args.Count)
                {
                    throw new ArgumentException("A tray argument has no value.", nameof(args));
                }

                switch (args[index])
                {
                    case "--config":
                    {
                        configurationPath = Path.GetFullPath(args[++index]);
                    } break;
                    case "--port" when int.TryParse(args[++index], out var parsedPort) && PortValidation.IsValid(parsedPort):
                    {
                        port = parsedPort;
                    } break;
                    case "--tls" when bool.TryParse(args[++index], out var parsedTLS):
                    {
                        useTLS = parsedTLS;
                    } break;
                    default:
                        throw new ArgumentException("The tray arguments are invalid.", nameof(args));
                }
            }

            return new HardwareMonitorTrayLaunchOptions(configurationPath, port, useTLS);
        }

        #endregion
    }
}
