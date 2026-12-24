using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Classes.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;

public interface IUserIntegrationService
{
  Task<ICollection<UserIntegration>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<UserIntegration?> GetAsync(Guid userId, EIntegrationPlatform platform, CancellationToken cancellationToken = default);
  // Deletes the integration and removes the platform from the user's wishlist. The wishlist is cleaned up even when
  // the integration is already gone, so a repeated call finishes an interrupted unlink. False when there was no
  // integration.
  Task<bool> UnlinkAsync(Guid userId, EIntegrationPlatform platform, CancellationToken cancellationToken = default);
  // Stores the wishlist a sync fetched from the platform: matches its games to the catalog, replaces the stored
  // platform wishlist and updates the user's wishlist. With the Failed status only the status is stored and the last
  // synced items stay. NotFound when the user has no integration of the platform or it has no wishlist.
  Task<EWishlistChangeResult> ApplySyncedWishlistAsync(Guid userId, EIntegrationPlatform platform,
    IReadOnlyCollection<IntegrationWishlistItem> items, EWishlistSyncStatus status,
    CancellationToken cancellationToken = default);
  Task<ICollection<MissingIntegrationGame>> GetMissingGamesAsync(EIntegrationPlatform platform, int limit,
    CancellationToken cancellationToken = default);
}
