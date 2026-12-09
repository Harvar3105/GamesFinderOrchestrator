using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Services.DomainServices;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Services;

public class ScrapeResultsServiceTests
{
  private static readonly DateTime ObservedAt = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

  private readonly IGameRepository _games = Substitute.For<IGameRepository>();
  private readonly IGameOfferRepository _offers = Substitute.For<IGameOfferRepository>();
  private readonly IGameOfferPriceHistoryRepository _history = Substitute.For<IGameOfferPriceHistoryRepository>();
  private readonly ScrapeResultsService _service;
  private List<Game> _savedGames = [];
  private List<GameOffer> _savedOffers = [];
  private List<GameOfferPriceRecord> _savedRecords = [];

  public ScrapeResultsServiceTests()
  {
    _games.SaveOrUpdateManyAsync(Arg.Do<IEnumerable<Game>>(games => _savedGames = [.. games])).Returns(true);
    _offers.SaveOrUpdateManyAsync(Arg.Do<IEnumerable<GameOffer>>(offers => _savedOffers = [.. offers])).Returns(true);
    _history.InsertIgnoringDuplicatesAsync(Arg.Do<IEnumerable<GameOfferPriceRecord>>(records => _savedRecords = [.. records]))
      .Returns(Task.CompletedTask);
    _service = new ScrapeResultsService(_games, _offers, _history, NullLogger<ScrapeResultsService>.Instance);
  }

  [Fact]
  public async Task SaveGamesAsync_StoredSteamId_KeepsStoredIdAndSetsItOnOffers()
  {
    var stored = new Game("Portal", 400) { CreatedAt = ObservedAt.AddYears(-1) };
    _games.GetBySteamIdsAsync(Arg.Any<IEnumerable<long>>()).Returns([stored]);
    var scraped = ScrapedGame(400);

    await _service.SaveGamesAsync([scraped]);

    var saved = Assert.Single(_savedGames);
    Assert.Equal(stored.Id, saved.Id);
    Assert.Equal(stored.CreatedAt, saved.CreatedAt);
    Assert.Equal(stored.Id, Assert.Single(saved.Offers).GameId);
  }

  [Fact]
  public async Task SaveGamesAsync_NewSteamId_KeepsScrapedId()
  {
    _games.GetBySteamIdsAsync(Arg.Any<IEnumerable<long>>()).Returns([]);
    var scraped = ScrapedGame(400);
    var scrapedId = scraped.Id;

    await _service.SaveGamesAsync([scraped]);

    Assert.Equal(scrapedId, Assert.Single(_savedGames).Id);
    Assert.Equal(scrapedId, Assert.Single(scraped.Offers).GameId);
  }

  [Fact]
  public async Task SaveGamesAsync_SameSteamIdTwiceInBatch_SavesOneGameWithTheLastData()
  {
    _games.GetBySteamIdsAsync(Arg.Any<IEnumerable<long>>()).Returns([]);
    var first = ScrapedGame(400);
    var second = ScrapedGame(400);
    second.Name = "Portal (updated)";

    await _service.SaveGamesAsync([first, second]);

    var saved = Assert.Single(_savedGames);
    Assert.Equal("Portal (updated)", saved.Name);
    Assert.Equal(first.Id, second.Id);
    Assert.Equal(saved.Id, Assert.Single(first.Offers).GameId);
    Assert.Equal(saved.Id, Assert.Single(second.Offers).GameId);
  }

  [Fact]
  public async Task MarkOffersUnavailableAsync_AvailableOffer_RecordsHistoryAndKeepsOtherFields()
  {
    var gameId = Guid.NewGuid();
    var offer = new GameOffer
    {
      GameId = gameId,
      Vendor = EVendor.Steam,
      VendorsGameId = "400",
      VendorsUrl = "https://store.steampowered.com/app/400/",
      Available = true,
      Prices = [new Price { Currency = ECurrency.EUR, Amount = 9.75m, UpdatedAt = ObservedAt.AddDays(-1) }],
      Devices = [EDevice.PC],
    };
    _offers.GetByVendorsIdsAsync(Arg.Any<IEnumerable<string>>(), EVendor.Steam).Returns([offer]);

    await _service.MarkOffersUnavailableAsync(EVendor.Steam, ["400", "400"], ObservedAt);

    var saved = Assert.Single(_savedOffers);
    Assert.False(saved.Available);
    Assert.Equal(gameId, saved.GameId);
    Assert.Equal("https://store.steampowered.com/app/400/", saved.VendorsUrl);
    Assert.Equal([EDevice.PC], saved.Devices);
    Assert.Equal(ObservedAt.AddDays(-1), Assert.Single(saved.Prices).UpdatedAt);

    var record = Assert.Single(_savedRecords);
    Assert.Equal((offer.Id, ECurrency.EUR, 9.75m, false, ObservedAt), (record.OfferId, record.Currency, record.Amount, record.Available, record.ObservedAt));
  }

  [Fact]
  public async Task MarkOffersUnavailableAsync_OfferAlreadyUnavailable_ChangesNothing()
  {
    var offer = new GameOffer { Vendor = EVendor.Steam, VendorsGameId = "400", Available = false };
    _offers.GetByVendorsIdsAsync(Arg.Any<IEnumerable<string>>(), EVendor.Steam).Returns([offer]);

    await _service.MarkOffersUnavailableAsync(EVendor.Steam, ["400"], ObservedAt);

    await _offers.DidNotReceive().SaveOrUpdateManyAsync(Arg.Any<IEnumerable<GameOffer>>());
    await _history.DidNotReceive().InsertIgnoringDuplicatesAsync(Arg.Any<IEnumerable<GameOfferPriceRecord>>());
  }

  private static Game ScrapedGame(long steamId)
  {
    var game = new Game("Portal", steamId)
    {
      InitialPrices = [new Price { Currency = ECurrency.EUR, Amount = 9.75m, UpdatedAt = ObservedAt }],
    };
    game.Offers = [new GameOffer { GameId = game.Id, Vendor = EVendor.Steam, VendorsGameId = steamId.ToString() }];
    return game;
  }
}
