// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.StreamDeck
{
    /// <summary>
    /// Verifies deterministic behavior around the native Stream Deck WebSocket boundary.
    /// </summary>
    [TestClass]
    public sealed class StreamDeckConnectionTests
    {
        #region Public

        /// <summary>
        /// Verifies closed-socket sends, cancellation, message data, and asynchronous disposal.
        /// </summary>
        [TestMethod]
        public async Task ClosedConnectionIgnoresMessagesAndReleasesResourcesAsync()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-StreamDeck-" + Guid.NewGuid().ToString("N"));

            // Act and assert
            try
            {
                using var logger = new PluginLogger(Path.Combine(directory, "plugin.log"));

                var arguments = StreamDeckLaunchArguments.Parse(
                    new[]
                    {
                        "-port", "12345",
                        "-pluginUUID", "plugin",
                        "-registerEvent", "registerPlugin",
                        "-info", "{\"application\":{\"language\":\"en\",\"version\":\"1\"}}",
                    });
                var connection = new StreamDeckConnection(arguments, logger);

                Assert.IsFalse(connection.IsConnected);

                await connection.SendAsync(new { value = 1 });

                using var cancellation = new CancellationTokenSource();

                cancellation.Cancel();

                await Assert.ThrowsExactlyAsync<TaskCanceledException>(
                    () => connection.SendAsync(new { value = 2 }, cancellation.Token));

                var eventArgs = new StreamDeckMessageEventArgs("{}");

                Assert.AreEqual("{}", eventArgs.Json);

                await connection.DisposeAsync();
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
