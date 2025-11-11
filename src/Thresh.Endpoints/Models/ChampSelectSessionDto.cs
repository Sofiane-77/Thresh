using System.Text.Json.Serialization;

namespace Thresh.Endpoints.Models;

public sealed class ChampSelectSessionDto
{
    [JsonPropertyName("localPlayerCellId")] public int? LocalPlayerCellId { get; init; }
    [JsonPropertyName("myTeam")] public IReadOnlyList<ChampSelectTeamMemberDto>? MyTeam { get; init; }
    [JsonPropertyName("theirTeam")] public IReadOnlyList<ChampSelectTeamMemberDto>? TheirTeam { get; init; }
}

public sealed class ChampSelectTeamMemberDto
{
    [JsonPropertyName("cellId")] public int? CellId { get; init; }
    [JsonPropertyName("championId")] public long? ChampionId { get; init; }
    [JsonPropertyName("summonerId")] public long? SummonerId { get; init; }
}
