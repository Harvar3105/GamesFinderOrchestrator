using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;

// ExternalUserId is the SteamId64; wishlist items carry Steam app ids.
[BsonDiscriminator(nameof(EIntegrationPlatform.Steam), Required = true)]
public class SteamIntegration : UserIntegration, IHasWishlist
{
  public override EIntegrationPlatform Platform => EIntegrationPlatform.Steam;

  [BsonElement(IHasWishlist.WishlistElement)]
  public IntegrationWishlist Wishlist { get; set; } = new();
}
