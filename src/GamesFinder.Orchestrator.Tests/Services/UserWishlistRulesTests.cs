using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Services.DomainServices;

namespace GamesFinder.Orchestrator.Tests.Services;

public class UserWishlistRulesTests
{
  private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
  private static readonly Guid GameA = Guid.NewGuid();
  private static readonly Guid GameB = Guid.NewGuid();

  private static IntegrationWishlistItem PlatformItem(Guid? gameId, DateTime addedAt, string externalAppId = "1") =>
    new() { ExternalAppId = externalAppId, GameId = gameId, AddedAt = addedAt };

  private static UserWishlistItem SteamItem(Guid gameId, bool blacklisted = false) =>
    new() { GameId = gameId, AddedAt = Now, Sources = [EIntegrationPlatform.Steam], IsBlacklisted = blacklisted };

  [Fact]
  public void ApplyPlatformWishlist_NewGames_AddsResolvedOnesOnly()
  {
    var wishlist = new List<UserWishlistItem>();

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam,
      [PlatformItem(GameA, Now), PlatformItem(null, Now, "2")]);

    var item = Assert.Single(wishlist);
    Assert.Equal(GameA, item.GameId);
    Assert.Equal([EIntegrationPlatform.Steam], item.Sources);
    Assert.False(item.IsManual);
    Assert.False(item.IsBlacklisted);
  }

  [Fact]
  public void ApplyPlatformWishlist_GameGoneFromPlatform_RemovesIt()
  {
    var wishlist = new List<UserWishlistItem> { SteamItem(GameA) };

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam, []);

    Assert.Empty(wishlist);
  }

  [Fact]
  public void ApplyPlatformWishlist_ManualGameGoneFromPlatform_KeepsItAsManual()
  {
    var wishlist = new List<UserWishlistItem>
    {
      new() { GameId = GameA, AddedAt = Now, IsManual = true, Sources = [EIntegrationPlatform.Steam] }
    };

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam, []);

    var item = Assert.Single(wishlist);
    Assert.True(item.IsManual);
    Assert.Empty(item.Sources);
  }

  [Fact]
  public void ApplyPlatformWishlist_BlacklistedGameRemovedAndAddedAgain_StaysBlacklisted()
  {
    var wishlist = new List<UserWishlistItem> { SteamItem(GameA, blacklisted: true) };

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam, []);
    var kept = Assert.Single(wishlist);
    Assert.True(kept.IsBlacklisted);
    Assert.Empty(kept.Sources);

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam, [PlatformItem(GameA, Now)]);
    var item = Assert.Single(wishlist);
    Assert.True(item.IsBlacklisted);
    Assert.Equal([EIntegrationPlatform.Steam], item.Sources);
  }

  [Fact]
  public void ApplyPlatformWishlist_ExistingItem_KeepsTheEarliestDateAndOneSource()
  {
    var wishlist = new List<UserWishlistItem>
    {
      new() { GameId = GameA, AddedAt = Now, IsManual = true }
    };

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam, [PlatformItem(GameA, Now.AddDays(-3))]);
    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam, [PlatformItem(GameA, Now.AddDays(-1))]);

    var item = Assert.Single(wishlist);
    Assert.Equal(Now.AddDays(-3), item.AddedAt);
    Assert.Equal([EIntegrationPlatform.Steam], item.Sources);
    Assert.True(item.IsManual);
  }

  [Fact]
  public void ApplyPlatformWishlist_TwoPlatformItemsOfOneGame_AddsOneItem()
  {
    var wishlist = new List<UserWishlistItem>();

    UserWishlistRules.ApplyPlatformWishlist(wishlist, EIntegrationPlatform.Steam,
      [PlatformItem(GameA, Now, "1"), PlatformItem(GameA, Now.AddDays(-1), "2")]);

    var item = Assert.Single(wishlist);
    Assert.Equal(Now.AddDays(-1), item.AddedAt);
  }

  [Fact]
  public void AddManual_BlacklistedItem_MakesItManualAndUnblocked()
  {
    var wishlist = new List<UserWishlistItem> { SteamItem(GameA, blacklisted: true) };

    var result = UserWishlistRules.AddManual(wishlist, GameA, Now);

    Assert.Equal(EWishlistChangeResult.Done, result);
    var item = Assert.Single(wishlist);
    Assert.True(item.IsManual);
    Assert.False(item.IsBlacklisted);
  }

  [Fact]
  public void AddManual_NewGame_AddsManualItem()
  {
    var wishlist = new List<UserWishlistItem>();

    UserWishlistRules.AddManual(wishlist, GameB, Now);

    var item = Assert.Single(wishlist);
    Assert.Equal(GameB, item.GameId);
    Assert.Equal(Now, item.AddedAt);
    Assert.True(item.IsManual);
    Assert.Empty(item.Sources);
  }

  [Fact]
  public void Remove_ItemFromPlatform_IsRefused()
  {
    var wishlist = new List<UserWishlistItem> { SteamItem(GameA) };

    var result = UserWishlistRules.Remove(wishlist, GameA);

    Assert.Equal(EWishlistChangeResult.HasPlatformSources, result);
    Assert.Single(wishlist);
  }

  [Fact]
  public void Remove_ManualItem_RemovesIt()
  {
    var wishlist = new List<UserWishlistItem> { new() { GameId = GameA, IsManual = true } };

    Assert.Equal(EWishlistChangeResult.Done, UserWishlistRules.Remove(wishlist, GameA));
    Assert.Empty(wishlist);
  }

  [Fact]
  public void Remove_UnknownGame_GivesNotFound()
  {
    Assert.Equal(EWishlistChangeResult.NotFound, UserWishlistRules.Remove([], GameA));
  }

  [Fact]
  public void Blacklist_UnknownGame_GivesNotFound()
  {
    Assert.Equal(EWishlistChangeResult.NotFound, UserWishlistRules.Blacklist([], GameA));
  }

  [Fact]
  public void Unblacklist_ItemWithoutSources_RemovesIt()
  {
    var wishlist = new List<UserWishlistItem> { new() { GameId = GameA, IsBlacklisted = true } };

    Assert.Equal(EWishlistChangeResult.Done, UserWishlistRules.Unblacklist(wishlist, GameA));
    Assert.Empty(wishlist);
  }

  [Fact]
  public void BlacklistThenUnblacklist_ManualItem_ShowsItAgain()
  {
    var wishlist = new List<UserWishlistItem> { new() { GameId = GameA, IsManual = true } };

    UserWishlistRules.Blacklist(wishlist, GameA);
    UserWishlistRules.Unblacklist(wishlist, GameA);

    var item = Assert.Single(wishlist);
    Assert.True(item.IsManual);
    Assert.False(item.IsBlacklisted);
  }
}
