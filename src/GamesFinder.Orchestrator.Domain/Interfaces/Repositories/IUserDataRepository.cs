using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

public interface IUserDataRepository : IRepository<UserData>
{
  // Replaces the wishlist when its stored version is still expectedVersion and increments the version; creates the
  // document when it does not exist and expectedVersion is 0. False when the wishlist changed in the meantime.
  Task<bool> TryReplaceWishlistAsync(Guid userId, long expectedVersion, List<UserWishlistItem> wishlist,
    CancellationToken cancellationToken = default);
  Task<bool> HideGameAsync(Guid userId, Guid gameId);
  Task<bool> UnhideGameAsync(Guid userId, Guid gameId);
  Task<bool> UpdatePreferencesAsync(Guid userId, ECurrency preferredCurrency, string? region);
}
