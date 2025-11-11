using Microsoft.Extensions.Logging;

using Thresh.Abstractions;
using Thresh.Hosting;

namespace Thresh.Core.Tests;

public class ThreshHostedServiceTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public async Task StartAsync_connects_event_stream()
    {
        await using var stream = new RecordingEventStream();
        var sut = new ThreshHostedService(stream, _loggerFactory.CreateLogger<ThreshHostedService>());

        await sut.StartAsync(CancellationToken.None);

        Assert.Equal(1, stream.ConnectCalls);
    }

    [Fact]
    public async Task StopAsync_disposes_event_stream()
    {
        await using var stream = new RecordingEventStream();
        var sut = new ThreshHostedService(stream, _loggerFactory.CreateLogger<ThreshHostedService>());

        await sut.StopAsync(CancellationToken.None);

        Assert.Equal(1, stream.DisposeCalls);
    }

    private sealed class RecordingEventStream : IEventStream
    {
        public int ConnectCalls { get; private set; }
        public int DisposeCalls { get; private set; }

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
            => Task.FromResult(false);

        public IDisposable Subscribe(string uri, Action<LeagueEventEnvelope> onEvent) => Noop.Instance;

        public IDisposable Subscribe(System.Text.RegularExpressions.Regex uriPattern, Action<LeagueEventEnvelope> onEvent) => Noop.Instance;

        public IDisposable Subscribe<T>(string uri, Action<T> onData, bool withSnapshot = false) => Noop.Instance;

        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            return ValueTask.CompletedTask;
        }

        private sealed class Noop : IDisposable
        {
            public static readonly Noop Instance = new();
            public void Dispose() { }
        }
    }
}
