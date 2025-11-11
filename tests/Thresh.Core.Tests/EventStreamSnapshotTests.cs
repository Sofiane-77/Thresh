using System.Text.Json;

using Thresh.Abstractions;

using static Thresh.Core.Tests.EventStreamTestDoubles;

namespace Thresh.Core.Tests;

public class EventStreamSnapshotTests
{
    [Fact]
    public async Task Subscribe_with_snapshot_fetches_exactly_once()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var apiCalls = 0;
        var api = new DelegatingLcuHttpClient((_, _) =>
        {
            Interlocked.Increment(ref apiCalls);
            return Task.FromResult<object?>(new JsonElement());
        });

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(new ScriptedSocket());

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions(),
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        using var sub = stream.Subscribe<JsonElement>("/snap", _ => { }, withSnapshot: true);
        await WaitUntilAsync(() => apiCalls == 1, TimeSpan.FromSeconds(1));

        Assert.Equal(1, apiCalls);
    }

    [Fact]
    public async Task Snapshot_non_null_value_invokes_callback_once()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(42));
        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(new ScriptedSocket());

        await using var stream = CreateEventStream(watcher, api, new ThreshOptions(), factory, new RecordingDelay(), TimeSpan.FromSeconds(5));

        var calls = 0;
        using var sub = stream.Subscribe<int>("/snap", _ => Interlocked.Increment(ref calls), withSnapshot: true);

        await WaitUntilAsync(() => calls == 1, TimeSpan.FromSeconds(1));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Snapshot_null_value_does_not_invoke_callback()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(new ScriptedSocket());

        await using var stream = CreateEventStream(watcher, api, new ThreshOptions(), factory, new RecordingDelay(), TimeSpan.FromSeconds(5));

        var calls = 0;
        using var sub = stream.Subscribe<int?>("/snap", _ => Interlocked.Increment(ref calls), withSnapshot: true);

        await Task.Delay(50);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Snapshot_failure_does_not_block_later_live_dispatch()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromException<object?>(new HttpRequestException("snapshot failed")));

        var socket = new ScriptedSocket();
        socket.EnqueueTextMessage(Wamp("/lol-gameflow/v1/session", "Update", "{\"phase\":\"ReadyCheck\"}"));

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(socket);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        string? phase = null;
        using var sub = stream.Subscribe<JsonElement>("/lol-gameflow/v1/session", d => phase = d.GetProperty("phase").GetString(), withSnapshot: true);

        await stream.ConnectAsync();
        await WaitUntilAsync(() => phase == "ReadyCheck", TimeSpan.FromSeconds(5));

        Assert.Equal("ReadyCheck", phase);
    }

    [Fact]
    public async Task Snapshot_failure_does_not_break_unrelated_subscribers()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((path, _) =>
        {
            if (path == "/broken")
            {
                return Task.FromException<object?>(new InvalidOperationException("broken snapshot"));
            }

            return Task.FromResult<object?>(null);
        });

        var socket = new ScriptedSocket();
        socket.EnqueueTextMessage(Wamp("/ok", "Update", "{\"id\":1}"));

        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(socket);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        var okCalls = 0;
        using var broken = stream.Subscribe<int>("/broken", _ => { }, withSnapshot: true);
        using var ok = stream.Subscribe<JsonElement>("/ok", _ => Interlocked.Increment(ref okCalls));

        await stream.ConnectAsync();
        await WaitUntilAsync(() => okCalls == 1, TimeSpan.FromSeconds(5));

        Assert.Equal(1, okCalls);
    }
}
