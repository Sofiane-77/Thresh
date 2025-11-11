using Thresh.Abstractions;
using Thresh.Endpoints.Models;

namespace Thresh.Endpoints;

public sealed class LolChampSelectApi(ILcuHttpClient http) : ILolChampSelectApi
{
    public Task<ChampSelectSessionDto?> GetSessionAsync(CancellationToken ct = default)
        => http.GetAsync<ChampSelectSessionDto>("/lol-champ-select/v1/session", ct);

    public async Task<IReadOnlyList<long>?> GetPickableChampionIdsAsync(CancellationToken ct = default)
        => await http.GetAsync<long[]>("/lol-champ-select/v1/pickable-champion-ids", ct);
}
