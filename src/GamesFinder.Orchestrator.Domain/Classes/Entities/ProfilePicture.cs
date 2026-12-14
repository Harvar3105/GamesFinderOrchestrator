using System.Text.Json.Serialization;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities;

// The uploaded profile picture image, embedded in UserData. Reads that need only the metadata leave Content out
// (see IUserDataRepository), so Content is empty in such results.
// TODO: Decide separately whether a profile picture can be set by an external URL; that option brings SSRF, tracking
// and content-swap risks and needs its own design.
public class ProfilePicture
{
  [JsonIgnore]
  [BsonElement("content")]
  public byte[] Content { get; set; } = [];
  [BsonElement("content_type")]
  public string ContentType { get; set; } = null!;
  [BsonElement("size_bytes")]
  public long SizeBytes { get; set; }
  [BsonElement("width")]
  public int Width { get; set; }
  [BsonElement("height")]
  public int Height { get; set; }
  // SHA-256 of Content in lowercase hex; the ETag of GET api/ProfilePicture/{userId}.
  [BsonElement("content_hash")]
  public string ContentHash { get; set; } = null!;
  [BsonElement("updated_at")]
  public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
