using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Classes.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

// Linked platform accounts in `user_integrations`, at most one per user and platform. Not an IRepository<T>: there are
// no bulk operations, and a document is always addressed by the user and the platform.
public interface IUserIntegrationRepository
{
  Task<ICollection<UserIntegration>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<UserIntegration?> GetAsync(Guid userId, EIntegrationPlatform platform, CancellationToken cancellationToken = default);
  // False when the user has no integration of the platform.
  Task<bool> ReplaceWishlistAsync(Guid userId, EIntegrationPlatform platform, IntegrationWishlist wishlist,
    CancellationToken cancellationToken = default);
  // Changes only the sync status and date, the stored items stay. False when the user has no integration of the platform.
  Task<bool> SetWishlistSyncStatusAsync(Guid userId, EIntegrationPlatform platform, EWishlistSyncStatus status,
    DateTime syncedAt, CancellationToken cancellationToken = default);
  // False when the user has no integration of the platform.
  Task<bool> DeleteAsync(Guid userId, EIntegrationPlatform platform, CancellationToken cancellationToken = default);
  // Wishlist games of the platform without a catalog game, the most wished first.
  Task<ICollection<MissingIntegrationGame>> GetMissingGamesAsync(EIntegrationPlatform platform, int limit,
    CancellationToken cancellationToken = default);
}
