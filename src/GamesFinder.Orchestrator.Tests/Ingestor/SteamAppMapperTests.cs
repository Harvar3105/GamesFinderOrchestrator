using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Ingestor.Options;
using GamesFinder.Orchestrator.Ingestor.Steam;
using Newtonsoft.Json;

namespace GamesFinder.Orchestrator.Tests.Ingestor;

public class SteamAppMapperTests
{
  private static readonly DateTime ObservedAt = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
  private static readonly Dictionary<uint, string> TagNames = new() { [19] = "Action", [122] = "RPG", [4182] = "Singleplayer" };

  private readonly SteamAppMapper _mapper = new(
    Microsoft.Extensions.Options.Options.Create(new IngestorOptions
    {
      Endpoints = new SteamEndpointsOptions
      {
        StoreBaseUrl = new Uri("https://store.steampowered.com/"),
        StoreAssetsBaseUrl = new Uri("https://shared.akamai.steamstatic.com/store_item_assets/"),
      },
    }),
    new SteamGenreTable(new Dictionary<int, string> { [1] = "Action", [3] = "RPG" }));

  [Fact]
  public void Map_GameWithDiscount_MapsGameAndSteamOffer()
  {
    var source = Source(appType: "Game", usd: StoreItem(finalCents: 1799, originalCents: 5999), eur: StoreItem(finalCents: 1899, originalCents: 6499));

    var result = _mapper.Map(source, TagNames, ObservedAt);

    Assert.Equal(ESteamAppMappingOutcome.Mapped, result.Outcome);
    var game = result.Game!;
    Assert.Equal(1091500, game.SteamID);
    Assert.Equal("Cyberpunk 2077", game.Name);
    Assert.False(game.IsDLC);
    Assert.True(game.IsReleased);
    Assert.Equal("Night City & more", game.Description);
    Assert.Equal("https://store.steampowered.com/app/1091500/Cyberpunk_2077", game.SteamURL);
    Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/1091500/header.jpg?t=1", game.HeaderImage);
    Assert.Equal([367653L, 400000L], game.InPackages);
    Assert.Equal(["RPG", "Action"], game.StoreMetadata!.Tags);
    Assert.Equal(["Action", "RPG"], game.StoreMetadata.Genres);
    Assert.Equal([(ECurrency.EUR, 64.99m), (ECurrency.USD, 59.99m)], game.InitialPrices.Select(price => (price.Currency, price.Amount)));
    Assert.All(game.InitialPrices, price => Assert.Equal(ObservedAt, price.UpdatedAt));

    var offer = Assert.Single(game.Offers);
    Assert.Equal(game.Id, offer.GameId);
    Assert.Equal(EVendor.Steam, offer.Vendor);
    Assert.Equal("1091500", offer.VendorsGameId);
    Assert.Equal(game.SteamURL, offer.VendorsUrl);
    Assert.Equal("Cyberpunk 2077", offer.OfferName);
    Assert.True(offer.Available);
    Assert.Equal(EActivationPlatform.Steam, offer.ActivationPlatform);
    Assert.Equal(ERegion.Global, offer.ActivationRegion);
    Assert.Equal([EDevice.PC, EDevice.Linux], offer.Devices);
    Assert.Equal([(ECurrency.EUR, 18.99m), (ECurrency.USD, 17.99m)], offer.Prices.Select(price => (price.Currency, price.Amount)));
    Assert.All(offer.Prices, price => Assert.Equal(ObservedAt, price.UpdatedAt));
  }

  [Fact]
  public void Map_PriceWithoutDiscount_UsesFinalPriceAsInitialPrice()
  {
    var game = _mapper.Map(Source(appType: "game", usd: StoreItem(finalCents: 5999, originalCents: 0)), TagNames, ObservedAt).Game!;

    Assert.Equal(59.99m, Assert.Single(game.InitialPrices).Amount);
    Assert.Equal(59.99m, Assert.Single(Assert.Single(game.Offers).Prices).Amount);
  }

  [Fact]
  public void Map_FreeApp_HasZeroPricesAndIsAvailable()
  {
    var free = StoreItem() with { IsFree = true, BestPurchaseOption = null };

    var game = _mapper.Map(Source(appType: "Game", usd: free, eur: free), TagNames, ObservedAt).Game!;

    var offer = Assert.Single(game.Offers);
    Assert.True(offer.Available);
    Assert.Equal(2, offer.Prices.Count);
    Assert.All(offer.Prices, price => Assert.Equal(0m, price.Amount));
    Assert.All(game.InitialPrices, price => Assert.Equal(0m, price.Amount));
  }

  [Fact]
  public void Map_ComingSoonAppWithoutPurchaseOption_IsNotReleasedNorAvailable()
  {
    var comingSoon = StoreItem() with { IsComingSoon = true, BestPurchaseOption = null, PurchaseOptions = [] };

    var game = _mapper.Map(Source(appType: "Game", usd: comingSoon), TagNames, ObservedAt).Game!;

    Assert.False(game.IsReleased);
    Assert.Empty(game.InitialPrices);
    var offer = Assert.Single(game.Offers);
    Assert.False(offer.Available);
    Assert.Empty(offer.Prices);
  }

  [Fact]
  public void Map_Dlc_IsDlc()
  {
    Assert.True(_mapper.Map(Source(appType: "DLC", usd: StoreItem()), TagNames, ObservedAt).Game!.IsDLC);
  }

