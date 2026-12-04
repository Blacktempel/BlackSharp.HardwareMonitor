// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Localization;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitor.StreamDeck.Rendering;
using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;
using BlackSharp.HardwareMonitor.StreamDeck.Telemetry;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using PluginResources = BlackSharp.HardwareMonitor.StreamDeck.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.StreamDeck.Actions
{
    /// <summary>
    /// Routes Stream Deck protocol events for every dynamic sensor action instance.
    /// </summary>
    internal sealed class SensorActionController : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="SensorActionController"/> class.
        /// </summary>
        /// <param name="connection">The Stream Deck WebSocket connection.</param>
        /// <param name="connections">The shared Hardware Monitor connection manager.</param>
        /// <param name="registrationInfo">The Stream Deck registration information.</param>
        /// <param name="logger">The plugin logger.</param>
        internal SensorActionController(
            StreamDeckConnection connection,
            ConnectionManager connections,
            StreamDeckRegistrationInfo registrationInfo,
            PluginLogger logger)
        {
            _connection       = connection;
            _connections      = connections;
            _registrationInfo = registrationInfo;
            _logger           = logger;

            _serializerOptions.Converters.Add(new JsonStringEnumConverter());

            _connection .MessageReceived += OnMessageReceived;
            _connections.SnapshotChanged += OnConnectionSnapshotChanged;

            ApplyLanguage();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores visible actions by their Stream Deck context identifiers.
        /// </summary>
        readonly ConcurrentDictionary<string, SensorActionInstance> _instances = new(StringComparer.Ordinal);

        /// <summary>
        /// Stores contexts whose property inspector is currently open.
        /// </summary>
        readonly ConcurrentDictionary<string, byte> _inspectorContexts = new(StringComparer.Ordinal);

        /// <summary>
        /// Sends action images and property-inspector data to Stream Deck.
        /// </summary>
        readonly StreamDeckConnection _connection;

        /// <summary>
        /// Supplies shared Hardware Monitor profile sessions.
        /// </summary>
        readonly ConnectionManager _connections;

        /// <summary>
        /// Supplies Stream Deck application language metadata.
        /// </summary>
        readonly StreamDeckRegistrationInfo _registrationInfo;

        /// <summary>
        /// Records contained protocol-handler failures.
        /// </summary>
        readonly PluginLogger _logger;

        /// <summary>
        /// Defines tolerant action-settings deserialization and string enums.
        /// </summary>
        readonly JsonSerializerOptions _serializerOptions = new()
        {
            PropertyNameCaseInsensitive = true,
        };

        /// <summary>
        /// Stores the currently applied normalized culture name.
        /// </summary>
        string _cultureName = "en-US";

        /// <summary>
        /// Tracks whether protocol handlers have been detached.
        /// </summary>
        bool _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Detaches protocol event handlers and clears visible action state.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _connection .MessageReceived -= OnMessageReceived;
            _connections.SnapshotChanged -= OnConnectionSnapshotChanged;

            _instances        .Clear();
            _inspectorContexts.Clear();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Periodically renders all visible sensor actions until canceled.
        /// </summary>
        /// <param name="cancellationToken">A token that stops the loop.</param>
        /// <returns>A task representing the render loop.</returns>
        internal async Task RunRenderLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                foreach (var instance in _instances.Values)
                {
                    await RenderAsync(instance, cancellationToken).ConfigureAwait(false);
                }

                await Task.Delay(StreamDeckPluginConstants.DefaultActionUpdateIntervalMilliseconds, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Dispatches one received Stream Deck protocol message asynchronously.
        /// </summary>
        /// <param name="sender">The Stream Deck connection.</param>
        /// <param name="e">The JSON message details.</param>
        internal void OnMessageReceived(object sender, StreamDeckMessageEventArgs e)
        {
            _ = HandleMessageSafelyAsync(e.Json);
        }

        /// <summary>
        /// Refreshes open property inspectors when a profile publishes new data or status.
        /// </summary>
        /// <param name="sender">The shared connection manager.</param>
        /// <param name="e">The changed profile snapshot.</param>
        internal void OnConnectionSnapshotChanged(object sender, ConnectionSnapshotEventArgs e)
        {
            foreach (var contextID in _inspectorContexts.Keys)
            {
                if (_instances.TryGetValue(contextID, out var instance)
                 && string.Equals(instance.Settings.ProfileID, e.ProfileID, StringComparison.Ordinal))
                {
                    _ = SendInspectorStateSafelyAsync(contextID);
                }
            }
        }

        /// <summary>
        /// Handles one message and contains failures at the protocol boundary.
        /// </summary>
        /// <param name="json">The complete JSON message.</param>
        /// <returns>A task representing message handling.</returns>
        internal async Task HandleMessageSafelyAsync(string json)
        {
            try
            {
                await HandleMessageAsync(json).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.WriteException("Stream Deck message handling failed.", ex);
            }
        }

        /// <summary>
        /// Routes one protocol event by its event name.
        /// </summary>
        /// <param name="json">The complete JSON message.</param>
        /// <returns>A task representing message handling.</returns>
        internal async Task HandleMessageAsync(string json)
        {
            using var document = JsonDocument.Parse(json);

            var root = document.RootElement;

            if (!root.TryGetProperty("event", out var eventElement))
            {
                return;
            }

            var eventName = eventElement.GetString();

            var contextID = root.TryGetProperty("context", out var contextElement)
                ? contextElement.GetString() ?? string.Empty
                : string.Empty;

            switch (eventName)
            {
                case "willAppear":
                {
                    await HandleWillAppearAsync(root, contextID).ConfigureAwait(false);
                } break;
                case "willDisappear":
                {
                    _instances.TryRemove(contextID, out _);
                } break;
                case "didReceiveSettings":
                {
                    await HandleSettingsAsync(root, contextID).ConfigureAwait(false);
                } break;
                case "propertyInspectorDidAppear":
                {
                    _inspectorContexts[contextID] = 0;
                    await SendInspectorStateAsync(contextID).ConfigureAwait(false);
                } break;
                case "propertyInspectorDidDisappear":
                {
                    _inspectorContexts.TryRemove(contextID, out _);
                } break;
                case "sendToPlugin":
                {
                    await HandleInspectorCommandAsync(root, contextID).ConfigureAwait(false);
                } break;
            }
        }

        /// <summary>
        /// Resolves the connection state shown by the property inspector.
        /// </summary>
        /// <param name="state">The current connection state.</param>
        /// <returns>The localized state text.</returns>
        internal static string GetConnectionStateText(ConnectionState state)
        {
            return state switch
            {
                ConnectionState.Disconnected => PluginResources.ActionOffline,
                ConnectionState.Connecting   => PluginResources.ActionConnecting,
                ConnectionState.Connected    => PluginResources.ConnectionConnected,
                ConnectionState.Error        => PluginResources.ConnectionError,
                _                            => PluginResources.ActionOffline,
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Sends inspector state while containing failures caused by an inspector closing concurrently.
        /// </summary>
        /// <param name="contextID">The action context identifier.</param>
        /// <returns>A task representing the attempted send.</returns>
        private async Task SendInspectorStateSafelyAsync(string contextID)
        {
            try
            {
                await SendInspectorStateAsync(contextID).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Warning($"Property inspector refresh failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates one visible action instance from its appearance event.
        /// </summary>
        /// <param name="root">The complete event object.</param>
        /// <param name="contextID">The action context identifier.</param>
        /// <returns>A task representing initial rendering.</returns>
        private async Task HandleWillAppearAsync(JsonElement root, string contextID)
        {
            var payload   = root.GetProperty("payload");
            var settings  = ParseSettings(payload);

            var target    = payload.TryGetProperty("controller", out var controller)
                         && string.Equals(controller.GetString(), "Encoder", StringComparison.OrdinalIgnoreCase)
                ? SensorRenderTarget.Encoder
                : SensorRenderTarget.Key;

            var deviceID = root.TryGetProperty("device", out var device)
                ? device.GetString() ?? string.Empty
                : string.Empty;

            var instance = new SensorActionInstance(contextID, deviceID, target, settings);

            _instances[contextID] = instance;

            _connections.GetSession(settings.ProfileID);

            await RenderAsync(instance, CancellationToken.None).ConfigureAwait(false);
        }

        /// <summary>
        /// Applies settings delivered by Stream Deck to a visible action.
        /// </summary>
        /// <param name="root">The complete event object.</param>
        /// <param name="contextID">The action context identifier.</param>
        /// <returns>A task representing rendering and inspector refresh.</returns>
        private async Task HandleSettingsAsync(JsonElement root, string contextID)
        {
            if (!_instances.TryGetValue(contextID, out var instance))
            {
                return;
            }

            instance.Settings = ParseSettings(root.GetProperty("payload"));

            _connections.GetSession(instance.Settings.ProfileID);

            await RenderAsync(instance, CancellationToken.None).ConfigureAwait(false);

            await SendInspectorStateAsync(contextID).ConfigureAwait(false);
        }

        /// <summary>
        /// Executes a property-inspector command.
        /// </summary>
        /// <param name="root">The complete event object.</param>
        /// <param name="contextID">The action context identifier.</param>
        /// <returns>A task representing command handling.</returns>
        private async Task HandleInspectorCommandAsync(JsonElement root, string contextID)
        {
            if (!root.TryGetProperty("payload", out var payload)
             || !payload.TryGetProperty("command", out var commandElement))
            {
                return;
            }

            switch (commandElement.GetString())
            {
                case "getState":
                    break;
                case "saveProfile":
                {
                    SaveProfile(payload);
                } break;
                case "deleteProfile":
                {
                    if (payload.TryGetProperty("profileID", out var deleteID))
                    {
                        _connections.DeleteRemoteProfile(deleteID.GetString());
                    }
                } break;
                case "setLanguage":
                {
                    if (payload.TryGetProperty("language", out var language))
                    {
                        _connections.SetLanguage(language.GetString());
                        ApplyLanguage();
                    }
                } break;
                default:
                    return;
            }

            await SendInspectorStateAsync(contextID).ConfigureAwait(false);
        }

        /// <summary>
        /// Validates and saves a remote profile command with protected credentials.
        /// </summary>
        /// <param name="payload">The inspector command payload.</param>
        private void SaveProfile(JsonElement payload)
        {
            if (!payload.TryGetProperty("profile", out var profileElement))
            {
                return;
            }

            var profile = profileElement.Deserialize<ConnectionProfile>(_serializerOptions)
                ?? throw new JsonException("The remote profile payload is invalid.");

            var token = payload.TryGetProperty("token", out var tokenElement)
                ? tokenElement.GetString() ?? string.Empty
                : string.Empty;

            profile.IsLocal                       = false;
            profile.ProtectedAuthenticationToken = string.Empty;

            _connections.SaveRemoteProfile(profile, token);
        }

        /// <summary>
        /// Sends sanitized profiles and live sensor options to a property inspector.
        /// </summary>
        /// <param name="contextID">The action context identifier.</param>
        /// <returns>A task representing the protocol send.</returns>
        private async Task SendInspectorStateAsync(string contextID)
        {
            _instances.TryGetValue(contextID, out var instance);

            var selectedProfileID = instance?.Settings.ProfileID ?? StreamDeckPluginConstants.LocalProfileID;
            var profiles          = _connections.GetProfiles();

            var profileValues     = profiles.Select(profile =>
            {
                var connection = _connections.GetCurrent(profile.ID);

                return new
                {
                    id                              = profile.ID,
                    name                            = profile.IsLocal ? LanguageResources.LocalConnectionProfileName : profile.Name,
                    host                            = profile.Host,
                    port                            = profile.Port,
                    useTLS                          = profile.UseTLS,
                    allowUntrustedServerCertificate = profile.AllowUntrustedServerCertificate,
                    isLocal                         = profile.IsLocal,
                    hasToken                        = profile.IsLocal || !string.IsNullOrWhiteSpace(profile.ProtectedAuthenticationToken),
                    state                           = connection.State.ToString(),
                    stateText                       = GetConnectionStateText(connection.State),
                    error                           = connection.ErrorMessage,
                };
            }).ToArray();

            var selectedSession = _connections.GetSession(selectedProfileID);

            var sensors         = SensorCatalog.Create(selectedSession?.Current.Hardware)
                .Select(sensor => new
                {
                    hardwareID   = sensor.HardwareID,
                    hardwareName = sensor.HardwareName,
                    sensorID     = sensor.SensorID,
                    sensorName   = sensor.SensorName,
                    kind         = sensor.SensorKind.ToString(),
                    value        = sensor.Value,
                    unit         = sensor.Unit,
                    group        = HardwareMonitorTranslation.GetSensorGroupName(sensor.SensorKind),
                })
                .ToArray();

            await _connection.SendAsync(new
            {
                @event  = "sendToPropertyInspector",
                action  = StreamDeckPluginConstants.SensorActionUUID,
                context = contextID,
                payload = new
                {
                    command          = "state",
                    language         = _connections.Language,
                    effectiveCulture = _cultureName,
                    cultures         = PluginLocalization.GetSupportedCultures(),
                    profiles         = profileValues,
                    sensors,
                    translations     = InspectorLocalization.Create(_cultureName),
                },
            }).ConfigureAwait(false);
        }

        /// <summary>
        /// Renders and sends the image for one visible action when it changed.
        /// </summary>
        /// <param name="instance">The visible action instance.</param>
        /// <param name="cancellationToken">A token that cancels the send.</param>
        /// <returns>A task representing rendering and sending.</returns>
        private async Task RenderAsync(SensorActionInstance instance, CancellationToken cancellationToken)
        {
            var session = _connections.GetSession(instance.Settings.ProfileID);
            var image   = instance.Render(session?.Current, PluginLocalization.GetStrings(_cultureName));

            if (image == null)
            {
                return;
            }

            object message = instance.Target == SensorRenderTarget.Key
                ? new
                {
                    @event  = "setImage",
                    context = instance.ContextID,
                    payload = new { image, target = 0 },
                }
                : new
                {
                    @event  = "setFeedback",
                    context = instance.ContextID,
                    payload = new { canvas = image },
                };

            await _connection.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Deserializes and normalizes action settings from an event payload.
        /// </summary>
        /// <param name="payload">The Stream Deck event payload.</param>
        /// <returns>The normalized settings.</returns>
        private SensorActionSettings ParseSettings(JsonElement payload)
        {
            SensorActionSettings settings = null;

            if (payload.TryGetProperty("settings", out var settingsElement)
             && settingsElement.ValueKind == JsonValueKind.Object)
            {
                settings = settingsElement.Deserialize<SensorActionSettings>(_serializerOptions);
            }

            settings ??= new SensorActionSettings();
            settings.Normalize();

            return settings;
        }

        /// <summary>
        /// Applies the configured language to plugin and Hardware Monitor localization resources.
        /// </summary>
        private void ApplyLanguage()
        {
            _cultureName = PluginLocalization.Apply(_connections.Language, _registrationInfo.Language);
        }

        #endregion
    }
}
