// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageCulture = BlackSharp.HardwareMonitor.Localization.Culture;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Service.Configuration
{
    /// <summary>
    /// Persists service options. Elevated Linux writes preserve the application data owner's access.
    /// </summary>
    internal sealed class HardwareMonitorServiceOptionsFilePersistence :
        IHardwareMonitorServiceOptionsPersistence,
        IHardwareMonitorServiceLanguagePolicy
    {
        #region Constructor

        /// <summary>
        /// Initializes persistence for a configuration file.
        /// </summary>
        /// <param name="configurationPath">The service configuration file to update.</param>
        /// <exception cref="ArgumentException">The configuration path is missing.</exception>
        public HardwareMonitorServiceOptionsFilePersistence(string configurationPath)
        {
            if (string.IsNullOrWhiteSpace(configurationPath))
            {
                throw new ArgumentException("A service configuration path is required.", nameof(configurationPath));
            }

            _configurationPath = Path.GetFullPath(configurationPath);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the service configuration's JSON representation.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            WriteIndented = true,
            Converters    = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// Stores the absolute configuration path associated with this persistence instance.
        /// </summary>
        private readonly string _configurationPath;

        #endregion

        #region Public

        /// <inheritdoc/>
        public string ApplyLanguage(string language)
        {
            var preference        = string.IsNullOrWhiteSpace(language) ? string.Empty : LanguageCulture.Normalize(language.Trim());

            var effectiveLanguage = preference.Length == 0
                ? ResolveApplicationLanguage(_configurationPath, GetLinuxFileService())
                : preference;

            LanguageCulture.SetCurrent(effectiveLanguage);

            return preference;
        }

        /// <inheritdoc/>
        public void Save(HardwareMonitorServiceOptions options)
        {
            Save(_configurationPath, options);
        }

        /// <summary>
        /// Restores an application data file to its desktop user through a pinned, non-link file handle.
        /// </summary>
        /// <param name="path">The existing local data file whose ownership is restored.</param>
        /// <param name="linuxFiles">The descriptor-relative file service for Linux.</param>
        public static void EnsureLocalDataFileOwnership(string path, LinuxConfigurationFile linuxFiles = null)
        {
            linuxFiles ??= GetLinuxFileService();

            if (linuxFiles != null && !string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                linuxFiles.EnsureLocalDataFileOwnership(path);
            }
        }

        /// <summary>
        /// Saves service options to the specified configuration file.
        /// </summary>
        /// <param name="configurationPath">The destination configuration file.</param>
        /// <param name="options">The complete service options to serialize.</param>
        /// <exception cref="ArgumentNullException">The options are missing.</exception>
        public static void Save(string configurationPath, HardwareMonitorServiceOptions options)
        {
            SaveCore(configurationPath, options, GetLinuxFileService());
        }

        #endregion

        #region Internal

        /// <summary>
        /// Loads service settings and persists defaults when the configuration file does not exist.
        /// </summary>
        /// <param name="configurationPath">The service configuration file to load.</param>
        /// <param name="linuxFiles">The descriptor-relative file service for Linux.</param>
        /// <returns>The service options with the absolute configuration path.</returns>
        /// <exception cref="InvalidOperationException">The path is missing or the file contains a null configuration.</exception>
        internal static HardwareMonitorServiceOptions Load(string configurationPath, LinuxConfigurationFile linuxFiles = null)
        {
            if (string.IsNullOrWhiteSpace(configurationPath))
            {
                throw new InvalidOperationException("Service configuration path is required.");
            }

            configurationPath = Path.GetFullPath(configurationPath);
            linuxFiles ??= GetLinuxFileService();

            var directory = Path.GetDirectoryName(configurationPath);
            var json      = linuxFiles != null
                ? linuxFiles.Read(configurationPath)
                : File.Exists(configurationPath) ? File.ReadAllText(configurationPath) : null;

            var options = json == null
                ? new HardwareMonitorServiceOptions { Language = string.Empty }
                : JsonSerializer.Deserialize<HardwareMonitorServiceOptions>(json, s_jsonOptions)
                  ?? throw new InvalidOperationException("Service configuration is invalid.");

            if (!Enum.IsDefined(options.ServiceStartupPriority))
            {
                options.ServiceStartupPriority = HardwareMonitorServiceStartupPriority.Normal;
            }

            if (linuxFiles == null && !string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            SaveCore(configurationPath, options, linuxFiles);

            options.ConfigurationPath = configurationPath;

            return options;
        }

        /// <summary>
        /// Reads the application language from the settings beside the service configuration.
        /// </summary>
        /// <param name="configurationPath">The absolute service configuration path.</param>
        /// <param name="linuxFiles">The descriptor-relative file service for Linux.</param>
        /// <returns>The application language or the supported fallback for the installed UI culture.</returns>
        internal static string ResolveApplicationLanguage(string configurationPath, LinuxConfigurationFile linuxFiles = null)
        {
            var directory = Path.GetDirectoryName(configurationPath);
            var fallback  = LanguageCulture.Normalize(CultureInfo.InstalledUICulture.Name);

            if (string.IsNullOrEmpty(directory))
            {
                return fallback;
            }

            var path = HardwareMonitorConfigurationPaths.GetSettingsPath(directory);

            try
            {
                var json = linuxFiles != null ? linuxFiles.Read(path) : File.ReadAllText(path);

                if (json == null)
                {
                    return fallback;
                }

                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;

                if (root.ValueKind == JsonValueKind.Object
                 && root.TryGetProperty(nameof(HardwareMonitorServiceOptions.Language), out var language)
                 && language.ValueKind == JsonValueKind.String)
                {
                    var name = language.GetString()?.Trim();
                    if (LanguageCulture.IsSupported(name))
                    {
                        return LanguageCulture.Normalize(name);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                return fallback;
            }

            return fallback;
        }

        #endregion

        #region Private

        /// <summary>
        /// Selects descriptor-relative persistence on Linux.
        /// </summary>
        /// <returns>The Linux file service, or null on other platforms.</returns>
        private static LinuxConfigurationFile GetLinuxFileService()
        {
            return PlatformOperatingSystem.IsLinux() ? LinuxConfigurationFile.Native : null;
        }

        /// <summary>
        /// Serializes options and writes them through the selected persistence implementation.
        /// </summary>
        /// <param name="configurationPath">The configuration file.</param>
        /// <param name="options">The service options.</param>
        /// <param name="linuxFiles">The descriptor-relative file service, or null for normal file persistence.</param>
        private static void SaveCore(string configurationPath, HardwareMonitorServiceOptions options, LinuxConfigurationFile linuxFiles)
        {
            ArgumentNullException.ThrowIfNull(options);

            var json = JsonSerializer.Serialize(options, s_jsonOptions);

            if (linuxFiles != null)
            {
                linuxFiles.Write(configurationPath, json);
            }
            else
            {
                FileUtilities.WriteAllTextAtomic(configurationPath, json);
            }
        }

        #endregion
    }
}
