using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Services.DomainServices;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Services;

public class UserIntegrationServiceTests
{
  private static readonly Guid UserId = Guid.NewGuid();
  private static readonly DateTime AddedAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

  private readonly IUserIntegrationRepository _integrationRepository = Substitute.For<IUserIntegrationRepository>();
  private readonly IUserWishlistService _wishlistService = Substitute.For<IUserWishlistService>();
  private readonly IGameRepository _gameRepository = Substitute.For<IGameRepository>();

  public UserIntegrationServiceTests()
  {
    _wishlistService.ApplyPlatformWishlistAsync(default, default, default!).ReturnsForAnyArgs(EWishlistChangeResult.Done);
    _integrationRepository.ReplaceWishlistAsync(default, default, default!).ReturnsForAnyArgs(true);
  }

  private UserIntegrationService CreateService() =>
    new(_integrationRepository, _wishlistService, _gameRepository, NullLogger<UserIntegrationService>.Instance);

  private void GivenSteamIntegration() =>
    _integrationRepository.GetAsync(UserId, EIntegrationPlatform.Steam)
      .Returns(new SteamIntegration { UserId = UserId, ExternalUserId = "76561197960287930" });

  private static IntegrationWishlistItem Item(string externalAppId, DateTime addedAt) =>
    new() { ExternalAppId = externalAppId, AddedAt = addedAt };

  [Fact]
  public async Task ApplySyncedWishlistAsync_MatchesSteamAppsToCatalogGames()
  {
    GivenSteamIntegration();
    var portal = new Game("Portal", 400);
    _gameRepository.GetBySteamIdsAsync(default!).ReturnsForAnyArgs([portal]);

    var result = await CreateService().ApplySyncedWishlistAsync(UserId, EIntegrationPlatform.Steam,
      [Item("400", AddedAt), Item("400", AddedAt.AddDays(-1)), Item("620", AddedAt), Item("not-a-number", AddedAt)],
      EWishlistSyncStatus.Synced);

    Assert.Equal(EWishlistChangeResult.Done, result);
    await _gameRepository.Received(1).GetBySteamIdsAsync(Arg.Is<IEnumerable<long>>(ids =>
      ids.Order().SequenceEqual(new long[] { 400, 620 })));
    await _integrationRepository.Received(1).ReplaceWishlistAsync(UserId, EIntegrationPlatform.Steam,
      Arg.Is<IntegrationWishlist>(w =>
        w.SyncStatus == EWishlistSyncStatus.Synced &&
        w.SyncedAt != null &&
        w.Items.Count == 3 &&
        w.Items.Single(i => i.ExternalAppId == "400").GameId == portal.Id &&
        w.Items.Single(i => i.ExternalAppId == "400").AddedAt == AddedAt.AddDays(-1) &&
        w.Items.Single(i => i.ExternalAppId == "620").GameId == null &&
        w.Items.Single(i => i.ExternalAppId == "not-a-number").GameId == null));
    await _wishlistService.Received(1).ApplyPlatformWishlistAsync(UserId, EIntegrationPlatform.Steam,
      Arg.Is<IReadOnlyCollection<IntegrationWishlistItem>>(items => items.Count == 3));
  }

  [Fact]
  public async Task ApplySyncedWishlistAsync_NoIntegration_GivesNotFound()
  {
    var result = await CreateService().ApplySyncedWishlistAsync(UserId, EIntegrationPlatform.Steam,
      [Item("400", AddedAt)], EWishlistSyncStatus.Synced);

    Assert.Equal(EWishlistChangeResult.NotFound, result);
    await _integrationRepository.DidNotReceiveWithAnyArgs().ReplaceWishlistAsync(default, default, default!);
    await _wishlistService.DidNotReceiveWithAnyArgs().ApplyPlatformWishlistAsync(default, default, default!);
  }

  [Fact]
  public async Task ApplySyncedWishlistAsync_FailedSync_StoresOnlyTheStatus()
  {
    _integrationRepository.SetWishlistSyncStatusAsync(default, default, default, default).ReturnsForAnyArgs(true);

    var result = await CreateService().ApplySyncedWishlistAsync(UserId, EIntegrationPlatform.Steam, [],
      EWishlistSyncStatus.Failed);

    Assert.Equal(EWishlistChangeResult.Done, result);
    await _integrationRepository.Received(1).SetWishlistSyncStatusAsync(UserId, EIntegrationPlatform.Steam,
      EWishlistSyncStatus.Failed, Arg.Any<DateTime>());
    await _integrationRepository.DidNotReceiveWithAnyArgs().ReplaceWishlistAsync(default, default, default!);
    await _wishlistService.DidNotReceiveWithAnyArgs().ApplyPlatformWishlistAsync(default, default, default!);
  }

  [Fact]
  public async Task UnlinkAsync_AlreadyDeleted_StillCleansUpTheWishlist()
  {
    var deleted = await CreateService().UnlinkAsync(UserId, EIntegrationPlatform.Steam);

    Assert.False(deleted);
    await _wishlistService.Received(1).ApplyPlatformWishlistAsync(UserId, EIntegrationPlatform.Steam,
      Arg.Is<IReadOnlyCollection<IntegrationWishlistItem>>(items => items.Count == 0));
  }

  [Fact]
  public async Task UnlinkAsync_WishlistCleanupFails_Throws()
  {
    _integrationRepository.DeleteAsync(UserId, EIntegrationPlatform.Steam).Returns(true);
    _wishlistService.ApplyPlatformWishlistAsync(default, default, default!).ReturnsForAnyArgs(EWishlistChangeResult.Conflict);

    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      CreateService().UnlinkAsync(UserId, EIntegrationPlatform.Steam));
  }
}
