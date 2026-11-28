using Newtonsoft.Json;

namespace GameBackend.Api.Models;

public class UnityMatchmakingPlayer
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;
}

public class UnityMatchmakingTicketResponse
{
    [JsonProperty("id")]
    public string? Id { get; set; }
}

public class UnityMatchmakingTicketStatusResponse
{
    [JsonProperty("id")]
    public string? Id { get; set; }

    [JsonProperty("status")]
    public string? Status { get; set; }

    [JsonProperty("assignmentType")]
    public string? AssignmentType { get; set; }

    [JsonProperty("matchId")]
    public string? MatchId { get; set; }

    [JsonProperty("ip")]
    public string? Ip { get; set; }

    [JsonProperty("port")]
    public int? Port { get; set; }

    [JsonProperty("message")]
    public string? Message { get; set; }

    [JsonProperty("assignment")]
    public UnityMatchmakingAssignment? Assignment { get; set; }
}

public class UnityMatchmakingAssignment
{
    [JsonProperty("matchId")]
    public string? MatchId { get; set; }

    [JsonProperty("connection")]
    public string? Connection { get; set; }
}

public class UnityMatchmakingResultsResponse
{
    [JsonProperty("matchId")]
    public string? MatchId { get; set; }

    [JsonProperty("players")]
    public List<UnityMatchmakingResultPlayer>? Players { get; set; }
}

public class UnityMatchmakingResultPlayer
{
    [JsonProperty("id")]
    public string? Id { get; set; }
}
