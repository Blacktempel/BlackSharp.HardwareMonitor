// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;
using System.Diagnostics.CodeAnalysis;

namespace BlackSharp.HardwareMonitor.StreamDeck
{
    /// <summary>
    /// Provides the native Stream Deck plugin process entry point.
    /// </summary>
    [ExcludeFromCodeCoverage]
    internal static class Program
    {
        #region Internal

        /// <summary>
        /// Starts the native plugin and keeps it alive until Stream Deck closes the WebSocket connection.
        /// </summary>
        /// <param name="args">The registration arguments supplied by the Stream Deck application.</param>
        /// <returns>A task that represents the complete plugin process lifetime.</returns>
        internal static async Task Main(string[] args)
        {
            using var logger = new PluginLogger();

            try
            {
                var launchArguments = StreamDeckLaunchArguments.Parse(args);

                await using var application = new StreamDeckPluginApplication(launchArguments, logger);

                await application.RunAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                logger.WriteException("Plugin process terminated unexpectedly.", exception);

                Environment.ExitCode = 1;
            }
        }

        #endregion
    }
}
