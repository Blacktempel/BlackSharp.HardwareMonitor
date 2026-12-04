// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.StreamDeck.StreamDeck
{
    /// <summary>
    /// Owns the native WebSocket connection to the Stream Deck application.
    /// </summary>
    internal sealed class StreamDeckConnection : IAsyncDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="StreamDeckConnection"/> class.
        /// </summary>
        /// <param name="arguments">The native plugin launch arguments.</param>
        /// <param name="logger">The plugin logger.</param>
        internal StreamDeckConnection(StreamDeckLaunchArguments arguments, PluginLogger logger)
        {
            _arguments = arguments;
            _logger    = logger;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores validated native process registration values.
        /// </summary>
        readonly StreamDeckLaunchArguments _arguments;

        /// <summary>
        /// Records connection lifecycle diagnostics.
        /// </summary>
        readonly PluginLogger _logger;

        readonly ClientWebSocket _socket = new();

        /// <summary>
        /// Serializes outbound WebSocket messages with a send semaphore.
        /// </summary>
        readonly SemaphoreSlim _sendSemaphore = new(1, 1);

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value indicating whether the WebSocket is open.
        /// </summary>
        internal bool IsConnected => _socket.State == WebSocketState.Open;

        #endregion

        #region Public

        /// <summary>
        /// Closes and releases the WebSocket connection.
        /// </summary>
        /// <returns>A task representing asynchronous cleanup.</returns>
        public async ValueTask DisposeAsync()
        {
            if (_socket.State == WebSocketState.Open)
            {
                try
                {
                    await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Plugin stopped.", CancellationToken.None).ConfigureAwait(false);
                }
                catch (WebSocketException)
                {
                }
            }

            _sendSemaphore.Dispose();
            _socket       .Dispose();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Connects, registers the plugin and receives messages until Stream Deck closes the socket.
        /// </summary>
        /// <param name="cancellationToken">A token that stops the receive loop.</param>
        /// <returns>A task representing the connection lifetime.</returns>
        [ExcludeFromCodeCoverage]
        internal async Task RunAsync(CancellationToken cancellationToken)
        {
            var endpoint = new Uri($"ws://{IPAddress.Loopback}:{_arguments.Port}");

            await _socket.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);

            await SendAsync(new
            {
                @event = _arguments.RegisterEvent,
                uuid   = _arguments.PluginUUID,
            }, cancellationToken).ConfigureAwait(false);

            _logger.Information("Connected to Stream Deck and registered the native plugin.");

            var buffer = new byte[16 * 1024];

            while (_socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult result;

                do
                {
                    result = await _socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    message.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    var json = Encoding.UTF8.GetString(message.GetBuffer(), 0, checked((int)message.Length));

                    MessageReceived?.Invoke(this, new StreamDeckMessageEventArgs(json));
                }
            }
        }

        /// <summary>
        /// Sends one Stream Deck protocol message.
        /// </summary>
        /// <param name="message">The serializable message.</param>
        /// <param name="cancellationToken">A token that cancels the send.</param>
        /// <returns>A task representing the send operation.</returns>
        internal async Task SendAsync(object message, CancellationToken cancellationToken = default)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(message);

            await _sendSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                if (_socket.State == WebSocketState.Open)
                {
                    await _socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _sendSemaphore.Release();
            }
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs whenever one complete protocol message is received.
        /// </summary>
        internal event EventHandler<StreamDeckMessageEventArgs> MessageReceived;

        #endregion
    }
}
