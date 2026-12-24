using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Repositories.Repositories;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace GamesFinder.Orchestrator.Tests.Integrations;

public class UserIntegrationBsonMappingTests
{
  public UserIntegrationBsonMappingTests()
  {
    UserIntegrationRepository.RegisterBsonMappings();
  }

  private static SteamIntegration CreateIntegration() => new()
  {
    UserId = Guid.NewGuid(),
    ExternalUserId = "76561197960287930",
    Wishlist = new IntegrationWishlist
    {
      SyncStatus = EWishlistSyncStatus.Synced,
      SyncedAt = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc),
      Items =
      [
        new IntegrationWishlistItem { ExternalAppId = "400", GameId = Guid.NewGuid(), AddedAt = DateTime.UnixEpoch },
        new IntegrationWishlistItem { ExternalAppId = "620", AddedAt = DateTime.UnixEpoch }
      ]
    }
  };

  [Fact]
  public void Serialize_SteamIntegration_WritesThePlatformAsDiscriminator()
  {
    var document = CreateIntegration().ToBsonDocument<UserIntegration>();

    Assert.Equal("Steam", document[UserIntegration.PlatformElement].AsString);
    Assert.False(document.Contains("_t"));
    Assert.Equal(BsonType.String, document[UserIntegration.UserIdElement].BsonType);
    Assert.Equal("Synced", document["wishlist"]["sync_status"].AsString);
    Assert.Equal(BsonNull.Value, document["wishlist"]["items"][1]["game_id"]);
  }

  [Fact]
  public void Deserialize_AsBaseType_GivesSteamIntegration()
  {
    var integration = CreateIntegration();

    var restored = BsonSerializer.Deserialize<UserIntegration>(integration.ToBsonDocument<UserIntegration>());

    var steam = Assert.IsType<SteamIntegration>(restored);
    Assert.Equal(EIntegrationPlatform.Steam, steam.Platform);
    Assert.Equal(integration.Id, steam.Id);
    Assert.Equal(integration.UserId, steam.UserId);
    Assert.Equal(integration.ExternalUserId, steam.ExternalUserId);
    Assert.Equal(integration.Wishlist.Items[0].GameId, steam.Wishlist.Items[0].GameId);
    Assert.Null(steam.Wishlist.Items[1].GameId);
  }
}
