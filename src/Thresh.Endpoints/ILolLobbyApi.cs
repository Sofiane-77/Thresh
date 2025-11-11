using Thresh.Endpoints.Models;

namespace Thresh.Endpoints;

public interface ILolLobbyApi
{
    Task<LobbyDto?> GetLobbyAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LobbyInvitationDto>?> GetReceivedInvitationsAsync(CancellationToken ct = default);
}
