using System.Net.Security;
using System.Net.WebSockets;

using Thresh.Abstractions;

namespace Thresh.Core;

internal interface IEventStreamSocket : IDisposable
{
    WebSocketState State { get; }

    Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken ct);

    Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken ct);

    Task CloseAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken ct);
}

internal interface IEventStreamSocketFactory
{
    Task<IEventStreamSocket> ConnectAsync(LcuCredentials credentials, ThreshOptions options, CancellationToken ct);
}

internal interface IAsyncDelay
{
    Task Delay(TimeSpan timeSpan, CancellationToken ct);
}

internal sealed class SystemAsyncDelay : IAsyncDelay
{
    public Task Delay(TimeSpan timeSpan, CancellationToken ct) => Task.Delay(timeSpan, ct);
}

internal static class EventStreamUris
{
    public static Uri BuildSocketUri(LcuCredentials credentials)
    {
        var scheme = string.Equals(credentials.Protocol, "http", StringComparison.OrdinalIgnoreCase) ? "ws" : "wss";
        return new Uri($"{scheme}://127.0.0.1:{credentials.Port}/");
    }
}

internal sealed class ClientWebSocketFactory : IEventStreamSocketFactory
{
    public async Task<IEventStreamSocket> ConnectAsync(LcuCredentials credentials, ThreshOptions options, CancellationToken ct)
    {
        var ws = new ClientWebSocket();
        ws.Options.AddSubProtocol("wamp");
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);

        if (options.WsAcceptSelfSignedCertificates)
        {
            ws.Options.RemoteCertificateValidationCallback = static (sender, cert, chain, errors) =>
            {
                const SslPolicyErrors allowed =
                    SslPolicyErrors.RemoteCertificateChainErrors |
                    SslPolicyErrors.RemoteCertificateNameMismatch;
                return errors == SslPolicyErrors.None || (errors & ~allowed) == 0;
            };
        }

        ws.Options.SetRequestHeader("Authorization", $"Basic {credentials.BasicAuthValue}");
        await ws.ConnectAsync(EventStreamUris.BuildSocketUri(credentials), ct);
        return new ClientWebSocketAdapter(ws);
    }

    private sealed class ClientWebSocketAdapter(ClientWebSocket socket) : IEventStreamSocket
    {
        private readonly ClientWebSocket _socket = socket;

        public WebSocketState State => _socket.State;

        public Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken ct)
            => _socket.ReceiveAsync(buffer, ct);

        public Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken ct)
            => _socket.SendAsync(buffer, messageType, endOfMessage, ct);

        public Task CloseAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken ct)
            => _socket.CloseAsync(closeStatus, statusDescription, ct);

        public void Dispose() => _socket.Dispose();
    }
}
