using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.Integrations;

// The wishlist fields are null for a platform without a wishlist.
public sealed record IntegrationResponse(
  EIntegrationPlatform Platform,
  string ExternalUserId,
  DateTime LinkedAt,
  EWishlistSyncStatus? WishlistSyncStatus,
  DateTime? WishlistSyncedAt,
  int? WishlistGameCount,
  int? MissingGameCount)
{
  public static IntegrationResponse From(UserIntegration integration)
  {
    var wishlist = (integration as IHasWishlist)?.Wishlist;
    return new IntegrationResponse(
      integration.Platform,
      integration.ExternalUserId,
      integration.CreatedAt,
      wishlist?.SyncStatus,
      wishlist?.SyncedAt,
      wishlist?.Items.Count,
      wishlist?.Items.Count(i => i.GameId is null));
  }
}
