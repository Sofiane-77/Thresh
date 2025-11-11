using System.Net;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using Thresh.Core;
using Thresh.Core.Observability;

namespace Thresh.Core.Tests;

public class LcuHttpClientTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public async Task GetAsync_success_response_deserializes_payload()
    {
        var handler = new StubHandler((_, _) =>
        {
            var content = new StringContent("{\"displayName\":\"Thresh\"}", Encoding.UTF8, "application/json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        using var metrics = new ThreshMetrics();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://127.0.0.1:2999") };
        var sut = new LcuHttpClient(http, _loggerFactory.CreateLogger<LcuHttpClient>(), metrics);

        var result = await sut.GetAsync<SummonerDto>("/lol-summoner/v1/current-summoner");

        Assert.NotNull(result);
        Assert.Equal("Thresh", result!.DisplayName);
    }

    [Fact]
    public async Task GetAsync_empty_content_returns_default()
    {
        var handler = new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                Content = new ByteArrayContent(Array.Empty<byte>())
            }));

        using var metrics = new ThreshMetrics();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://127.0.0.1:2999") };
        var sut = new LcuHttpClient(http, _loggerFactory.CreateLogger<LcuHttpClient>(), metrics);

        var result = await sut.GetAsync<SummonerDto>("/lol-summoner/v1/current-summoner");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_non_success_status_throws()
    {
        var handler = new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"error\":\"bad request\"}", Encoding.UTF8, "application/json")
            }));

        using var metrics = new ThreshMetrics();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://127.0.0.1:2999") };
        var sut = new LcuHttpClient(http, _loggerFactory.CreateLogger<LcuHttpClient>(), metrics);

        await Assert.ThrowsAsync<HttpRequestException>(() => sut.GetAsync<SummonerDto>("/lol-summoner/v1/current-summoner"));
    }

    private sealed class SummonerDto
    {
        public string? DisplayName { get; set; }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> impl) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => impl(request, cancellationToken);
    }
}
