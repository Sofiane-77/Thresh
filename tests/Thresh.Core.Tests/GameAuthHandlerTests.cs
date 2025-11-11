using System.Net;

using Thresh.Game;

namespace Thresh.Core.Tests;

public class GameAuthHandlerTests
{
    [Fact]
    public async Task SendAsync_rebases_relative_uri_to_live_client_endpoint()
    {
        var capture = new CaptureHandler();
        var sut = new GameAuthHandler { InnerHandler = capture };
        using var invoker = new HttpMessageInvoker(sut);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/liveclientdata/allgamedata", UriKind.Relative));
        _ = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(new Uri("https://127.0.0.1:2999/liveclientdata/allgamedata"), capture.LastRequest!.RequestUri);
    }

    [Fact]
    public async Task SendAsync_throws_for_non_live_client_absolute_uri()
    {
        var capture = new CaptureHandler();
        var sut = new GameAuthHandler { InnerHandler = capture };
        using var invoker = new HttpMessageInvoker(sut);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("https://example.test/liveclientdata/allgamedata"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => invoker.SendAsync(request, CancellationToken.None));
        Assert.Null(capture.LastRequest);
    }

    [Fact]
    public async Task SendAsync_preserves_live_client_absolute_uri()
    {
        var capture = new CaptureHandler();
        var sut = new GameAuthHandler { InnerHandler = capture };
        using var invoker = new HttpMessageInvoker(sut);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("https://127.0.0.1:2999/liveclientdata/allgamedata"));
        _ = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(new Uri("https://127.0.0.1:2999/liveclientdata/allgamedata"), capture.LastRequest!.RequestUri);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