  [Theory]
  [InlineData("Tool")]
  [InlineData("Music")]
  [InlineData("Demo")]
  [InlineData(null)]
  public void Map_AppOtherThanGameOrDlc_IsSkipped(string? appType)
  {
    var result = _mapper.Map(Source(appType: appType, usd: StoreItem()), TagNames, ObservedAt);

    Assert.Equal(ESteamAppMappingOutcome.Skipped, result.Outcome);
    Assert.Null(result.Game);
  }

  [Fact]
  public void Map_AppWithoutPicsData_IsUnavailable()
  {
    var source = Source(appType: "Game", usd: StoreItem()) with { ChangeNumber = null };

    Assert.Equal(ESteamAppMappingOutcome.Unavailable, _mapper.Map(source, TagNames, ObservedAt).Outcome);
  }

  [Fact]
  public void Map_GameWithoutStoreData_IsUnavailable()
  {
    Assert.Equal(ESteamAppMappingOutcome.Unavailable, _mapper.Map(Source(appType: "Game"), TagNames, ObservedAt).Outcome);
  }

  [Fact]
  public void Map_StoreDataOnlyForEuroCountry_TakesMetadataFromIt()
  {
    var game = _mapper.Map(Source(appType: "Game", eur: StoreItem()), TagNames, ObservedAt).Game!;

    Assert.Equal("Cyberpunk 2077", game.Name);
    Assert.Equal(ECurrency.EUR, Assert.Single(Assert.Single(game.Offers).Prices).Currency);
  }

  [Fact]
  public void Map_Reviews_DerivesCountsFromTotalAndPositiveShare()
  {
    var item = StoreItem() with { Reviews = new SteamStoreReviews { SummaryFiltered = new SteamStoreReviewSummary { ReviewCount = 1000, PercentPositive = 87 } } };

    var metadata = _mapper.Map(Source(appType: "Game", usd: item), TagNames, ObservedAt).Game!.StoreMetadata!;

    Assert.Equal((870, 130, 87d), (metadata.PositiveReviews, metadata.NegativeReviews, metadata.PositiveReviewsPercent));
  }

  [Fact]
  public void Map_AppWithoutReviews_HasZeroReviews()
  {
    var metadata = _mapper.Map(Source(appType: "Game", usd: StoreItem() with { Reviews = null }), TagNames, ObservedAt).Game!.StoreMetadata!;

    Assert.Equal((0, 0, 0d), (metadata.PositiveReviews, metadata.NegativeReviews, metadata.PositiveReviewsPercent));
  }

  // The worker hands games to the Orchestrator through Redis, serialized with Newtonsoft.Json as RedisCacheDB does.
  [Fact]
  public void MappedGame_SurvivesRedisSerialization()
  {
    var game = _mapper.Map(Source(appType: "Game", usd: StoreItem(finalCents: 1799, originalCents: 5999)), TagNames, ObservedAt).Game!;

    var restored = JsonConvert.DeserializeObject<Game>(JsonConvert.SerializeObject(game))!;

    Assert.Equal(game.Id, restored.Id);
    Assert.Equal(game.SteamID, restored.SteamID);
    Assert.Equal(game.StoreMetadata!.Tags, restored.StoreMetadata!.Tags);
    Assert.Equal(59.99m, Assert.Single(restored.InitialPrices).Amount);
    var offer = Assert.Single(restored.Offers);
    Assert.Equal(game.Id, offer.GameId);
    Assert.Equal(EVendor.Steam, offer.Vendor);
    Assert.Equal([EDevice.PC, EDevice.Linux], offer.Devices);
    Assert.Equal(17.99m, Assert.Single(offer.Prices).Amount);
    Assert.Equal(ObservedAt, Assert.Single(offer.Prices).UpdatedAt);
  }

  private static SteamAppSource Source(string? appType, SteamStoreItem? usd = null, SteamStoreItem? eur = null)
  {
    var storeItems = new Dictionary<ECurrency, SteamStoreItem>();
    if (usd is not null) storeItems[ECurrency.USD] = usd;
    if (eur is not null) storeItems[ECurrency.EUR] = eur;
    return new SteamAppSource(1091500, 41968318, appType, GenreIds: [1, 3, 999], storeItems);
  }

  private static SteamStoreItem StoreItem(long finalCents = 5999, long originalCents = 0) => new()
  {
    AppId = 1091500,
    Success = 1,
    Name = " Cyberpunk 2077 ",
    StoreUrlPath = "app/1091500/Cyberpunk_2077",
    BasicInfo = new SteamStoreBasicInfo { ShortDescription = "Night City &amp; more" },
    Assets = new SteamStoreAssets { AssetUrlFormat = "steam/apps/1091500/${FILENAME}?t=1", Header = "header.jpg" },
    Tags =
    [
      new SteamStoreTag { TagId = 19, Weight = 500 },
      new SteamStoreTag { TagId = 122, Weight = 900 },
      new SteamStoreTag { TagId = 77777, Weight = 100 },
    ],
    Platforms = new SteamStorePlatforms { Windows = true, Mac = false, SteamosLinux = true },
    BestPurchaseOption = new SteamStorePurchaseOption { PackageId = 367653, FinalPriceInCents = finalCents, OriginalPriceInCents = originalCents },
    PurchaseOptions =
    [
      new SteamStorePurchaseOption { PackageId = 400000 },
      new SteamStorePurchaseOption { PackageId = 367653 },
      new SteamStorePurchaseOption { PackageId = 0 },
    ],
  };
}
