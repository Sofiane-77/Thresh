using System.Text.Json;

using Thresh.Abstractions;

using static Thresh.Core.Tests.EventStreamTestDoubles;

namespace Thresh.Core.Tests;

public class EventStreamLifecycleTests
{
    [Fact]
    public async Task ConnectAsync_is_idempotent_under_concurrent_calls()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();
        factory.EnqueueSocket(new ScriptedSocket());

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(20), WsMaxBackoff = TimeSpan.FromMilliseconds(20) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        var connects = Enumerable.Range(0, 20).Select(_ => stream.ConnectAsync()).ToArray();
        await Task.WhenAll(connects);

        await WaitUntilAsync(() => factory.ConnectCalls == 1, TimeSpan.FromSeconds(1));
        Assert.Equal(1, factory.ConnectCalls);
    }

    [Fact]
    public async Task WaitUntilConnectedAsync_returns_false_on_timeout()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();
        var neverConnecting = new TaskCompletionSource<IEventStreamSocket>();
        factory.EnqueueFailure(new TimeoutException());

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(200), WsMaxBackoff = TimeSpan.FromMilliseconds(200) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        await stream.ConnectAsync();
        var connected = await stream.WaitUntilConnectedAsync(TimeSpan.FromMilliseconds(50));

        Assert.False(connected);
    }

    [Fact]
    public async Task Reconnects_after_socket_failure()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();
        var first = new ScriptedSocket();
        first.EnqueueCloseFrame();
        var second = new ScriptedSocket();
        factory.EnqueueSocket(first);
        factory.EnqueueSocket(second);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(20) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        var reconnects = 0;
        stream.Reconnected += (_, _) => Interlocked.Increment(ref reconnects);

        await stream.ConnectAsync();

        await WaitUntilAsync(() => factory.ConnectCalls >= 2, TimeSpan.FromSeconds(1));
        Assert.True(reconnects >= 2);
    }

    [Fact]
    public async Task Silence_watchdog_forces_reconnect()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();
        var first = new ScriptedSocket();
        var second = new ScriptedSocket();
        factory.EnqueueSocket(first);
        factory.EnqueueSocket(second);

        var clock = new ManualClock(DateTime.UtcNow);
        var delay = new RecordingDelay(clock);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions
            {
                BaseRetryDelay = TimeSpan.FromMilliseconds(5),
                WsMaxBackoff = TimeSpan.FromMilliseconds(5),
                WsSilenceThreshold = TimeSpan.FromSeconds(2)
            },
            factory,
            delay,
            TimeSpan.FromSeconds(1),
            () => clock.UtcNow,
            _ => 0);

        await stream.ConnectAsync();

        await WaitUntilAsync(() => first.CloseReasons.Contains("silence watchdog"), TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => factory.ConnectCalls >= 2, TimeSpan.FromSeconds(1));

        Assert.Contains("silence watchdog", first.CloseReasons);
    }

    [Fact]
    public async Task Reconnect_backoff_resets_after_successful_connection()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();
        factory.EnqueueFailure(new InvalidOperationException("boom"));
        var second = new ScriptedSocket();
        second.EnqueueCloseFrame();
        var third = new ScriptedSocket();
        factory.EnqueueSocket(second);
        factory.EnqueueSocket(third);

        var clock = new ManualClock(DateTime.UtcNow);
        var delay = new RecordingDelay(clock);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions
            {
                BaseRetryDelay = TimeSpan.FromMilliseconds(100),
                WsMaxBackoff = TimeSpan.FromMilliseconds(1000),
                WsSilenceThreshold = TimeSpan.FromHours(1)
            },
            factory,
            delay,
            TimeSpan.FromHours(1),
            () => clock.UtcNow,
            _ => 0);

        await stream.ConnectAsync();

        await WaitUntilAsync(() => delay.Calls.Count(d => d <= TimeSpan.FromMilliseconds(500)) >= 2, TimeSpan.FromSeconds(1));
        var reconnectDelays = delay.Calls.Where(d => d <= TimeSpan.FromMilliseconds(500)).Take(2).ToArray();

        Assert.Equal(TimeSpan.FromMilliseconds(100), reconnectDelays[0]);
        Assert.Equal(TimeSpan.FromMilliseconds(100), reconnectDelays[1]);
    }

    [Fact]
    public async Task Reconnect_does_not_duplicate_subscriptions_or_dispatch()
    {
        var watcher = new StaticWatcher(new LcuCredentials(2999, "token"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));
        var factory = new QueueSocketFactory();

        var first = new ScriptedSocket();
        first.EnqueueTextMessage(Wamp("/lol-test/v1/foo", "Update", "{\"value\":1}"));
        first.EnqueueCloseFrame();

        var second = new ScriptedSocket();
        second.EnqueueTextMessage(Wamp("/lol-test/v1/foo", "Update", "{\"value\":2}"));

        factory.EnqueueSocket(first);
        factory.EnqueueSocket(second);

        await using var stream = CreateEventStream(
            watcher,
            api,
            new ThreshOptions { BaseRetryDelay = TimeSpan.FromMilliseconds(10), WsMaxBackoff = TimeSpan.FromMilliseconds(10) },
            factory,
            new RecordingDelay(),
            TimeSpan.FromSeconds(5));

        var calls = 0;
        using var sub = stream.Subscribe<JsonElement>("/lol-test/v1/foo", _ => Interlocked.Increment(ref calls));

        await stream.ConnectAsync();

        await WaitUntilAsync(() => calls == 2, TimeSpan.FromSeconds(1));
        await Task.Delay(50);

        Assert.Equal(2, calls);
    }
}
