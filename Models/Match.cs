using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GameBackend.Api.Models;

[BsonIgnoreExtraElements]
public class Match
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [BsonElement("mode")]
    public string Mode { get; set; } = string.Empty;

    [BsonElement("region")]
    public string Region { get; set; } = string.Empty;

    [BsonElement("state")]
    public string State { get; set; } = "active";

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("players")]
    public List<string> Players { get; set; } = new();

    [BsonElement("hostUserId")]
    public string HostUserId { get; set; } = string.Empty;

    [BsonElement("joinCode")]
    public string JoinCode { get; set; } = string.Empty;

    [BsonElement("serverHosted")]
    public bool ServerHosted { get; set; }
}
