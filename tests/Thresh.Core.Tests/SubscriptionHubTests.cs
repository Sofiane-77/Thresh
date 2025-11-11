using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using Thresh.Abstractions;
using Thresh.Core.Subscriptions;

namespace Thresh.Core.Tests;

public class SubscriptionHubTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public void Disposed_subscription_stops_future_callbacks()
    {
        var hub = new SubscriptionHub(_loggerFactory.CreateLogger("subs"));
        var calls = 0;

        var token = hub.Subscribe("/lol-test/v1/foo", _ => calls++);

        hub.Dispatch(Envelope("/lol-test/v1/foo", "{}"));
        token.Dispose();
        hub.Dispatch(Envelope("/lol-test/v1/foo", "{}"));

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Exact_and_regex_subscribers_can_coexist()
    {
        var hub = new SubscriptionHub(_loggerFactory.CreateLogger("subs"));
        var exact = 0;
        var regex = 0;

        using var e = hub.Subscribe("/lol-chat/v1/me", _ => exact++);
        using var r = hub.Subscribe(new Regex("^/lol-chat/v1/.*", RegexOptions.IgnoreCase), _ => regex++);

        hub.Dispatch(Envelope("/lol-chat/v1/me", "{}"));

        Assert.Equal(1, exact);
        Assert.Equal(1, regex);
    }

    [Fact]
    public void Multiple_subscribers_on_same_uri_all_receive_event()
    {
        var hub = new SubscriptionHub(_loggerFactory.CreateLogger("subs"));
        var a = 0;
        var b = 0;

        using var s1 = hub.Subscribe("/same", _ => a++);
        using var s2 = hub.Subscribe("/same", _ => b++);

        hub.Dispatch(Envelope("/same", "{}"));

        Assert.Equal(1, a);
        Assert.Equal(1, b);
    }

    [Fact]
    public void Typed_deserialization_failure_does_not_break_unrelated_subscribers()
    {
        var hub = new SubscriptionHub(_loggerFactory.CreateLogger("subs"));
        var ok = 0;

        using var bad = hub.Subscribe<int>("/x", _ => { });
        using var good = hub.Subscribe("/x", _ => ok++);

        hub.Dispatch(Envelope("/x", "{\"notAnInt\":true}"));

        Assert.Equal(1, ok);
    }

    [Fact]
    public void Exact_uri_matching_is_case_insensitive()
    {
        var hub = new SubscriptionHub(_loggerFactory.CreateLogger("subs"));
        var calls = 0;

        using var sub = hub.Subscribe("/LOL-TEST/V1/FOO", _ => calls++);

        hub.Dispatch(Envelope("/lol-test/v1/foo", "{}"));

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
