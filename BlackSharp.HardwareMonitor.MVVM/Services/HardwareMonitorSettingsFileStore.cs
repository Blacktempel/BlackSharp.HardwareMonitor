// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Provides the hardware monitor settings file store implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorSettingsFileStore : IHardwareMonitorSettingsStore
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorSettingsFileStore"/> class.
        /// </summary>
        /// <param name="settingsPath">The settings path used by the operation.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="settingsPath"/> is invalid.</exception>
        public HardwareMonitorSettingsFileStore(string settingsPath)
        {
            _settingsPath = string.IsNullOrWhiteSpace(settingsPath)
                ? throw new ArgumentException("Settings path is required.", nameof(settingsPath))
                : settingsPath;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the shared json serializer options state used across component instances.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonSerializerOptions = CreateJsonSerializerOptions();

        /// <summary>
        /// Limits retries when another process briefly holds the settings file during replacement.
        /// </summary>
        private const int WriteAttemptCount           = 3;

        /// <summary>
        /// Spaces out attempts to replace a settings file held by a transient reader.
        /// </summary>
        private const int WriteRetryDelayMilliseconds = 40;

        /// <summary>
        /// Stores the settings path state associated with this instance.
        /// </summary>
        private readonly string _settingsPath;

        #endregion

        #region Public

        /// <summary>
        /// Reads existing settings.
        /// </summary>
        /// <returns>The persisted settings, or <see langword="null"/> when none can be read.</returns>
        public HardwareMonitorSettings TryLoad()
        {
            return Load();
        }

        /// <summary>
        /// Loads or create.
        /// </summary>
        /// <returns>The value produced by load or create.</returns>
        public HardwareMonitorSettings LoadOrCreate()
        {
            var settings = Load();

            if (settings == null)
            {
                // Materialize defaults immediately so later processes observe the same normalized settings.
                settings = new HardwareMonitorSettings();

                Save(settings);
            }
            // Normalize the settings to ensure they are valid and up-to-date with the current model.
            // If normalization makes changes, save the updated settings.
            if (Normalize(settings))
            {
                Save(settings);
            }

            return settings;
        }

        /// <inheritdoc/>
        public void Save(HardwareMonitorSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            var directory = Path.GetDirectoryName(_settingsPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, s_jsonSerializerOptions);

            // Retry logic to handle transient file access issues when another process is reading the settings file.
            for (int attempt = 1; attempt <= WriteAttemptCount; ++attempt)
            {
                try
                {
                    FileUtilities.WriteAllTextAtomic(_settingsPath, json);

                    return;
                }
                catch (Exception exception) when (
                    attempt < WriteAttemptCount
                 && exception is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(WriteRetryDelayMilliseconds);
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates json serializer options.
        /// </summary>
        /// <returns>A new json serializer options instance.</returns>
        private static JsonSerializerOptions CreateJsonSerializerOptions()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
            };

            options.Converters.Add(new JsonStringEnumConverter());

            return options;
        }

        /// <summary>
        /// Processes normalize for the hardware monitor settings file store component.
        /// </summary>
        /// <param name="settings">The settings used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool Normalize(HardwareMonitorSettings settings)
        {
            bool changed = false;

            // Repair invalid profile collections before the UI consumes them.
            settings.ConnectionProfiles ??= new List<HardwareMonitorConnectionProfile>();

            var removedProfiles = settings.ConnectionProfiles.RemoveAll(profile => profile == null);

            if (removedProfiles > 0)
            {
                changed = true;
            }

            var profileIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Normalize every persisted connection profile independently.
            foreach (var profile in settings.ConnectionProfiles)
            {
                if (string.IsNullOrWhiteSpace(profile.ID)
                 || !profileIDs.Add(profile.ID))
                {
                    profile.ID = Guid.NewGuid().ToString("N");
                    profileIDs.Add(profile.ID);

                    changed = true;
                }

                if (HardwareMonitorConnectionProfileNormalizer.Normalize(profile))
                {
                    changed = true;
                }

                if (string.IsNullOrWhiteSpace(profile.Name))
                {
                    profile.Name = HardwareMonitorHost.IsLoopback(profile.ConnectionOptions.Host)
                        ? LanguageResources.LocalConnectionProfileName
                        : profile.ConnectionOptions.Host;

                    changed = true;
                }
            }

            if (settings.ConnectionProfiles.Count == 0)
            {
                if (!string.IsNullOrEmpty(settings.SelectedConnectionProfileID))
                {
                    settings.SelectedConnectionProfileID = string.Empty;

                    changed = true;
                }
            }
            else if (!settings.ConnectionProfiles.Any(profile =>
                         string.Equals(profile.ID, settings.SelectedConnectionProfileID, StringComparison.OrdinalIgnoreCase)))
            {
                settings.SelectedConnectionProfileID = settings.ConnectionProfiles[0].ID;
                changed = true;
            }

            if (!double.IsFinite(settings.InactiveTabUpdateIntervalMultiplier)
             || settings.InactiveTabUpdateIntervalMultiplier < 1)
            {
                settings.InactiveTabUpdateIntervalMultiplier = HardwareMonitorSettings.DefaultInactiveTabUpdateIntervalMultiplier;
                changed = true;
            }
            else if (settings.InactiveTabUpdateIntervalMultiplier > HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier)
            {
                settings.InactiveTabUpdateIntervalMultiplier = HardwareMonitorSettings.MaximumInactiveTabUpdateIntervalMultiplier;
                changed = true;
            }

            if (settings.PingCycleInterval < 1
             || settings.PingCycleInterval > HardwareMonitorSettings.MaximumPingCycleInterval)
            {
                settings.PingCycleInterval = HardwareMonitorSettings.DefaultPingCycleInterval;
                changed = true;
            }

            if (!Enum.IsDefined(settings.TemperatureUnit))
            {
                settings.TemperatureUnit = TemperatureUnit.Celsius;
                changed = true;
            }

            var hardwareDisplayOrder = HardwareKindDisplayOrder.Normalize(settings.HardwareDisplayOrder);

            if (settings.HardwareDisplayOrder == null
             || !settings.HardwareDisplayOrder.SequenceEqual(hardwareDisplayOrder))
            {
                settings.HardwareDisplayOrder = hardwareDisplayOrder;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Processes load for the hardware monitor settings file store component.
        /// </summary>
        /// <returns>The value produced by load.</returns>
        private HardwareMonitorSettings Load()
        {
            if (!File.Exists(_settingsPath))
            {
                return null;
            }

            try
            {
                // Allow the atomic writer to replace this file while another process reads the old snapshot.
                using var stream = new FileStream(_settingsPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                using var reader = new StreamReader(stream);

                var json = reader.ReadToEnd();

                return JsonSerializer.Deserialize<HardwareMonitorSettings>(json, s_jsonSerializerOptions);
            }
            catch
            {
                // Treat malformed user settings as absent; LoadOrCreate will replace them with a valid default file.
                return null;
            }
        }

        #endregion
    }
}
