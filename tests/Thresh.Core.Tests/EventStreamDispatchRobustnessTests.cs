using System.Diagnostics.Metrics;
using System.Text.Json;

using Thresh.Abstractions;
using Thresh.Core.Observability;

using static Thresh.Core.Tests.EventStreamTestDoubles;

namespace Thresh.Core.Tests;

public class EventStreamDispatchRobustnessTests
{
    [Fact]
    public async Task Malformed_payload_increments_parse_failure_and_does_not_crash_stream()
    {
        using var metrics = new ThreshMetrics();
        using var probe = new MetricsProbe();

        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));

        var socket = new ScriptedSocket();
        socket.EnqueueTextMessage("{ definitely-not-json");
        socket.EnqueueTextMessage(Wamp("/ok", "Update", "{\"v\":1}"));

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(socket);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5),
            metrics: metrics);

        var calls = 0;
        using var sub = stream.Subscribe<JsonElement>("/ok", _ => Interlocked.Increment(ref calls));

        await stream.ConnectAsync();
        await WaitUntilAsync(() => calls == 1, TimeSpan.FromSeconds(1));

        Assert.True(probe.Sum("ws.parse.failures.total") >= 1);
        Assert.True(probe.Sum("ws.messages.total") >= 1);
    }

    [Fact]
    public async Task Oversized_message_is_rejected_and_next_valid_message_is_dispatched()
    {
        using var metrics = new ThreshMetrics();
        using var probe = new MetricsProbe();

        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));

        var socket = new ScriptedSocket();
        socket.EnqueueTextMessage(new string('x', 2 * 1024 * 1024 + 100));
        socket.EnqueueTextMessage(Wamp("/ok", "Update", "{\"v\":2}"));

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(socket);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5),
            metrics: metrics);

        var calls = 0;
        using var sub = stream.Subscribe<JsonElement>("/ok", _ => Interlocked.Increment(ref calls));

        await stream.ConnectAsync();
        await WaitUntilAsync(() => calls == 1, TimeSpan.FromSeconds(5));

        Assert.True(probe.Sum("ws.parse.failures.total") >= 1);
    }

    [Fact]
    public async Task Throwing_handlers_are_isolated_and_other_subscribers_still_receive()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));

        var socket = new ScriptedSocket();
        socket.EnqueueTextMessage(Wamp("/safe", "Update", "{\"v\":3}"));

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(socket);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        stream.RawMessage += (_, _) => throw new InvalidOperationException("raw handler failed");
        stream.Message += (_, _) => throw new InvalidOperationException("message handler failed");

        var goodCalls = 0;
        using var badSub = stream.Subscribe("/safe", _ => throw new InvalidOperationException("subscriber failed"));
        using var goodSub = stream.Subscribe<JsonElement>("/safe", _ => Interlocked.Increment(ref goodCalls));

        await stream.ConnectAsync();
        await WaitUntilAsync(() => goodCalls == 1, TimeSpan.FromSeconds(1));

        Assert.Equal(1, goodCalls);
    }

    private sealed class MetricsProbe : IDisposable
    {
        private readonly MeterListener _listener;
        private readonly object _gate = new();
        private readonly Dictionary<string, long> _sum = [];
        private readonly Dictionary<string, List<long>> _events = [];

        public MetricsProbe()
        {
            _listener = new MeterListener();
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == ThreshMetrics.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };

            _listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
            {
                lock (_gate)
                {
                    _sum[instrument.Name] = _sum.TryGetValue(instrument.Name, out var existing) ? existing + measurement : measurement;
                    if (!_events.TryGetValue(instrument.Name, out var list))
                    {
                        list = [];
                        _events[instrument.Name] = list;
                    }
                    list.Add(measurement);
                }
            });

            _listener.Start();
        }

        public long Sum(string metricName)
        {
            lock (_gate)
            {
                return _sum.TryGetValue(metricName, out var total) ? total : 0;
            }
        }

        public IReadOnlyList<long> Events(string metricName)
        {
            lock (_gate)
            {
                return _events.TryGetValue(metricName, out var values) ? values.ToArray() : [];
            }
        }

        public void Dispose() => _listener.Dispose();
    }
}
