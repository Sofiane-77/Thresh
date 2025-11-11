using System.Diagnostics.Metrics;

using Thresh.Abstractions;
using Thresh.Core.Observability;

using static Thresh.Core.Tests.EventStreamTestDoubles;

namespace Thresh.Core.Tests;

public class EventStreamObservabilityTests
{
    [Fact]
    public async Task Connection_metrics_track_connect_disconnect_and_reconnects()
    {
        using var metrics = new ThreshMetrics();
        using var probe = new MetricsProbe();

        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));

        var first = new ScriptedSocket();
        first.EnqueueCloseFrame();
        var second = new ScriptedSocket();

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(first);
        factory.EnqueueSocket(second);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5),
            metrics: metrics);

        await stream.ConnectAsync();
        await WaitUntilAsync(() => factory.ConnectCalls >= 2, TimeSpan.FromSeconds(1));

        await stream.DisposeAsync();

        Assert.True(probe.Sum("ws.reconnects.total") >= 2);
        var connectionEvents = probe.Events("ws.connections.active");
        Assert.Contains(1, connectionEvents);
        Assert.Contains(-1, connectionEvents);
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
