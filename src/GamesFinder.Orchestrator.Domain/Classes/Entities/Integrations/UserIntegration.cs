using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;

// A user account of an external platform linked to a GamesFinder user, stored in `user_integrations` (one document per
// user and platform). Each platform has its own subclass; the `platform` element is the discriminator of the document
// (registered in UserIntegrationRepository.RegisterBsonMappings), so Platform itself is not stored as a member.
// CreatedAt is the link date: unlinking deletes the document and linking again creates a new one.
[BsonKnownTypes(typeof(SteamIntegration))]
public abstract class UserIntegration : Entity
{
  public const string UserIdElement = "user_id";
  public const string PlatformElement = "platform";
  public const string ExternalUserIdElement = "external_user_id";

  // The `sub` of the Identity Server, the same as UserData.Id.
  [BsonElement(UserIdElement)]
  [BsonRepresentation(BsonType.String)]
  public Guid UserId { get; set; }

  [BsonIgnore]
  public abstract EIntegrationPlatform Platform { get; }

  // The account id in the platform system, as a string to fit any platform.
  [BsonElement(ExternalUserIdElement)]
  public string ExternalUserId { get; set; } = string.Empty;
}
