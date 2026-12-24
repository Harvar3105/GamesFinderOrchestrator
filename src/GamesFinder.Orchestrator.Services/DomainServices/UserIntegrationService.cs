using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Classes.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace GamesFinder.Orchestrator.Services.DomainServices;

// TODO: Link a Steam account (Steam OpenID) and sync the wishlists on a schedule; ApplySyncedWishlistAsync is the
// entry point for the sync.
// TODO: Match the missing wishlist games again once the catalog gets them (after the Ingestor stores new games).
public class UserIntegrationService(
  IUserIntegrationRepository integrationRepository,
  IUserWishlistService wishlistService,
  IGameRepository gameRepository,
  ILogger<UserIntegrationService> logger) : IUserIntegrationService
{
  public Task<ICollection<UserIntegration>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default) =>
    integrationRepository.GetByUserAsync(userId, cancellationToken);

  public Task<UserIntegration?> GetAsync(Guid userId, EIntegrationPlatform platform,
    CancellationToken cancellationToken = default) =>
    integrationRepository.GetAsync(userId, platform, cancellationToken);

  // TODO: Wrap both writes in a transaction once MongoDB runs as a replica set. Until then the integration goes first:
  // a repeated call still cleans up the wishlist.
  public async Task<bool> UnlinkAsync(Guid userId, EIntegrationPlatform platform,
    CancellationToken cancellationToken = default)
  {
    var deleted = await integrationRepository.DeleteAsync(userId, platform, cancellationToken);

    var result = await wishlistService.ApplyPlatformWishlistAsync(userId, platform, [], cancellationToken);
    if (result != EWishlistChangeResult.Done)
      throw new InvalidOperationException($"💥 Could not remove {platform} from the wishlist of user {userId}: {result}");

    return deleted;
  }

  // TODO: Wrap both writes in a transaction once MongoDB runs as a replica set. Until then the user's wishlist is
  // built from the stored platform wishlist, so a repeated sync repairs an interrupted one.
  public async Task<EWishlistChangeResult> ApplySyncedWishlistAsync(Guid userId, EIntegrationPlatform platform,
    IReadOnlyCollection<IntegrationWishlistItem> items, EWishlistSyncStatus status,
    CancellationToken cancellationToken = default)
  {
    var now = DateTime.UtcNow;
    if (status == EWishlistSyncStatus.Failed)
    {
      var stored = await integrationRepository.SetWishlistSyncStatusAsync(userId, platform, status, now, cancellationToken);
      return stored ? EWishlistChangeResult.Done : EWishlistChangeResult.NotFound;
    }

    if (await integrationRepository.GetAsync(userId, platform, cancellationToken) is not IHasWishlist)
      return EWishlistChangeResult.NotFound;

    var wishlist = new IntegrationWishlist
    {
      SyncedAt = now,
      SyncStatus = status,
      Items = await ResolveGamesAsync(platform, items)
    };
    if (!await integrationRepository.ReplaceWishlistAsync(userId, platform, wishlist, cancellationToken))
      return EWishlistChangeResult.NotFound;

    var missing = wishlist.Items.Count(i => i.GameId is null);
    if (missing > 0)
      logger.LogInformation("ℹ️ {Missing} of {Total} {Platform} wishlist games of user {UserId} are not in the catalog",
        missing, wishlist.Items.Count, platform, userId);

    return await wishlistService.ApplyPlatformWishlistAsync(userId, platform, wishlist.Items, cancellationToken);
  }

  public Task<ICollection<MissingIntegrationGame>> GetMissingGamesAsync(EIntegrationPlatform platform, int limit,
    CancellationToken cancellationToken = default) =>
    integrationRepository.GetMissingGamesAsync(platform, limit, cancellationToken);

  // Keeps one item per external app id (the earliest) and sets the catalog game of each item.
  private async Task<List<IntegrationWishlistItem>> ResolveGamesAsync(EIntegrationPlatform platform,
    IEnumerable<IntegrationWishlistItem> items)
  {
    var distinctItems = items
      .GroupBy(i => i.ExternalAppId)
      .Select(g => g.MinBy(i => i.AddedAt)!)
      .Select(i => new IntegrationWishlistItem { ExternalAppId = i.ExternalAppId, AddedAt = i.AddedAt })
      .ToList();

    var gameIds = platform switch
    {
      EIntegrationPlatform.Steam => await ResolveSteamGamesAsync(distinctItems.Select(i => i.ExternalAppId)),
      _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, "No game matching for the platform")
    };

    foreach (var item in distinctItems)
      item.GameId = gameIds.TryGetValue(item.ExternalAppId, out var gameId) ? gameId : null;

    return distinctItems;
  }

  private async Task<Dictionary<string, Guid>> ResolveSteamGamesAsync(IEnumerable<string> steamAppIds)
  {
    var steamIds = steamAppIds
      .Select(id => long.TryParse(id, out var steamId) ? steamId : (long?)null)
      .OfType<long>()
      .ToList();

    var games = await gameRepository.GetBySteamIdsAsync(steamIds);
    // The steam_id index is not unique yet, so a Steam app can have several stored games; any of them will do.
    return games
      .GroupBy(g => g.SteamID)
      .ToDictionary(g => g.Key.ToString(), g => g.First().Id);
  }
}
