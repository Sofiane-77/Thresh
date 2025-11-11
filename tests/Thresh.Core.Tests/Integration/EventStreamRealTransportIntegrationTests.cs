using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Thresh.Abstractions;
using Thresh.Core;
using Thresh.Core.Observability;

using static Thresh.Core.Tests.EventStreamTestDoubles;

namespace Thresh.Core.Tests.Integration;

[Trait("Category", "Integration")]
public class EventStreamRealTransportIntegrationTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [IntegrationFact]
    public async Task Real_transport_processes_fragmented_message_and_disconnects_cleanly()
    {
        await using var server = new LocalWebSocketTestServer();
        var subscribeFrames = new List<string>();

        server.EnqueueSession(async socket =>
        {
            subscribeFrames.Add(await LocalWebSocketTestServer.ReceiveTextAsync(socket, CancellationToken.None));

            var payload = Wamp("/lol-test/v1/foo", "Update", "{\"value\":42}");
            var split = payload.Length / 2;
            await LocalWebSocketTestServer.SendTextAsync(socket, payload[..split], endOfMessage: false, CancellationToken.None);
            await LocalWebSocketTestServer.SendTextAsync(socket, payload[split..], endOfMessage: true, CancellationToken.None);
            await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
        });

        var watcher = new StaticWatcher(new LcuCredentials(server.Port, "token", "http"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));

        using var metrics = new ThreshMetrics();
        await using var stream = new EventStream(
            watcher,
            api,
            Options.Create(new ThreshOptions
            {
                BaseRetryDelay = TimeSpan.FromMilliseconds(50),
                WsMaxBackoff = TimeSpan.FromMilliseconds(100),
                WsSilenceThreshold = TimeSpan.FromSeconds(30)
            }),
            _loggerFactory.CreateLogger<EventStream>(),
            metrics,
            _loggerFactory);

        var values = new List<int>();
        using var sub = stream.Subscribe<JsonElement>("/lol-test/v1/foo", data => values.Add(data.GetProperty("value").GetInt32()));

        await stream.ConnectAsync();
        await WaitUntilAsync(() => values.Count == 1, TimeSpan.FromSeconds(5));
        await stream.DisposeAsync();

        Assert.Contains("OnJsonApiEvent", subscribeFrames.Single());
        Assert.Equal([42], values);
    }

    [IntegrationFact]
    public async Task Real_transport_reconnect_sequence_matches_deterministic_assumptions()
    {
        await using var server = new LocalWebSocketTestServer();

        server.EnqueueSession(async socket =>
        {
            _ = await LocalWebSocketTestServer.ReceiveTextAsync(socket, CancellationToken.None);
            await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "first-close", CancellationToken.None);
        });

        server.EnqueueSession(async socket =>
        {
            _ = await LocalWebSocketTestServer.ReceiveTextAsync(socket, CancellationToken.None);
            await LocalWebSocketTestServer.SendTextAsync(socket, Wamp("/lol-test/v1/foo", "Update", "{\"value\":7}"), endOfMessage: true, CancellationToken.None);
            await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "second-close", CancellationToken.None);
        });

        var watcher = new StaticWatcher(new LcuCredentials(server.Port, "token", "http"));
        var api = new DelegatingLcuHttpClient((_, _) => Task.FromResult<object?>(null));

        using var metrics = new ThreshMetrics();
        await using var stream = new EventStream(
            watcher,
            api,
            Options.Create(new ThreshOptions
            {
                BaseRetryDelay = TimeSpan.FromMilliseconds(50),
                WsMaxBackoff = TimeSpan.FromMilliseconds(100),
                WsSilenceThreshold = TimeSpan.FromSeconds(30)
            }),
            _loggerFactory.CreateLogger<EventStream>(),
            metrics,
            _loggerFactory);

        var reconnects = 0;
        var values = new List<int>();
        stream.Reconnected += (_, _) => Interlocked.Increment(ref reconnects);
        using var sub = stream.Subscribe<JsonElement>("/lol-test/v1/foo", data => values.Add(data.GetProperty("value").GetInt32()));

        await stream.ConnectAsync();
        await WaitUntilAsync(() => values.Count == 1, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => reconnects >= 2, TimeSpan.FromSeconds(5));
        await stream.DisposeAsync();

        Assert.Equal([7], values);
        Assert.True(reconnects >= 2, "Expected reconnect to occur after first server-side disconnect.");
    }
}
