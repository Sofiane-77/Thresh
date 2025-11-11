using System.Text.Json.Serialization;

namespace Thresh.Endpoints.Models;

public sealed class GameflowSessionDto
{
    [JsonPropertyName("phase")] public string? Phase { get; init; }
    [JsonPropertyName("gameData")] public GameflowGameDataDto? GameData { get; init; }
}

public sealed class GameflowGameDataDto
{
    [JsonPropertyName("queue")]
    public GameflowQueueDto? Queue { get; init; }
}

public sealed class GameflowQueueDto
{
    [JsonPropertyName("id")] public int? Id { get; init; }
}
