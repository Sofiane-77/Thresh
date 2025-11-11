using System.Text.Json;
using System.Text.RegularExpressions;

using Thresh.Abstractions;

namespace Thresh.Core.Tests;

public class IEventStreamExtensionsTests
{
    [Fact]
    public async Task ConnectAndWaitAsync_calls_connect_then_wait_and_returns_result()
    {
        var stream = new RecordingEventStream(waitResult: true);

        var ok = await stream.ConnectAndWaitAsync(TimeSpan.FromMilliseconds(10));

        Assert.True(ok);
        Assert.Equal(1, stream.ConnectCalls);
        Assert.Equal(1, stream.WaitCalls);
        Assert.True(stream.ConnectCalledBeforeWait);
    }

    private sealed class RecordingEventStream(bool waitResult) : IEventStream
    {
        public int ConnectCalls { get; private set; }
        public int WaitCalls { get; private set; }
        public bool ConnectCalledBeforeWait { get; private set; }

        public event EventHandler<string>? RawMessage;
        public event EventHandler<LeagueEventEnvelope>? Message;
        public event EventHandler? Reconnected;

        public DateTimeOffset? LastMessageUtc => null;
        public bool IsConnected => false;

        public Task ConnectAsync(CancellationToken ct = default)
        {
            ConnectCalls++;
            return Task.CompletedTask;
        }

        public Task<bool> WaitUntilConnectedAsync(TimeSpan timeout, CancellationToken ct = default)
        {
            WaitCalls++;
            ConnectCalledBeforeWait = ConnectCalls > 0;
            return Task.FromResult(waitResult);
        }

        public IDisposable Subscribe(string uri, Action<LeagueEventEnvelope> onEvent) => EmptyDisposable.Instance;

        public IDisposable Subscribe(Regex uriPattern, Action<LeagueEventEnvelope> onEvent) => EmptyDisposable.Instance;

        public IDisposable Subscribe<T>(string uri, Action<T> onData, bool withSnapshot = false) => EmptyDisposable.Instance;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class EmptyDisposable : IDisposable
        {
            public static readonly EmptyDisposable Instance = new();
            public void Dispose() { }
        }
    }
}
