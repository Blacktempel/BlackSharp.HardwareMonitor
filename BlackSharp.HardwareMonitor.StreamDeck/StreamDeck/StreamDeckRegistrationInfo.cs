// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;

namespace BlackSharp.HardwareMonitor.StreamDeck.StreamDeck
{
    /// <summary>
    /// Exposes the application language, version and connected-device metadata supplied during plugin registration.
    /// </summary>
    internal sealed class StreamDeckRegistrationInfo
    {
        #region Properties

        /// <summary>
        /// Gets the two-letter or Chinese Stream Deck application language code.
        /// </summary>
        internal string Language { get; private init; } = "en";

        /// <summary>
        /// Gets the installed Stream Deck application version.
        /// </summary>
        internal string ApplicationVersion { get; private init; } = string.Empty;

        /// <summary>
        /// Gets the registered Stream Deck devices known at process startup.
        /// </summary>
        internal IReadOnlyList<StreamDeckRegistrationDevice> Devices { get; private init; } =
            Array.Empty<StreamDeckRegistrationDevice>();

        #endregion

        #region Internal

        /// <summary>
        /// Parses the registration JSON supplied by Stream Deck.
        /// </summary>
        /// <param name="json">The complete registration information JSON.</param>
        /// <returns>The parsed registration information.</returns>
        /// <exception cref="JsonException">Thrown when required registration fields are malformed.</exception>
        internal static StreamDeckRegistrationInfo Parse(string json)
        {
            using var document = JsonDocument.Parse(json);

            var root        = document.RootElement;
            var application = root.GetProperty("application");
            var devices     = new List<StreamDeckRegistrationDevice>();

            if (root.TryGetProperty("devices", out var deviceElements))
            {
                foreach (var device in deviceElements.EnumerateArray())
                {
                    var size = device.GetProperty("size");

                    devices.Add(new StreamDeckRegistrationDevice
                    {
                        ID      = device.GetProperty("id"     ).GetString() ?? string.Empty,
                        Name    = device.GetProperty("name"   ).GetString() ?? string.Empty,
                        Type    = device.GetProperty("type"   ).GetInt32(),
                        Columns = size  .GetProperty("columns").GetInt32(),
                        Rows    = size  .GetProperty("rows"   ).GetInt32(),
                    });
                }
            }

            return new StreamDeckRegistrationInfo
            {
                Language           = application.GetProperty("language").GetString() ?? "en",
                ApplicationVersion = application.GetProperty("version" ).GetString() ?? string.Empty,
                Devices            = devices.AsReadOnly(),
            };
        }

        #endregion
    }
}
