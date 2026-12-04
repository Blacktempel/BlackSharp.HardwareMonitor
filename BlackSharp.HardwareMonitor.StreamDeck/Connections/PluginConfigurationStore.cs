// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Network;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Net;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Persists plugin configuration outside Stream Deck action settings.
    /// </summary>
    internal sealed class PluginConfigurationStore
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="PluginConfigurationStore"/> class.
        /// </summary>
        internal PluginConfigurationStore()
            : this(
                Path.Combine(
                    HardwareMonitorConfigurationPaths.GetConfigurationDirectory(),
                    "StreamDeck",
                    "profiles.json"))
        {
        }

        /// <summary>
        /// Initializes a store for a specific configuration file.
        /// </summary>
        /// <param name="configurationPath">The complete configuration file path.</param>
        internal PluginConfigurationStore(string configurationPath)
        {
            if (string.IsNullOrWhiteSpace(configurationPath))
            {
                throw new ArgumentException("A configuration path is required.", nameof(configurationPath));
            }

            _configurationPath = Path.GetFullPath(configurationPath);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Synchronizes configuration file reads and atomic replacements.
        /// </summary>
        readonly object _synchronizationRoot = new();

        /// <summary>
        /// Stores the per-user profile configuration path.
        /// </summary>
        readonly string _configurationPath;

        /// <summary>
        /// Defines the stable persisted JSON representation.
        /// </summary>
        readonly JsonSerializerOptions _serializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented        = true,
        };

        #endregion

        #region Internal

        /// <summary>
        /// Loads and normalizes the current configuration.
        /// </summary>
        /// <returns>The normalized configuration.</returns>
        internal PluginConfiguration Load()
        {
            lock (_synchronizationRoot)
            {
                PluginConfiguration configuration = null;

                try
                {
                    if (File.Exists(_configurationPath))
                    {
                        configuration = JsonSerializer.Deserialize<PluginConfiguration>(
                            File.ReadAllText(_configurationPath),
                            _serializerOptions);
                    }
                }
                catch (JsonException)
                {
                }
                catch (IOException)
                {
                }

                configuration ??= new PluginConfiguration();

                Normalize(configuration);

                return configuration;
            }
        }

        /// <summary>
        /// Saves a normalized configuration atomically.
        /// </summary>
        /// <param name="configuration">The configuration to save.</param>
        internal void Save(PluginConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);

            lock (_synchronizationRoot)
            {
                Normalize(configuration);

                var directory = Path.GetDirectoryName(_configurationPath);
                Directory.CreateDirectory(directory!);

                var temporaryPath = _configurationPath + ".tmp";

                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(configuration, _serializerOptions));
                File.Move(temporaryPath, _configurationPath, true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Adds required defaults and removes invalid persisted entries.
        /// </summary>
        /// <param name="configuration">The configuration to normalize.</param>
        private static void Normalize(PluginConfiguration configuration)
        {
            configuration.Version  = StreamDeckPluginConstants.ConfigurationVersion;
            configuration.Language = string.IsNullOrWhiteSpace(configuration.Language)
                ? "auto"
                : configuration.Language.Trim();

            configuration.Profiles ??= new List<ConnectionProfile>();

            configuration.Profiles.RemoveAll(profile =>
                profile == null
             || string.IsNullOrWhiteSpace(profile.ID)
             || !PortValidation.IsValid(profile.Port));

            var local = configuration.Profiles.FirstOrDefault(profile => profile.IsLocal);

            if (local == null)
            {
                configuration.Profiles.Insert(0, CreateLocalProfile());
            }
            else
            {
                local.ID                               = StreamDeckPluginConstants.LocalProfileID;
                local.Name                             = StreamDeckPluginConstants.LocalProfileName;
                local.Host                             = IPAddress.Loopback.ToString();
                local.Port                             = 48731;
                local.UseTLS                           = false;
                local.AllowUntrustedServerCertificate  = false;
                local.ProtectedAuthenticationToken     = string.Empty;
            }

            foreach (var profile in configuration.Profiles)
            {
                profile.ID   = profile.ID.Trim();
                profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? profile.Host : profile.Name.Trim();
                profile.Host = string.IsNullOrWhiteSpace(profile.Host) ? IPAddress.Loopback.ToString() : profile.Host.Trim();
            }
        }

        /// <summary>
        /// Creates the built-in local connection profile.
        /// </summary>
        /// <returns>The local connection profile.</returns>
        private static ConnectionProfile CreateLocalProfile()
        {
            return new ConnectionProfile
            {
                ID      = StreamDeckPluginConstants.LocalProfileID,
                Name    = StreamDeckPluginConstants.LocalProfileName,
                Host    = IPAddress.Loopback.ToString(),
                Port    = 48731,
                IsLocal = true,
            };
        }

        #endregion
    }
}
