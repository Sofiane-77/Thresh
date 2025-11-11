using System.Net;
using System.Net.Http.Headers;

using Microsoft.Extensions.Logging;

using Thresh.Abstractions;
using Thresh.Core.Handlers;

namespace Thresh.Core.Tests;

public class LcuAuthHandlerTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public async Task SendAsync_relative_uri_is_rebased_and_gets_basic_auth()
    {
        var creds = new LcuCredentials(2999, "secret");
        var watcher = new StubLockfileWatcher(creds);
        var capture = new CaptureHandler();
        var sut = new LcuAuthHandler(watcher, _loggerFactory.CreateLogger<LcuAuthHandler>())
        {
            InnerHandler = capture
        };

        using var invoker = new HttpMessageInvoker(sut);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/lol-summoner/v1/current-summoner", UriKind.Relative));

        _ = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(new Uri("https://127.0.0.1:2999/lol-summoner/v1/current-summoner"), capture.LastRequest!.RequestUri);
        Assert.Equal("Basic", capture.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal(creds.BasicAuthValue, capture.LastRequest.Headers.Authorization?.Parameter);
        Assert.Equal(1, watcher.CallCount);
    }

    [Fact]
    public async Task SendAsync_absolute_https_loopback_uri_on_current_port_is_allowed_and_gets_basic_auth()
    {
        var creds = new LcuCredentials(2999, "secret");
        var watcher = new StubLockfileWatcher(creds);
        var capture = new CaptureHandler();
        var sut = new LcuAuthHandler(watcher, _loggerFactory.CreateLogger<LcuAuthHandler>())
        {
            InnerHandler = capture
        };

        using var invoker = new HttpMessageInvoker(sut);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("https://localhost:2999/lol-gameflow/v1/session"));

        _ = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(new Uri("https://localhost:2999/lol-gameflow/v1/session"), capture.LastRequest!.RequestUri);
        Assert.Equal(new AuthenticationHeaderValue("Basic", creds.BasicAuthValue), capture.LastRequest.Headers.Authorization);
    }

    [Theory]
    [InlineData("https://example.test/api")]
    [InlineData("http://127.0.0.1:2999/lol-gameflow/v1/session")]
    [InlineData("https://127.0.0.1:3000/lol-gameflow/v1/session")]
    [InlineData("https://192.168.1.10:2999/lol-gameflow/v1/session")]
    public async Task SendAsync_unsafe_absolute_uri_is_rejected_and_no_credentials_are_attached(string uri)
    {
        var creds = new LcuCredentials(2999, "secret");
        var watcher = new StubLockfileWatcher(creds);
        var capture = new CaptureHandler();
        var sut = new LcuAuthHandler(watcher, _loggerFactory.CreateLogger<LcuAuthHandler>())
        {
            InnerHandler = capture
        };

        using var invoker = new HttpMessageInvoker(sut);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(uri));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => invoker.SendAsync(request, CancellationToken.None));

        Assert.Contains("Unsafe absolute URI", ex.Message);
        Assert.Contains("Thresh enforces", ex.Message);
        Assert.Null(request.Headers.Authorization);
        Assert.False(capture.WasCalled);
    }

    [Fact]
    public async Task SendAsync_null_request_uri_throws_before_inner_handler()
    {
        var creds = new LcuCredentials(2999, "secret");
        var watcher = new StubLockfileWatcher(creds);
        var capture = new CaptureHandler();
        var sut = new LcuAuthHandler(watcher, _loggerFactory.CreateLogger<LcuAuthHandler>())
        {
            InnerHandler = capture
        };

        using var invoker = new HttpMessageInvoker(sut);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("https://localhost:2999/lol-gameflow/v1/session"));
        request.RequestUri = null;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => invoker.SendAsync(request, CancellationToken.None));

        Assert.Contains("Request URI must be set", ex.Message);
        Assert.False(capture.WasCalled);
    }

    private sealed class StubLockfileWatcher(LcuCredentials creds) : ILockfileWatcher
    {
        public int CallCount { get; private set; }

        public Task<LcuCredentials> GetCurrentAsync(CancellationToken ct = default)
        {
            CallCount++;
            return Task.FromResult(creds);
        }
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public bool WasCalled { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            WasCalled = true;
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
