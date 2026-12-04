// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Network;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.StreamDeck.StreamDeck
{
    /// <summary>
    /// Represents validated native plugin registration arguments supplied by Stream Deck.
    /// </summary>
    internal sealed class StreamDeckLaunchArguments
    {
        #region Constructor

        /// <summary>
        /// Creates validated launch arguments.
        /// </summary>
        /// <param name="port">The loopback WebSocket port.</param>
        /// <param name="pluginUUID">The plugin registration identifier.</param>
        /// <param name="registerEvent">The registration event name.</param>
        /// <param name="registrationInfo">The parsed Stream Deck registration information.</param>
        private StreamDeckLaunchArguments(
            int port,
            string pluginUUID,
            string registerEvent,
            StreamDeckRegistrationInfo registrationInfo)
        {
            Port             = port;
            PluginUUID       = pluginUUID;
            RegisterEvent    = registerEvent;
            RegistrationInfo = registrationInfo;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the loopback WebSocket port opened by Stream Deck.
        /// </summary>
        internal int Port { get; }

        /// <summary>
        /// Gets the plugin identifier supplied by Stream Deck.
        /// </summary>
        internal string PluginUUID { get; }

        /// <summary>
        /// Gets the event name required to register the plugin connection.
        /// </summary>
        internal string RegisterEvent { get; }

        /// <summary>
        /// Gets the parsed application and device registration information.
        /// </summary>
        internal StreamDeckRegistrationInfo RegistrationInfo { get; }

        #endregion

        #region Internal

        /// <summary>
        /// Parses the four native plugin command-line values supplied by Stream Deck.
        /// </summary>
        /// <param name="args">The raw process arguments.</param>
        /// <returns>The validated launch arguments.</returns>
        /// <exception cref="ArgumentException">Thrown when a required argument is missing or malformed.</exception>
        internal static StreamDeckLaunchArguments Parse(IReadOnlyList<string> args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < args.Count; index += 2)
            {
                if (index + 1 >= args.Count || string.IsNullOrWhiteSpace(args[index]))
                {
                    throw new ArgumentException("Stream Deck supplied an incomplete registration argument.", nameof(args));
                }

                values[args[index]] = args[index + 1];
            }

            if (!values.TryGetValue("-port", out var portText)
             || !int.TryParse(portText, out var port)
             || !PortValidation.IsValid(port))
            {
                throw new ArgumentException("Stream Deck supplied an invalid WebSocket port.", nameof(args));
            }

            var pluginUUID    = GetRequiredValue(values, "-pluginUUID", args);
            var registerEvent = GetRequiredValue(values, "-registerEvent", args);
            var info          = GetRequiredValue(values, "-info", args);

            StreamDeckRegistrationInfo registrationInfo;

            try
            {
                registrationInfo = StreamDeckRegistrationInfo.Parse(info);
            }
            catch (JsonException exception)
            {
                throw new ArgumentException("Stream Deck supplied invalid registration information.", nameof(args), exception);
            }

            return new StreamDeckLaunchArguments(port, pluginUUID, registerEvent, registrationInfo);
        }

        #endregion

        #region Private

        /// <summary>
        /// Returns one non-empty registration value.
        /// </summary>
        /// <param name="values">The parsed registration values.</param>
        /// <param name="name">The required argument name.</param>
        /// <param name="args">The original argument collection used by validation exceptions.</param>
        /// <returns>The required value.</returns>
        private static string GetRequiredValue(
            IReadOnlyDictionary<string, string> values,
            string name,
            IReadOnlyList<string> args)
        {
            if (!values.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException($"Stream Deck did not supply {name}.", nameof(args));
            }

            return value;
        }

        #endregion
    }
}
