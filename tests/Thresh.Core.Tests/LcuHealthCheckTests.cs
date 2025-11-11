using Microsoft.Extensions.Diagnostics.HealthChecks;

using Thresh.Abstractions;
using Thresh.HealthChecks;

namespace Thresh.Core.Tests;

public class LcuHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_returns_healthy_when_lcu_call_succeeds()
    {
        var http = new SuccessfulLcuHttpClient();
        var sut = new LcuHealthCheck(http);

        var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal("LCU reachable", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_returns_unhealthy_when_lcu_call_fails()
    {
        var error = new HttpRequestException("offline");
        var http = new FailingLcuHttpClient(error);
        var sut = new LcuHealthCheck(http);

        var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("LCU not reachable", result.Description);
        Assert.Same(error, result.Exception);
    }

    private sealed class SuccessfulLcuHttpClient : ILcuHttpClient
    {
        public Task<T?> GetAsync<T>(string path, CancellationToken ct = default)
            => Task.FromResult(default(T));

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct = default)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
    }

    private sealed class FailingLcuHttpClient(Exception error) : ILcuHttpClient
    {
        public Task<T?> GetAsync<T>(string path, CancellationToken ct = default)
            => Task.FromException<T?>(error);

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct = default)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
    }
}
