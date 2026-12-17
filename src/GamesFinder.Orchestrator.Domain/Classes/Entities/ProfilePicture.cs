using System.Text.Json.Serialization;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities;

// The uploaded profile picture of a user, stored in its own collection apart from UserData: it has other access rules
// (served anonymously, removable by moderators). Id is the user Id (the `sub` of the Identity Server), so a user has
// at most one picture. Reads that need only the metadata leave Content out (see IProfilePictureRepository), so
// Content is empty in such results.
// TODO: Decide separately whether a profile picture can be set by an external URL; that option brings SSRF, tracking
// and content-swap risks and needs its own design.
public class ProfilePicture : Entity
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

  public ProfilePicture() { }

  public ProfilePicture(Guid userId)
  {
    Id = userId;
  }
}
