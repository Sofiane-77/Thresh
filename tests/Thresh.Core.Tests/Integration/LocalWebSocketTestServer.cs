using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;

namespace Thresh.Core.Tests.Integration;

internal sealed class LocalWebSocketTestServer : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private readonly Queue<Func<WebSocket, Task>> _sessions = [];
    private readonly object _gate = new();

    public int Port { get; }
    public Uri Uri { get; }

    public LocalWebSocketTestServer()
    {
        Port = GetFreePort();
        Uri = new Uri($"http://127.0.0.1:{Port}/");
        _listener.Prefixes.Add(Uri.ToString());
        _listener.Start();
        _loop = Task.Run(ListenLoopAsync);
    }

    public void EnqueueSession(Func<WebSocket, Task> session)
    {
        lock (_gate)
        {
            _sessions.Enqueue(session);
        }
    }

    public static async Task<string> ReceiveTextAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[4 * 1024];
        var sb = new StringBuilder();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return sb.ToString();
            }

            sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            if (result.EndOfMessage)
            {
                return sb.ToString();
            }
        }
    }

    public static Task SendTextAsync(WebSocket socket, string payload, bool endOfMessage, CancellationToken ct)
        => socket.SendAsync(Encoding.UTF8.GetBytes(payload), WebSocketMessageType.Text, endOfMessage, ct);

    private async Task ListenLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            HttpListenerContext? context = null;
            try
            {
                context = await _listener.GetContextAsync();
                if (!context.Request.IsWebSocketRequest)
                {
                    context.Response.StatusCode = 400;
                    context.Response.Close();
                    continue;
                }

                Func<WebSocket, Task>? session = null;
                lock (_gate)
                {
                    if (_sessions.Count > 0)
                    {
                        session = _sessions.Dequeue();
                    }
                }

                var wsContext = await context.AcceptWebSocketAsync(subProtocol: null);
                var socket = wsContext.WebSocket;

                if (session is not null)
                {
                    await session(socket);
                }

                if (socket.State == WebSocketState.Open)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "server complete", CancellationToken.None);
                }
                socket.Dispose();
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (HttpListenerException)
            {
                if (_cts.IsCancellationRequested)
                {
                    break;
                }
            }
            catch
            {
                if (_cts.IsCancellationRequested)
                {
                    break;
                }
            }
            finally
            {
                try { context?.Response?.Close(); } catch { }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Close();
        try { await _loop; } catch { }
        _cts.Dispose();
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
