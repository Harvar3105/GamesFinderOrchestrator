using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

namespace GamesFinder.Orchestrator.Services.DomainServices;

public class UserWishlistService(IUserDataRepository userDataRepository, IGameRepository gameRepository)
  : IUserWishlistService
{
  // Concurrent changes of one user's wishlist are rare (a sync and a user edit), so a few attempts are enough.
  public const int MaxAttempts = 3;

  public async Task<EWishlistChangeResult> AddAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default)
  {
    if (!await gameRepository.ExistsAsync(gameId)) return EWishlistChangeResult.GameNotFound;

    var addedAt = DateTime.UtcNow;
    return await ChangeAsync(userId, wishlist => UserWishlistRules.AddManual(wishlist, gameId, addedAt),
      cancellationToken);
  }

  public Task<EWishlistChangeResult> RemoveAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default) =>
    ChangeAsync(userId, wishlist => UserWishlistRules.Remove(wishlist, gameId), cancellationToken);

  public Task<EWishlistChangeResult> BlacklistAsync(Guid userId, Guid gameId, CancellationToken cancellationToken = default) =>
    ChangeAsync(userId, wishlist => UserWishlistRules.Blacklist(wishlist, gameId), cancellationToken);

  public Task<EWishlistChangeResult> UnblacklistAsync(Guid userId, Guid gameId,
    CancellationToken cancellationToken = default) =>
    ChangeAsync(userId, wishlist => UserWishlistRules.Unblacklist(wishlist, gameId), cancellationToken);

  public Task<EWishlistChangeResult> ApplyPlatformWishlistAsync(Guid userId, EIntegrationPlatform platform,
    IReadOnlyCollection<IntegrationWishlistItem> platformItems, CancellationToken cancellationToken = default) =>
    ChangeAsync(userId, wishlist =>
    {
      UserWishlistRules.ApplyPlatformWishlist(wishlist, platform, platformItems);
      return EWishlistChangeResult.Done;
    }, cancellationToken);

  // Reads the wishlist, changes it and stores it if nobody changed it in the meantime; otherwise starts over.
  private async Task<EWishlistChangeResult> ChangeAsync(Guid userId, Func<List<UserWishlistItem>, EWishlistChangeResult> change,
    CancellationToken cancellationToken)
  {
    for (var attempt = 0; attempt < MaxAttempts; attempt++)
    {
      var userData = await userDataRepository.GetByIdAsync(userId) ?? new UserData(userId);
      var wishlist = userData.Wishlist;

      var result = change(wishlist);
      if (result != EWishlistChangeResult.Done) return result;

      if (await userDataRepository.TryReplaceWishlistAsync(userId, userData.WishlistVersion, wishlist, cancellationToken))
        return EWishlistChangeResult.Done;
    }

    return EWishlistChangeResult.Conflict;
  }
}
