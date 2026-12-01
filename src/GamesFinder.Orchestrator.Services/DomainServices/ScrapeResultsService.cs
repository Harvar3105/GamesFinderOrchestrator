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
  public async Task SaveGamesAsync(IEnumerable<Game> scrapedGames)
  {
    var games = scrapedGames.ToList();
    if (games.Count == 0) return;

    var storedById = (await gamesRepository.GetManyByIdsAsync(games.Select(game => game.Id)))
      .ToDictionary(game => game.Id);

    foreach (var game in games)
    {
      SetMissingPriceTimes(game.InitialPrices, $"game {game.Id}");
      if (!storedById.TryGetValue(game.Id, out var storedGame)) continue;

      game.CreatedAt = storedGame.CreatedAt;
      game.InitialPrices = Price.MergeByCurrency(storedGame.InitialPrices, game.InitialPrices);
    }

    if (!await gamesRepository.SaveOrUpdateManyAsync(games))
      throw new InvalidOperationException("💥Could not save games");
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
