using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;

// Changes of UserData.Wishlist, the wishlist the user sees (see UserWishlistRules). Every change is retried a few times
// when the wishlist changes concurrently, and gives Conflict when it still does.
public interface IUserWishlistService
{
  // Adds the game manually; a blacklisted item becomes a manual one again.
  Task<EWishlistChangeResult> AddAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default);
  // Removes an item that no linked platform has; such an item can only be blacklisted.
  Task<EWishlistChangeResult> RemoveAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default);
  Task<EWishlistChangeResult> BlacklistAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default);
  Task<EWishlistChangeResult> UnblacklistAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default);
  // Brings the wishlist in line with the platform wishlist: an empty one removes the platform from all items.
  Task<EWishlistChangeResult> ApplyPlatformWishlistAsync(Guid userId, EIntegrationPlatform platform,
    IReadOnlyCollection<IntegrationWishlistItem> platformItems, CancellationToken cancellationToken = default);
}
