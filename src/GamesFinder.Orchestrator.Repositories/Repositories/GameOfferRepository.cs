using System;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class GameOfferRepository : Repository<GameOffer>, IGameOfferRepository
{
  public const string CollectionName = "game_offers";

  public GameOfferRepository(IMongoDatabase database, ILogger<Repository<GameOffer>> logger) : base(database, CollectionName, logger)
  {
  }

  public async Task<long> DeleteByGameIdAsync(Guid gameId)
  {
    return await _collection
      .DeleteManyAsync(offer => offer.GameId == gameId)
      .ContinueWith(task => task.Result.DeletedCount);
  }

  public async Task<bool> ExistsByVendorsIdAsync(string vendorsGameId, EVendor vendor)
  {
    return await _collection
      .Find(offer => offer.VendorsGameId.Equals(vendorsGameId, StringComparison.OrdinalIgnoreCase) && offer.Vendor == vendor)
      .AnyAsync();
  }

  // TODO: Lookups by game id are ambiguous: a game can have several offers of one vendor (regions, platforms).
  // Remove them (here and in GameOfferController) once the workers look offers up by vendor id only.
  public async Task<bool> ExistsByGameIdAsync(Guid gameId, EVendor vendor)
  {
    return await _collection
      .Find(offer => offer.GameId == gameId && offer.Vendor == vendor)
      .AnyAsync();
  }

  // Optional filters are applied only when provided; without them all offers of the game are returned.
  public async Task<ICollection<GameOffer>?> GetByGameIdAsync(Guid gameId, ECurrency? currency = null, bool? isAvailable = null)
  {
    var filterBuilder = Builders<GameOffer>.Filter;
    var filter = filterBuilder.Eq(offer => offer.GameId, gameId);
    if (currency is { } requiredCurrency)
      filter &= filterBuilder.ElemMatch(offer => offer.Prices, price => price.Currency == requiredCurrency);
    if (isAvailable is { } requiredAvailability)
      filter &= filterBuilder.Eq(offer => offer.Available, requiredAvailability);

    return await _collection
      .Find(filter)
      .ToListAsync();
  }

  public async Task<Dictionary<Guid, List<GameOffer>>?> GetByGameIdManyAsync(IEnumerable<Guid> gameIds)
  {
    if (gameIds == null || !gameIds.Any())
      return null;

    var idList = gameIds.ToList();

    var filter = Builders<GameOffer>.Filter.In(offer => offer.GameId, idList);

    var offers = await _collection.Find(filter).ToListAsync();

    if (!offers.Any())
      return null;

    var grouped = offers
      .GroupBy(o => o.GameId)
      .ToDictionary(g => g.Key, g => g.ToList());

    return grouped;
  }

  public async Task<GameOffer?> GetByVendorsIdAsync(string vendorsGameId, EVendor vendor)
  {
    return await _collection
      .Find(offer => offer.VendorsGameId.Equals(vendorsGameId, StringComparison.OrdinalIgnoreCase) && offer.Vendor == vendor)
      .FirstOrDefaultAsync();
  }

  public async Task<ICollection<GameOffer>> GetByVendorsIdsAsync(IEnumerable<string> vendorsGameIds, EVendor vendor)
  {
    var idList = vendorsGameIds.Distinct().ToList();
    if (idList.Count == 0) return [];

    var filter = Builders<GameOffer>.Filter.And(
      Builders<GameOffer>.Filter.Eq(offer => offer.Vendor, vendor),
      Builders<GameOffer>.Filter.In(offer => offer.VendorsGameId, idList)
    );

    return await _collection.Find(filter).ToListAsync();
  }

  public async Task<ICollection<GameOffer>?> GetByVendorAsync(EVendor vendor)
  {
    return await _collection
      .Find(offer => offer.Vendor == vendor)
      .ToListAsync();
  }

  // The projection yields Guid.Empty (not null) when nothing matches.
  public async Task<Guid?> GetIdByGameIdAsync(Guid gameId, EVendor vendor)
  {
    var id = await _collection
      .Find(o => o.GameId.Equals(gameId) && o.Vendor == vendor)
      .Project(offer => offer.Id)
      .FirstOrDefaultAsync();
    return id == Guid.Empty ? null : id;
  }

  public async Task<Guid?> GetOfferIdByVendorsIdAsync(string vendorsGameId, EVendor vendor)
  {
    var id = await _collection
      .Find(offer => offer.VendorsGameId.Equals(vendorsGameId, StringComparison.OrdinalIgnoreCase) && offer.Vendor == vendor)
      .Project(offer => offer.Id)
      .FirstOrDefaultAsync();
    return id == Guid.Empty ? null : id;
  }

  public async Task<decimal?> GetMinimalOfferPrice(Guid gameId, ECurrency currency)
  {
    try
    {
      var filter = Builders<GameOffer>.Filter.And(
        Builders<GameOffer>.Filter.Eq(offer => offer.GameId, gameId),
        Builders<GameOffer>.Filter.ElemMatch(offer => offer.Prices, price => price.Currency == currency)
      );

      var prices = await _collection
        .Find(filter)
        .Project(offer => offer.Prices)
        .ToListAsync();

      return MinimalAmount(prices.SelectMany(offerPrices => offerPrices), currency);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex.Message);
      return null;
    }
  }

  public async Task<IEnumerable<EVendor>> GetAvailableVendorsByGameIdAsync(Guid gameId)
  {
    var filter = Builders<GameOffer>.Filter.And(
      Builders<GameOffer>.Filter.Eq(offer => offer.GameId, gameId),
      Builders<GameOffer>.Filter.Eq(offer => offer.Available, true)
    );

    var vendors = await _collection
      .Distinct(offer => offer.Vendor, filter)
      .ToListAsync();

    return vendors.Order().ToList();
  }

  // Games without available offers are absent from the result.
  public async Task<Dictionary<Guid, List<EVendor>>> GetAvailableVendorsByGameIdManyAsync(IEnumerable<Guid> gameIds)
  {
    var idList = gameIds?.Distinct().ToList() ?? [];
    if (idList.Count == 0) return [];

    var filter = Builders<GameOffer>.Filter.And(
      Builders<GameOffer>.Filter.In(offer => offer.GameId, idList),
      Builders<GameOffer>.Filter.Eq(offer => offer.Available, true)
    );

    var pairs = await _collection
      .Find(filter)
      .Project(offer => new { offer.GameId, offer.Vendor })
      .ToListAsync();

    return pairs
      .GroupBy(p => p.GameId)
      .ToDictionary(g => g.Key, g => g.Select(p => p.Vendor).Distinct().Order().ToList());
  }

  public async Task<IEnumerable<long>> GetAllVendorIds(EVendor vendor)
  {
    var filter = Builders<GameOffer>.Filter.Eq(offer => offer.Vendor, vendor);
    
    var vendorIds = await _collection
      .Find(filter)
      .Project(offer => offer.VendorsGameId)
      .ToListAsync();
    
    return vendorIds
      .Where(id => long.TryParse(id, out _))
      .Select(long.Parse);
  }

  public async Task<IEnumerable<long>> GetExistingVendorIds(IEnumerable<long> vendorIdsToCheck, EVendor vendor)
  {
    if (vendorIdsToCheck == null || !vendorIdsToCheck.Any())
      return Enumerable.Empty<long>();

    var vendorIdStrings = vendorIdsToCheck.Select(id => id.ToString()).ToList();
    var filter = Builders<GameOffer>.Filter.And(
      Builders<GameOffer>.Filter.Eq(offer => offer.Vendor, vendor),
      Builders<GameOffer>.Filter.In(offer => offer.VendorsGameId, vendorIdStrings)
    );
    
    var existingIds = await _collection
      .Find(filter)
      .Project(offer => offer.VendorsGameId)
      .ToListAsync();
    
    return existingIds
      .Select(long.Parse);
  }

  public async Task<IEnumerable<(Guid, decimal?)>> GetMinimalOfferPriceManyAsync(IEnumerable<Guid> gameIds, ECurrency currency = ECurrency.USD, EVendor? vendor = null)
  {
    var idList = gameIds?.Distinct().ToList() ?? [];
    if (idList.Count == 0) return [];

    try
    {
      var filter = Builders<GameOffer>.Filter.And(
        Builders<GameOffer>.Filter.In(offer => offer.GameId, idList),
        Builders<GameOffer>.Filter.ElemMatch(offer => offer.Prices, price => price.Currency == currency)
      );
      if (vendor.HasValue)
        filter &= Builders<GameOffer>.Filter.Eq(offer => offer.Vendor, vendor.Value);

      var offerPrices = await _collection
        .Find(filter)
        .Project(offer => new { offer.GameId, offer.Prices })
        .ToListAsync();

      var minimalByGame = offerPrices
        .GroupBy(p => p.GameId)
        .ToDictionary(g => g.Key, g => MinimalAmount(g.SelectMany(p => p.Prices), currency));

      return idList
        .Select(id => (id, minimalByGame.GetValueOrDefault(id)))
        .ToList();
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Error getting minimal offer prices for games");
      return idList.Select(id => (id, (decimal?)null)).ToList();
    }
  }

  private static decimal? MinimalAmount(IEnumerable<Price> prices, ECurrency currency)
  {
    return prices
      .Where(price => price.Currency == currency)
      .Select(price => (decimal?)price.Amount)
      .Min();
  }
}
