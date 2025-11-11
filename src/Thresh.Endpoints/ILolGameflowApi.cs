using Thresh.Endpoints.Models;

namespace Thresh.Endpoints;

public interface ILolGameflowApi
{
    Task<GameflowSessionDto?> GetSessionAsync(CancellationToken ct = default);
    Task<string?> GetPhaseAsync(CancellationToken ct = default);
}
