using System.Net;

using Microsoft.Extensions.Logging;

using Thresh.Abstractions;
using Thresh.Core.Handlers;

namespace Thresh.Core.Tests;

public class LcuAuthHandlerRefreshTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public async Task SendAsync_fetches_fresh_credentials_for_each_request()
    {
        var watcher = new RotatingWatcher(
            new LcuCredentials(2999, "token-a"),
            new LcuCredentials(2999, "token-b"));

        var capture = new CaptureHandler();
        var sut = new LcuAuthHandler(watcher, _loggerFactory.CreateLogger<LcuAuthHandler>())
        {
            InnerHandler = capture
        };

        using var invoker = new HttpMessageInvoker(sut);
        _ = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri("/one", UriKind.Relative)), CancellationToken.None);
        _ = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri("https://127.0.0.1:2999/two")), CancellationToken.None);

        Assert.Equal(2, watcher.CallCount);
        Assert.Equal(2, capture.AuthorizationValues.Count);
        Assert.NotEqual(capture.AuthorizationValues[0], capture.AuthorizationValues[1]);
    }

    private sealed class RotatingWatcher(params LcuCredentials[] credentials) : ILockfileWatcher
    {
        private readonly Queue<LcuCredentials> _credentials = new(credentials);

        public int CallCount { get; private set; }

        public Task<LcuCredentials> GetCurrentAsync(CancellationToken ct = default)
        {
            CallCount++;
            var next = _credentials.Count > 1 ? _credentials.Dequeue() : _credentials.Peek();
            return Task.FromResult(next);
        }
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public List<string?> AuthorizationValues { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            AuthorizationValues.Add(request.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
