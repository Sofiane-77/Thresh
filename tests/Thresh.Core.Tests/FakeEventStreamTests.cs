using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using Thresh.Abstractions;

namespace Thresh.Core.Tests;

public class FakeEventStreamTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public async Task ConnectAsync_marks_connected_and_signals_waiters()
    {
        await using var stream = new FakeEventStream(_loggerFactory);
        var reconnected = 0;
        stream.Reconnected += (_, _) => reconnected++;

        await stream.ConnectAsync();
        var ok = await stream.WaitUntilConnectedAsync(TimeSpan.FromMilliseconds(100));

        Assert.True(ok);
        Assert.True(stream.IsConnected);
        Assert.Equal(1, reconnected);
    }

    [Fact]
    public async Task Publish_dispatches_raw_message_envelope_and_typed_payload()
    {
        await using var stream = new FakeEventStream(_loggerFactory);

        string? raw = null;
        LeagueEventEnvelope? seenEnvelope = null;
        string? phase = null;

        stream.RawMessage += (_, message) => raw = message;
        stream.Message += (_, envelope) => seenEnvelope = envelope;
        using var sub = stream.Subscribe<JsonElement>("/lol-gameflow/v1/session", d => phase = d.GetProperty("phase").GetString());

        stream.Publish(Envelope("/lol-gameflow/v1/session", "{\"phase\":\"ReadyCheck\"}"));

        Assert.NotNull(raw);
        Assert.Contains("OnJsonApiEvent", raw);
        Assert.NotNull(seenEnvelope);
        Assert.Equal("/lol-gameflow/v1/session", seenEnvelope!.Uri);
        Assert.Equal("ReadyCheck", phase);
        Assert.NotNull(stream.LastMessageUtc);
    }

    [Fact]
    public async Task Dispose_of_subscription_stops_receiving_events()
    {
        await using var stream = new FakeEventStream(_loggerFactory);
        var calls = 0;

        var sub = stream.Subscribe("/lol-test/v1/foo", _ => calls++);
        stream.Publish(Envelope("/lol-test/v1/foo", "{}"));
        sub.Dispose();
        stream.Publish(Envelope("/lol-test/v1/foo", "{}"));

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Regex_subscription_matches_uri()
    {
        await using var stream = new FakeEventStream(_loggerFactory);
        var calls = 0;

        using var sub = stream.Subscribe(new Regex("^/lol-chat/v1/.*", RegexOptions.IgnoreCase), _ => calls++);

        stream.Publish(Envelope("/lol-chat/v1/me", "{}"));
        stream.Publish(Envelope("/lol-gameflow/v1/session", "{}"));

        Assert.Equal(1, calls);
    }

    private static LeagueEventEnvelope Envelope(string uri, string json)
    {
        using var doc = JsonDocument.Parse(json);
        return new LeagueEventEnvelope
        {
            Uri = uri,
            EventType = "Update",
            Data = doc.RootElement.Clone()
        };
    }
}
