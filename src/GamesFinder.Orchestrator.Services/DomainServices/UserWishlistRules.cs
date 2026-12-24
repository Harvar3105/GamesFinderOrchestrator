using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Services.DomainServices;

// How UserData.Wishlist changes. An item stays while it is manual, blacklisted or on a platform wishlist:
// - a sync only adds or removes its platform in Sources, so it neither restores nor removes a blacklisted item;
// - a blacklisted item stays without sources, so a game removed on the platform and added again stays blocked;
// - an item from a platform cannot be removed, only blacklisted, since the next sync would add it again.
// The methods change the given list.
public static class UserWishlistRules
{
  public static void ApplyPlatformWishlist(List<UserWishlistItem> wishlist, EIntegrationPlatform platform,
    IEnumerable<IntegrationWishlistItem> platformItems)
  {
    // Items without a catalog game are kept only in the platform wishlist.
    var platformGames = platformItems
      .Where(i => i.GameId is not null)
      .GroupBy(i => i.GameId!.Value)
      .ToDictionary(g => g.Key, g => g.Min(i => i.AddedAt));

    foreach (var item in wishlist)
    {
      if (platformGames.Remove(item.GameId, out var addedAt))
      {
        if (!item.Sources.Contains(platform)) item.Sources.Add(platform);
        if (addedAt < item.AddedAt) item.AddedAt = addedAt;
      }
      else
      {
        item.Sources.Remove(platform);
      }
    }

    wishlist.AddRange(platformGames
      .OrderBy(g => g.Value)
      .Select(g => new UserWishlistItem { GameId = g.Key, AddedAt = g.Value, Sources = [platform] }));
    wishlist.RemoveAll(IsUnused);
  }

  public static EWishlistChangeResult AddManual(List<UserWishlistItem> wishlist, Guid gameId, DateTime addedAt)
  {
    var item = Find(wishlist, gameId);
    if (item is null)
    {
      wishlist.Add(new UserWishlistItem { GameId = gameId, AddedAt = addedAt, IsManual = true });
    }
    else
    {
      item.IsManual = true;
      item.IsBlacklisted = false;
    }

    return EWishlistChangeResult.Done;
  }

  public static EWishlistChangeResult Remove(List<UserWishlistItem> wishlist, Guid gameId)
  {
    var item = Find(wishlist, gameId);
    if (item is null) return EWishlistChangeResult.NotFound;
    if (item.Sources.Count > 0) return EWishlistChangeResult.HasPlatformSources;

    wishlist.Remove(item);
    return EWishlistChangeResult.Done;
  }

  // IsManual stays as it is, so unblacklisting a manual item shows it again.
  public static EWishlistChangeResult Blacklist(List<UserWishlistItem> wishlist, Guid gameId)
  {
    var item = Find(wishlist, gameId);
    if (item is null) return EWishlistChangeResult.NotFound;

    item.IsBlacklisted = true;
    return EWishlistChangeResult.Done;
  }

  public static EWishlistChangeResult Unblacklist(List<UserWishlistItem> wishlist, Guid gameId)
  {
    var item = Find(wishlist, gameId);
    if (item is null) return EWishlistChangeResult.NotFound;

    item.IsBlacklisted = false;
    if (IsUnused(item)) wishlist.Remove(item);
    return EWishlistChangeResult.Done;
  }

  private static UserWishlistItem? Find(List<UserWishlistItem> wishlist, Guid gameId) =>
    wishlist.FirstOrDefault(i => i.GameId == gameId);

  private static bool IsUnused(UserWishlistItem item) => !item.IsManual && !item.IsBlacklisted && item.Sources.Count == 0;
}
