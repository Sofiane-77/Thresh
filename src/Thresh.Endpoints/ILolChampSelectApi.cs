using Thresh.Endpoints.Models;

namespace Thresh.Endpoints;

public interface ILolChampSelectApi
{
    Task<ChampSelectSessionDto?> GetSessionAsync(CancellationToken ct = default);
    Task<IReadOnlyList<long>?> GetPickableChampionIdsAsync(CancellationToken ct = default);
}
