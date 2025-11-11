using System.Net;

using Microsoft.Extensions.Logging;

using Polly.CircuitBreaker;

using Thresh.Abstractions;
using Thresh.Core.Http;

namespace Thresh.Core.Tests;

public class PollyPoliciesTests
{
    private static readonly ILoggerFactory _loggerFactory = LoggerFactory.Create(_ => { });

    [Fact]
    public async Task Pipeline_retries_transient_failures_then_succeeds()
    {
        var opts = new ThreshOptions
        {
            MaxRetryAttempts = 2,
            CircuitMinimumThroughput = 100,
            CircuitSamplingDuration = TimeSpan.FromSeconds(10),
            CircuitBreakDuration = TimeSpan.FromSeconds(10)
        };

        var pipeline = PollyPolicies.CreateHttpPipeline(opts, _loggerFactory.CreateLogger("polly-tests"));

        var calls = 0;
        var response = await pipeline.ExecuteAsync(ct =>
        {
            calls++;
            if (calls < 3)
            {
                return ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            return ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }, CancellationToken.None);

        Assert.Equal(3, calls);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Pipeline_does_not_retry_non_transient_status_codes()
    {
        var opts = new ThreshOptions
        {
            MaxRetryAttempts = 3,
            CircuitMinimumThroughput = 100,
            CircuitSamplingDuration = TimeSpan.FromSeconds(10),
            CircuitBreakDuration = TimeSpan.FromSeconds(10)
        };

        var pipeline = PollyPolicies.CreateHttpPipeline(opts, _loggerFactory.CreateLogger("polly-tests"));

        var calls = 0;
        var response = await pipeline.ExecuteAsync(ct =>
        {
            calls++;
            return ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
        }, CancellationToken.None);

        Assert.Equal(1, calls);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pipeline_opens_circuit_after_threshold_and_short_circuits_subsequent_calls()
    {
        var opts = new ThreshOptions
        {
            MaxRetryAttempts = 0,
            CircuitMinimumThroughput = 2,
            CircuitFailureRatio = 0.5,
            CircuitSamplingDuration = TimeSpan.FromSeconds(30),
            CircuitBreakDuration = TimeSpan.FromSeconds(5)
        };

        var pipeline = PollyPolicies.CreateHttpPipeline(opts, _loggerFactory.CreateLogger("polly-tests"));

        _ = await pipeline.ExecuteAsync(ct =>
            ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)), CancellationToken.None);

        _ = await pipeline.ExecuteAsync(ct =>
            ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)), CancellationToken.None);

        await Assert.ThrowsAsync<BrokenCircuitException>(() =>
            pipeline.ExecuteAsync(ct => ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.OK)), CancellationToken.None).AsTask());
    }
}
