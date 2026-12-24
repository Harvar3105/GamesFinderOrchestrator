using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;

// The wishlist as the platform returned it on the last sync; replaced as a whole on every sync. The wishlist the user
// sees is UserData.Wishlist, built from it (see UserWishlistRules).
public class IntegrationWishlist
{
  public const string SyncedAtElement = "synced_at";
  public const string SyncStatusElement = "sync_status";
  public const string ItemsElement = "items";

  [BsonElement(SyncedAtElement)]
  public DateTime? SyncedAt { get; set; }
  [BsonElement(SyncStatusElement)]
  [BsonRepresentation(BsonType.String)]
  public EWishlistSyncStatus SyncStatus { get; set; } = EWishlistSyncStatus.NotSynced;
  [BsonElement(ItemsElement)]
  public List<IntegrationWishlistItem> Items { get; set; } = [];
}

public class IntegrationWishlistItem
{
  public const string ExternalAppIdElement = "external_app_id";
  public const string GameIdElement = "game_id";

  // The game id in the platform system (the Steam app id for Steam).
  [BsonElement(ExternalAppIdElement)]
  public string ExternalAppId { get; set; } = string.Empty;
  [BsonElement("added_at")]
  public DateTime AddedAt { get; set; }
  // The matching game of the GamesFinder catalog, resolved on sync; null while the catalog does not have the game.
  [BsonElement(GameIdElement)]
  [BsonRepresentation(BsonType.String)]
  public Guid? GameId { get; set; }
}
