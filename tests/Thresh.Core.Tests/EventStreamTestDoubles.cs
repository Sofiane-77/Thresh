using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Thresh.Abstractions;
using Thresh.Core;
using Thresh.Core.Observability;

namespace Thresh.Core.Tests;

internal static class EventStreamTestDoubles
{
    internal static EventStream CreateEventStream(
        ILockfileWatcher watcher,
        ILcuHttpClient api,
        ThreshOptions options,
        IEventStreamSocketFactory socketFactory,
        IAsyncDelay delay,
        TimeSpan watchdogPollInterval,
        Func<DateTime>? utcNow = null,
        Func<int, int>? nextJitterMs = null,
        ThreshMetrics? metrics = null)
    {
        var loggerFactory = LoggerFactory.Create(_ => { });
        return new EventStream(
            watcher,
            api,
            Options.Create(options),
            loggerFactory.CreateLogger<EventStream>(),
            metrics ?? new ThreshMetrics(),
            loggerFactory,
            socketFactory,
            delay,
            watchdogPollInterval,
            utcNow ?? (() => DateTime.UtcNow),
            nextJitterMs ?? (_ => 0));
    }

    internal sealed class StaticWatcher(LcuCredentials creds) : ILockfileWatcher
    {
        public int Calls { get; private set; }

        public Task<LcuCredentials> GetCurrentAsync(CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(creds);
        }
    }

    internal sealed class DelegatingLcuHttpClient(Func<string, CancellationToken, Task<object?>> getter) : ILcuHttpClient
    {
        public int Calls { get; private set; }

        public async Task<T?> GetAsync<T>(string path, CancellationToken ct = default)
        {
            Calls++;
            var value = await getter(path, ct);
            return value is null ? default : (T?)value;
        }

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct = default)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
    }

    internal sealed class QueueSocketFactory : IEventStreamSocketFactory
    {
        private readonly Queue<Func<Task<IEventStreamSocket>>> _steps = [];

        public int ConnectCalls { get; private set; }

        public void EnqueueSocket(IEventStreamSocket socket) => _steps.Enqueue(() => Task.FromResult(socket));

        public void EnqueueFailure(Exception ex) => _steps.Enqueue(() => Task.FromException<IEventStreamSocket>(ex));

        public Task<IEventStreamSocket> ConnectAsync(LcuCredentials credentials, ThreshOptions options, CancellationToken ct)
        {
            ConnectCalls++;
            if (_steps.Count == 0)
            {
                throw new InvalidOperationException("No queued socket step for test factory.");
            }

            return _steps.Dequeue()();
        }
    }

    internal sealed class ManualClock(DateTime now)
    {
        private DateTime _now = now;

        public DateTime UtcNow => _now;

        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }

    internal sealed class RecordingDelay(ManualClock? clock = null) : IAsyncDelay
    {
        private readonly ManualClock? _clock = clock;
        private readonly object _gate = new();
        private readonly List<TimeSpan> _calls = [];

        public IReadOnlyList<TimeSpan> Calls
        {
            get
            {
                lock (_gate)
                {
                    return _calls.ToArray();
                }
            }
        }

        public Task Delay(TimeSpan timeSpan, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                return Task.FromCanceled(ct);
            }

            lock (_gate)
            {
                _calls.Add(timeSpan);
            }

            _clock?.Advance(timeSpan);
            return Task.CompletedTask;
        }
    }

    internal sealed class ScriptedSocket : IEventStreamSocket
    {
        private readonly Queue<Frame> _frames = [];
        private readonly object _closeReasonsGate = new();
        private readonly List<string> _closeReasons = [];
        private bool _disposed;
        private readonly TaskCompletionSource<bool> _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public WebSocketState State { get; private set; } = WebSocketState.Open;
        public IReadOnlyList<string> CloseReasons
        {
            get
            {
                lock (_closeReasonsGate)
                {
                    return _closeReasons.ToArray();
                }
            }
        }
        public int SentCount { get; private set; }

        public void EnqueueTextMessage(string payload)
        {
            var bytes = Encoding.UTF8.GetBytes(payload);
            const int chunk = 64 * 1024;
            for (var i = 0; i < bytes.Length; i += chunk)
            {
                var len = Math.Min(chunk, bytes.Length - i);
                var slice = new byte[len];
                Array.Copy(bytes, i, slice, 0, len);
                _frames.Enqueue(new Frame(slice, WebSocketMessageType.Text, i + len >= bytes.Length));
            }
        }

        public void EnqueueCloseFrame() => _frames.Enqueue(new Frame([], WebSocketMessageType.Close, true));

        public async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (_frames.Count > 0)
            {
                var frame = _frames.Dequeue();
                if (frame.Payload.Length > 0)
                {
                    frame.Payload.CopyTo(buffer.Array!, buffer.Offset);
                }

                if (frame.MessageType == WebSocketMessageType.Close)
                {
                    State = WebSocketState.Closed;
                    _closed.TrySetResult(true);
                }

                return new WebSocketReceiveResult(frame.Payload.Length, frame.MessageType, frame.EndOfMessage);
            }

            await Task.WhenAny(_closed.Task, Task.Delay(Timeout.Infinite, ct));
            return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true);
        }

        public Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken ct)
        {
            SentCount++;
            return Task.CompletedTask;
        }

        public Task CloseAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken ct)
        {
            lock (_closeReasonsGate)
            {
                _closeReasons.Add(statusDescription);
            }

            State = WebSocketState.Closed;
            _closed.TrySetResult(true);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            State = WebSocketState.Closed;
            _closed.TrySetResult(true);
        }

        private sealed record Frame(byte[] Payload, WebSocketMessageType MessageType, bool EndOfMessage);
    }

    internal static string Wamp(string uri, string eventType, string jsonData)
    {
        using var doc = JsonDocument.Parse(jsonData);
        return JsonSerializer.Serialize(new object[]
        {
            8,
            "OnJsonApiEvent",
            new
            {
                uri,
                eventType,
                data = doc.RootElement.Clone()
            }
        });
    }

    internal static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < timeout)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(10);
        }

        if (predicate())
        {
            return;
        }

        throw new TimeoutException("Condition not met in time.");
    }
}
