using Thresh.Abstractions;
using Thresh.Endpoints.Models;

namespace Thresh.Endpoints;

public sealed class LolGameflowApi(ILcuHttpClient http) : ILolGameflowApi
{
    public Task<GameflowSessionDto?> GetSessionAsync(CancellationToken ct = default)
        => http.GetAsync<GameflowSessionDto>("/lol-gameflow/v1/session", ct);

    public Task<string?> GetPhaseAsync(CancellationToken ct = default)
        => http.GetAsync<string>("/lol-gameflow/v1/gameflow-phase", ct);
}
