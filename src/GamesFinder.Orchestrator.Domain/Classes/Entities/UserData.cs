using System.Text.Json.Serialization;
using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities;

// Project-specific data of a user; Id is the `sub` of the Identity Server. Linked platform accounts and their raw
// wishlists are stored apart, in UserIntegration documents.
// Documents written before the integrations existed still hold the Steam fields (steam_id64, steam_wishlist,
// hidden_steam_ids, wishlist sync status); they are ignored on read.
// TODO: Remove [BsonIgnoreExtraElements] once the old fields are removed from the stored documents.
[BsonIgnoreExtraElements]
public class UserData : Entity
{
  public const string WishlistElement = "wishlist";
  public const string WishlistVersionElement = "wishlist_version";

  // Built from the wishlists of the linked platforms and the manual additions of the user (see UserWishlistRules).
  [BsonElement(WishlistElement)]
  public List<UserWishlistItem> Wishlist { get; set; } = [];
  // Incremented on every wishlist write; the wishlist is replaced only when the version did not change since it was
  // read, so concurrent changes (a sync and a user edit) do not overwrite each other.
  [JsonIgnore]
  [BsonElement(WishlistVersionElement)]
  public long WishlistVersion { get; set; }
  // Games hidden by the user from the catalog. Not the same as a blacklisted wishlist item, which is only left out of
  // the wishlist.
  [BsonElement("hidden_game_ids")]
  [BsonRepresentation(BsonType.String)]
  public List<Guid> HiddenGameIds { get; set; } = [];
  [BsonElement("preferred_currency")]
  public ECurrency PreferredCurrency { get; set; } = ECurrency.EUR;
  // ISO 3166-1 alpha-2 country code
  [BsonElement("region")]
  public string? Region { get; set; }

  public UserData() { }

  public UserData(Guid userId)
  {
    Id = userId;
  }
}

public class UserWishlistItem
{
  [BsonElement("game_id")]
  [BsonRepresentation(BsonType.String)]
  public Guid GameId { get; set; }
  // The earliest date the game was added, manually or on any platform.
  [BsonElement("added_at")]
  public DateTime AddedAt { get; set; }
  // Added by the user in GamesFinder.
  [BsonElement("is_manual")]
  public bool IsManual { get; set; }
  // Linked platforms whose wishlist has the game.
  [BsonElement("sources")]
  public List<EIntegrationPlatform> Sources { get; set; } = [];
  // Blocked by the user: left out of the wishlist, and syncs neither remove nor restore it.
  [BsonElement("is_blacklisted")]
  public bool IsBlacklisted { get; set; }
}
