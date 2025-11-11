using System.Text.Json;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

using Microsoft.Extensions.DependencyInjection;

using Thresh.Abstractions;
using Thresh.Extensions;

// Deterministic benchmarks run by default.
// Set THRESH_BENCH_LIVE=1 to include the optional live-client benchmark group.
var includeLiveValue = Environment.GetEnvironmentVariable("THRESH_BENCH_LIVE");
var includeLive = string.Equals(includeLiveValue, "1", StringComparison.Ordinal)
    || string.Equals(includeLiveValue, "true", StringComparison.OrdinalIgnoreCase);

var benchmarkTypes = includeLive
    ? new[] { typeof(DeterministicJsonAndRequestBenchmarks), typeof(OptionalLiveLcuBenchmarks) }
    : new[] { typeof(DeterministicJsonAndRequestBenchmarks) };

// Determine if we need interactive selection
var hasCliArgs = args.Length > 0;
var singleBenchmarkOnly = benchmarkTypes.Length == 1;

Console.WriteLine("╔════════════════════════════════════════════════════════════╗");
Console.WriteLine("║         Thresh Benchmark Suite — Performance Profiler      ║");
Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
Console.WriteLine();

// Display what's available
if (includeLive)
{
    Console.WriteLine("✓ Benchmark groups: Deterministic + Live (opt-in enabled)");
}
else
{
    Console.WriteLine("✓ Benchmark group: Deterministic only");
    Console.WriteLine("  Tip: Enable live benchmarks with: THRESH_BENCH_LIVE=1");
}

Console.WriteLine();

// If only one benchmark group and no explicit CLI args, auto-run it directly.
if (singleBenchmarkOnly && !hasCliArgs)
{
    Console.WriteLine("Running deterministic benchmarks...");
    Console.WriteLine();
    BenchmarkRunner.Run<DeterministicJsonAndRequestBenchmarks>();
}
else
{
    // Interactive selection or explicit filter provided
    if (hasCliArgs)
    {
        Console.WriteLine("Using provided benchmark filter(s).");
    }
    else
    {
        Console.WriteLine("Multiple benchmark groups available — select from the menu below.");
    }
    Console.WriteLine();
    
    BenchmarkSwitcher.FromTypes(benchmarkTypes).Run(args);
}

[MemoryDiagnoser]
public class DeterministicJsonAndRequestBenchmarks
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string SummonerJson =
        "{\"displayName\":\"Thresh\",\"puuid\":\"puuid-123\",\"summonerId\":7,\"accountId\":9,\"xpSinceLastLevel\":42}";

    private static readonly string EventEnvelopeJson =
        "{\"uri\":\"/lol-gameflow/v1/session\",\"eventType\":\"Update\",\"data\":{\"phase\":\"InProgress\"}}";

    [Benchmark(Description = "Deterministic: deserialize summoner payload into DTO")]
    public SummonerBenchDto? DeserializeSummonerPayload()
        => JsonSerializer.Deserialize<SummonerBenchDto>(SummonerJson, JsonOptions);

    [Benchmark(Description = "Deterministic: deserialize OnJsonApi event envelope")]
    public LeagueEventEnvelope? DeserializeEventEnvelope()
        => JsonSerializer.Deserialize<LeagueEventEnvelope>(EventEnvelopeJson, JsonOptions);

    [Benchmark(Description = "Deterministic: create relative HttpRequestMessage for LCU path")]
    public HttpRequestMessage CreateRelativeRequest()
        => new(HttpMethod.Get, new Uri("/lol-gameflow/v1/session", UriKind.Relative));

    public sealed class SummonerBenchDto
    {
        public string? DisplayName { get; init; }
        public string? Puuid { get; init; }
        public long? SummonerId { get; init; }
        public long? AccountId { get; init; }
        public long? XpSinceLastLevel { get; init; }
    }
}

[MemoryDiagnoser]
public class OptionalLiveLcuBenchmarks
{
    private ServiceProvider _provider = default!;
    private ILcuHttpClient _api = default!;

    [GlobalSetup]
    public void Setup()
    {
        _provider = new ServiceCollection()
            .AddLogging()
            .AddThresh(o =>
            {
                o.AcceptSelfSignedCertificates = true;
                o.HttpTimeout = TimeSpan.FromSeconds(3);
            })
            .BuildServiceProvider();

        _api = _provider.GetRequiredService<ILcuHttpClient>();
    }

    [GlobalCleanup]
    public void Cleanup() => _provider.Dispose();

    [Benchmark(Description = "LIVE (opt-in): GET /lol-gameflow/v1/session status against running client")]
    public async Task<int> LiveGetGameflowSessionStatusCode()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/lol-gameflow/v1/session");
        using var response = await _api.SendAsync(request);
        return (int)response.StatusCode;
    }
}
