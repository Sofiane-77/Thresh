using Thresh.Abstractions;
using Thresh.Endpoints.Models;

namespace Thresh.Endpoints;

public sealed class LolLobbyApi(ILcuHttpClient http) : ILolLobbyApi
{
    public Task<LobbyDto?> GetLobbyAsync(CancellationToken ct = default)
        => http.GetAsync<LobbyDto>("/lol-lobby/v2/lobby", ct);

    public async Task<IReadOnlyList<LobbyInvitationDto>?> GetReceivedInvitationsAsync(CancellationToken ct = default)
        => await http.GetAsync<LobbyInvitationDto[]>("/lol-lobby/v2/received-invitations", ct);
}
