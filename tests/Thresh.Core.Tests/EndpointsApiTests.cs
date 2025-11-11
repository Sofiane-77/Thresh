using System.Net.Http;

using Microsoft.Extensions.DependencyInjection;

using Thresh.Abstractions;
using Thresh.Endpoints;

namespace Thresh.Core.Tests;

public class EndpointsApiTests
{
    [Fact]
    public async Task SummonerApi_get_by_puuid_escapes_path_segment()
    {
        var http = new StubLcuHttpClient();
        var sut = new LolSummonerApi(http);

        _ = await sut.GetByPuuidAsync("puuid/with space", CancellationToken.None);

        Assert.Equal("/lol-summoner/v2/summoners/puuid/puuid%2Fwith%20space", http.LastPath);
    }

    [Fact]
    public async Task SummonerApi_get_by_puuid_rejects_blank_input()
    {
        var http = new StubLcuHttpClient();
        var sut = new LolSummonerApi(http);

        await Assert.ThrowsAsync<ArgumentException>(() => sut.GetByPuuidAsync("   ", CancellationToken.None));
        Assert.Null(http.LastPath);
    }

    [Fact]
    public async Task GameflowApi_uses_expected_paths()
    {
        var http = new StubLcuHttpClient();
        var sut = new LolGameflowApi(http);

        _ = await sut.GetSessionAsync(CancellationToken.None);
        Assert.Equal("/lol-gameflow/v1/session", http.LastPath);

        _ = await sut.GetPhaseAsync(CancellationToken.None);
        Assert.Equal("/lol-gameflow/v1/gameflow-phase", http.LastPath);
    }

    [Fact]
    public async Task ChampSelectApi_returns_pickable_champion_ids()
    {
        var http = new StubLcuHttpClient();
        http.Register("/lol-champ-select/v1/pickable-champion-ids", new long[] { 1, 2, 3 });
        var sut = new LolChampSelectApi(http);

        var ids = await sut.GetPickableChampionIdsAsync(CancellationToken.None);

        Assert.Equal("/lol-champ-select/v1/pickable-champion-ids", http.LastPath);
        Assert.Equal(new long[] { 1, 2, 3 }, ids);
    }

    [Fact]
    public async Task LobbyApi_uses_expected_paths()
    {
        var http = new StubLcuHttpClient();
        var sut = new LolLobbyApi(http);

        _ = await sut.GetLobbyAsync(CancellationToken.None);
        Assert.Equal("/lol-lobby/v2/lobby", http.LastPath);

        _ = await sut.GetReceivedInvitationsAsync(CancellationToken.None);
        Assert.Equal("/lol-lobby/v2/received-invitations", http.LastPath);
    }

    [Fact]
    public void AddThreshEndpoints_registers_all_endpoint_groups()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILcuHttpClient, StubLcuHttpClient>();
        services.AddThreshEndpoints();

        using var sp = services.BuildServiceProvider();

        Assert.NotNull(sp.GetService<ILolSummonerApi>());
        Assert.NotNull(sp.GetService<ILolGameflowApi>());
        Assert.NotNull(sp.GetService<ILolChampSelectApi>());
        Assert.NotNull(sp.GetService<ILolLobbyApi>());
    }

    private sealed class StubLcuHttpClient : ILcuHttpClient
    {
        private readonly Dictionary<string, object?> _responses = new(StringComparer.Ordinal);

        public string? LastPath { get; private set; }

        public void Register<T>(string path, T response)
        {
            _responses[path] = response;
        }

        public Task<T?> GetAsync<T>(string path, CancellationToken ct = default)
        {
            LastPath = path;
            if (_responses.TryGetValue(path, out var value))
            {
                return Task.FromResult((T?)value);
            }

            return Task.FromResult(default(T));
        }

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct = default)
            => throw new NotSupportedException();
    }
}
