using System.Text.Json.Serialization;

namespace Thresh.Endpoints.Models;

public sealed class LobbyDto
{
    [JsonPropertyName("partyId")] public string? PartyId { get; init; }
    [JsonPropertyName("queueId")] public int? QueueId { get; init; }
    [JsonPropertyName("members")] public IReadOnlyList<LobbyMemberDto>? Members { get; init; }
}

public sealed class LobbyMemberDto
{
    [JsonPropertyName("summonerId")] public long? SummonerId { get; init; }
    [JsonPropertyName("summonerName")] public string? SummonerName { get; init; }
}

public sealed class LobbyInvitationDto
{
    [JsonPropertyName("invitationId")] public string? InvitationId { get; init; }
    [JsonPropertyName("fromSummonerName")] public string? FromSummonerName { get; init; }
}
