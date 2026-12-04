// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Reads the tray's minimum log level from the service configuration.
    /// </summary>
    internal static class HardwareMonitorTrayLogLevelReader
    {
        #region Internal

        /// <summary>
        /// Reads the configured minimum log severity.
        /// </summary>
        /// <param name="configurationPath">The service configuration file.</param>
        /// <returns>The configured minimum log severity, or <see cref="LogLevel.Error"/>.</returns>
        internal static LogLevel Read(string configurationPath)
        {
            if (string.IsNullOrWhiteSpace(configurationPath))
            {
                return LogLevel.Error;
            }

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(configurationPath));

                if (!document.RootElement.TryGetProperty(nameof(HardwareMonitorServiceOptions.LogLevel), out var value))
                {
                    return LogLevel.Error;
                }

                if (value.ValueKind == JsonValueKind.String
                 && Enum.TryParse(value.GetString(), true, out LogLevel level)
                 && Enum.IsDefined(level))
                {
                    return level;
                }

                if (value.ValueKind == JsonValueKind.Number
                 && value.TryGetInt32(out var numericLevel)
                 && Enum.IsDefined((LogLevel)numericLevel))
                {
                    return (LogLevel)numericLevel;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
            {
                // Logging must remain available at the conservative default during configuration replacement.
            }

            return LogLevel.Error;
        }

        #endregion
    }
}
