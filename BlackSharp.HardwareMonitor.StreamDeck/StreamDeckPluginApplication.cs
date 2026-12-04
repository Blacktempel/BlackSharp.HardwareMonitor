// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;
using System.Diagnostics.CodeAnalysis;

namespace BlackSharp.HardwareMonitor.StreamDeck
{
    /// <summary>
    /// Composes the Stream Deck protocol, dynamic actions and shared Hardware Monitor connections.
    /// </summary>
    [ExcludeFromCodeCoverage]
    internal sealed class StreamDeckPluginApplication : IAsyncDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="StreamDeckPluginApplication"/> class.
        /// </summary>
        /// <param name="arguments">The validated native plugin launch arguments.</param>
        /// <param name="logger">The plugin logger.</param>
        internal StreamDeckPluginApplication(StreamDeckLaunchArguments arguments, PluginLogger logger)
        {
            _connectionManager = new ConnectionManager(new PluginConfigurationStore(), logger, new TcpConnectionClientFactory());
            _streamDeck        = new StreamDeckConnection(arguments, logger);
            _actionController  = new SensorActionController(_streamDeck, _connectionManager, arguments.RegistrationInfo, logger);

            _connectionManager.GetSession(StreamDeckPluginConstants.LocalProfileID);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Owns shared Hardware Monitor profile sessions.
        /// </summary>
        readonly ConnectionManager _connectionManager;

        /// <summary>
        /// Owns the native Stream Deck WebSocket.
        /// </summary>
        readonly StreamDeckConnection _streamDeck;

        /// <summary>
        /// Owns all visible sensor action instances.
        /// </summary>
        readonly SensorActionController _actionController;

        #endregion

        #region Public

        /// <summary>
        /// Stops all workers and releases network resources.
        /// </summary>
        /// <returns>A task representing asynchronous cleanup.</returns>
        public async ValueTask DisposeAsync()
        {
            _actionController.Dispose();
            _connectionManager.Dispose();

            await _streamDeck.DisposeAsync().ConfigureAwait(false);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Runs the plugin until Stream Deck closes the native WebSocket.
        /// </summary>
        /// <param name="cancellationToken">A token that stops the plugin.</param>
        /// <returns>A task representing the plugin lifetime.</returns>
        internal async Task RunAsync(CancellationToken cancellationToken)
        {
            using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var renderTask = _actionController.RunRenderLoopAsync(source.Token);

            try
            {
                await _streamDeck.RunAsync(source.Token).ConfigureAwait(false);
            }
            finally
            {
                source.Cancel();

                try
                {
                    await renderTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (source.IsCancellationRequested)
                {
                }
            }
        }

        #endregion
    }
}
