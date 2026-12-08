// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;
using BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Tests.Localization;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Actions
{
    /// <summary>
    /// Verifies Stream Deck protocol routing with simulated socket and monitor connections.
    /// </summary>
    [TestClass]
    public sealed class SensorActionControllerTests
    {
        #region Public

        /// <summary>
        /// Verifies action lifecycle, settings, inspector commands, localization, rendering, and failure containment.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application and plugin cultures.
        public async Task ControllerRoutesActionAndInspectorMessagesAsync()
        {
            // Arrange
            using var culture = new PluginTestCultureScope();

            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-StreamDeck-" + Guid.NewGuid().ToString("N"));

            // Act and assert
            try
            {
                using var logger = new PluginLogger(Path.Combine(directory, "plugin.log"));

                using var connections = new ConnectionManager(
                    new PluginConfigurationStore(Path.Combine(directory, "profiles.json")),
                    logger,
                    new TestConnectionClientFactory());

                var arguments = StreamDeckLaunchArguments.Parse(
                    new[]
                    {
                        "-port", "12345",
                        "-pluginUUID", "plugin",
                        "-registerEvent", "registerPlugin",
                        "-info", "{\"application\":{\"language\":\"de\",\"version\":\"1\"}}",
                    });

                await using var streamDeck = new StreamDeckConnection(arguments, logger);

                using var controller = new SensorActionController(
                    streamDeck,
                    connections,
                    arguments.RegistrationInfo,
                    logger);

                await controller.HandleMessageAsync("{}");
                await controller.HandleMessageAsync("{\"event\":\"unknown\"}");
                await controller.HandleMessageAsync(
                    "{\"event\":\"willAppear\",\"context\":\"context\",\"device\":\"device\","
                  + "\"payload\":{\"controller\":\"Encoder\",\"settings\":{\"profileID\":\"missing\","
                  + "\"hardwareID\":\"hardware\",\"sensorID\":\"sensor\"}}}");

                await controller.HandleMessageAsync("{\"event\":\"didReceiveSettings\",\"context\":\"unknown\",\"payload\":{}}");
                await controller.HandleMessageAsync(
                    "{\"event\":\"didReceiveSettings\",\"context\":\"context\","
                  + "\"payload\":{\"settings\":{\"profileID\":\"missing\",\"viewMode\":\"GraphFocused\"}}}");

                await controller.HandleMessageAsync("{\"event\":\"propertyInspectorDidAppear\",\"context\":\"context\"}");

                controller.OnConnectionSnapshotChanged(
                    connections,
                    new ConnectionSnapshotEventArgs(
                        "missing",
                        new ConnectionSnapshot { State = ConnectionState.Connected }));

                await controller.HandleMessageAsync("{\"event\":\"sendToPlugin\",\"context\":\"context\",\"payload\":{}}");
                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"getState\"}}");

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"saveProfile\"}}");

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"saveProfile\",\"profile\":{\"name\":\"Remote\","
                  + "\"host\":\"example.test\",\"port\":12345},\"token\":\"\"}}");

                var remoteID = connections.GetProfiles().Single(profile => !profile.IsLocal).ID;

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"deleteProfile\"}}");

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"deleteProfile\",\"profileID\":\"" + remoteID + "\"}}");

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"setLanguage\"}}");

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"setLanguage\",\"language\":\"fr-FR\"}}");

                await controller.HandleMessageAsync(
                    "{\"event\":\"sendToPlugin\",\"context\":\"context\","
                  + "\"payload\":{\"command\":\"unknown\"}}");

                foreach (var state in (ConnectionState[])Enum.GetValues(typeof(ConnectionState)))
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(SensorActionController.GetConnectionStateText(state)));
                }

                using (var cancellation = new CancellationTokenSource())
                {
                    var renderTask = controller.RunRenderLoopAsync(cancellation.Token);
                    cancellation.Cancel();

                    try
                    {
                        await renderTask;
                    }
                    catch (OperationCanceledException exception) when (exception.CancellationToken == cancellation.Token)
                    {
                        // Cancellation may interrupt the delay or be observed at the loop boundary.
                    }

                    Assert.IsTrue(cancellation.IsCancellationRequested);
                    Assert.IsTrue(renderTask.IsCompleted);
                }

                await controller.HandleMessageSafelyAsync("not json");
                controller.OnMessageReceived(streamDeck, new StreamDeckMessageEventArgs("not json"));

                await controller.HandleMessageAsync("{\"event\":\"propertyInspectorDidDisappear\",\"context\":\"context\"}");
                await controller.HandleMessageAsync("{\"event\":\"willDisappear\",\"context\":\"context\"}");

                controller.Dispose();
                controller.Dispose();
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        #endregion
    }
}
