using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace GamesFinder.Orchestrator.Services.DomainServices;

// A worker scrapes one currency at a time, so scraped prices are merged into the stored ones instead of replacing them.
// There are no transactions (standalone MongoDB): every step is safe to repeat when the consumer retries a message.
public class ScrapeResultsService(
  IGameRepository gamesRepository,
  IGameOfferRepository offersRepository,
  IGameOfferPriceHistoryRepository priceHistoryRepository,
  ILogger<ScrapeResultsService> logger) : IScrapeResultsService
{
  // A game is identified by its Steam id: the stored game keeps its Id, and the nested offers of a saved game
  // get that Id too. The Ingestor does not know stored Ids and sends new ones.
  public async Task SaveGamesAsync(IEnumerable<Game> scrapedGames)
  {
    var scraped = scrapedGames.ToList();
    if (scraped.Count == 0) return;

    var storedBySteamId = (await gamesRepository.GetBySteamIdsAsync(scraped.Select(game => game.SteamID)))
      .GroupBy(game => game.SteamID)
      .ToDictionary(group => group.Key, group => group.OrderBy(game => game.CreatedAt).First());
    var idBySteamId = storedBySteamId.ToDictionary(pair => pair.Key, pair => pair.Value.Id);

    foreach (var game in scraped)
    {
      // A game scraped twice in one batch gets one Id; the last result wins below.
      game.Id = idBySteamId.TryAdd(game.SteamID, game.Id) ? game.Id : idBySteamId[game.SteamID];
      foreach (var offer in game.Offers) offer.GameId = game.Id;

      SetMissingPriceTimes(game.InitialPrices, $"game {game.SteamID}");
      if (!storedBySteamId.TryGetValue(game.SteamID, out var storedGame)) continue;

      game.CreatedAt = storedGame.CreatedAt;
      game.InitialPrices = Price.MergeByCurrency(storedGame.InitialPrices, game.InitialPrices);
    }

    var games = scraped.GroupBy(game => game.Id).Select(group => group.Last()).ToList();
    if (!await gamesRepository.SaveOrUpdateManyAsync(games))
      throw new InvalidOperationException("💥Could not save games");
  }

  public async Task MarkOffersUnavailableAsync(EVendor vendor, IEnumerable<string> vendorsGameIds, DateTime observedAt)
  {
    var ids = vendorsGameIds.Distinct().ToList();
    if (ids.Count == 0) return;

    var offers = (await offersRepository.GetByVendorsIdsAsync(ids, vendor))
      .Where(offer => offer.Available)
      .ToList();
    if (offers.Count == 0) return;

    // The last prices are recorded as unavailable at the observation time.
    // FIXME: As in SaveOffersAsync, an offer without any price gets no history record.
    var priceRecords = offers.SelectMany(offer => offer.Prices.Select(price => new GameOfferPriceRecord(
      offer.Id,
      new Price { Currency = price.Currency, Amount = price.Amount, UpdatedAt = observedAt },
      available: false))).ToList();
    foreach (var offer in offers) offer.Available = false;

    // History goes first, as in SaveOffersAsync: a retry finds the offers still available and repeats the same records.
    await priceHistoryRepository.InsertIgnoringDuplicatesAsync(priceRecords);

    if (!await offersRepository.SaveOrUpdateManyAsync(offers))
      throw new InvalidOperationException("💥Could not mark offers unavailable");
    logger.LogInformation("✅Marked {Count} {Vendor} offers unavailable", offers.Count, vendor);
  }

  public async Task SaveOffersAsync(IEnumerable<GameOffer> scrapedOffers)
  {
    // The last result for the same vendor offer wins.
    var offers = scrapedOffers
      .GroupBy(offer => (offer.Vendor, offer.VendorsGameId))
      .Select(group => group.Last())
      .ToList();
    if (offers.Count == 0) return;

    var storedByKey = await GetStoredOffersAsync(offers);
    var priceRecords = new List<GameOfferPriceRecord>();

    foreach (var offer in offers)
    {
      SetMissingPriceTimes(offer.Prices, $"offer {offer.Vendor}/{offer.VendorsGameId}");
      storedByKey.TryGetValue((offer.Vendor, offer.VendorsGameId), out var storedOffer);

      // The stored offer keeps its Id even if the worker resolved another one.
      if (storedOffer is not null)
      {
        offer.Id = storedOffer.Id;
        offer.CreatedAt = storedOffer.CreatedAt;
      }

      priceRecords.AddRange(GetChangedPriceRecords(storedOffer, offer));

      if (storedOffer is not null)
        offer.Prices = Price.MergeByCurrency(storedOffer.Prices, offer.Prices);
    }

    // History goes first: if the offer write fails, the retry detects the same changes
    // and the unique history index drops the repeated records.
    await priceHistoryRepository.InsertIgnoringDuplicatesAsync(priceRecords);

    if (!await offersRepository.SaveOrUpdateManyAsync(offers))
      throw new InvalidOperationException("💥Could not save offers");
  }

  private async Task<Dictionary<(EVendor, string), GameOffer>> GetStoredOffersAsync(IEnumerable<GameOffer> offers)
  {
    var storedByKey = new Dictionary<(EVendor, string), GameOffer>();
    foreach (var vendorOffers in offers.GroupBy(offer => offer.Vendor))
    {
      var stored = await offersRepository.GetByVendorsIdsAsync(vendorOffers.Select(offer => offer.VendorsGameId), vendorOffers.Key);
      foreach (var storedOffer in stored)
        storedByKey[(storedOffer.Vendor, storedOffer.VendorsGameId)] = storedOffer;
    }
    return storedByKey;
  }

  // A scraped price is recorded when it is new, its amount changed or the offer availability changed.
  // FIXME: An availability change of an offer without any price (e.g. out of stock without a shown price) is not recorded.
  private static IEnumerable<GameOfferPriceRecord> GetChangedPriceRecords(GameOffer? storedOffer, GameOffer scrapedOffer)
  {
    foreach (var price in scrapedOffer.Prices)
    {
      var storedPrice = storedOffer?.GetPrice(price.Currency);
      var unchanged = storedPrice is not null
        && storedPrice.Amount == price.Amount
        && storedOffer!.Available == scrapedOffer.Available;
      if (unchanged) continue;

      yield return new GameOfferPriceRecord(scrapedOffer.Id, price, scrapedOffer.Available);
    }
  }

  // The observation time comes from the worker and makes the history idempotent;
  // the save time is only a fallback for results without it.
  private void SetMissingPriceTimes(IEnumerable<Price> prices, string owner)
  {
    foreach (var price in prices.Where(price => price.UpdatedAt == default))
    {
      logger.LogWarning("⚠️Price {Currency} of {Owner} has no observation time, the save time is used", price.Currency, owner);
      price.UpdatedAt = DateTime.UtcNow;
    }
  }
}
