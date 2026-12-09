using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Ingestor;

// The single document of the ingestor_state collection: the Steam sync cursor.
public class IngestorState
{
  public const string SteamDocumentId = "steam";
  public const string SteamChangeNumberElement = "steam_change_number";

  [BsonId]
  public string Id { get; set; } = SteamDocumentId;

  // The Steam change number the next delta sync starts from.
  [BsonElement(SteamChangeNumberElement)]
  public long SteamChangeNumber { get; set; }

  [BsonElement("updated_at")]
  public DateTime UpdatedAt { get; set; }
}
