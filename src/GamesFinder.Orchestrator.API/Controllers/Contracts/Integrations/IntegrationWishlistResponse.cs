using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.Integrations;

public sealed record IntegrationWishlistResponse(
  EIntegrationPlatform Platform,
  EWishlistSyncStatus SyncStatus,
  DateTime? SyncedAt,
  IReadOnlyList<IntegrationWishlistItemResponse> Items)
{
  public static IntegrationWishlistResponse From(EIntegrationPlatform platform, IntegrationWishlist wishlist) =>
    new(platform, wishlist.SyncStatus, wishlist.SyncedAt,
      wishlist.Items.Select(i => new IntegrationWishlistItemResponse(i.ExternalAppId, i.AddedAt, i.GameId)).ToList());
}

// GameId is null while the catalog does not have the game.
public sealed record IntegrationWishlistItemResponse(string ExternalAppId, DateTime AddedAt, Guid? GameId);
