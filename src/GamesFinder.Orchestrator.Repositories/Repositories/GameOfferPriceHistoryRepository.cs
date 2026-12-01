using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class GameOfferPriceHistoryRepository : Repository<GameOfferPriceRecord>, IGameOfferPriceHistoryRepository
{
  public const string CollectionName = "game_offer_price_history";

  public GameOfferPriceHistoryRepository(IMongoDatabase database, ILogger<GameOfferPriceHistoryRepository> logger) : base(database, CollectionName, logger)
  {
  }

  public async Task InsertIgnoringDuplicatesAsync(IEnumerable<GameOfferPriceRecord> records)
  {
    var recordList = records.ToList();
    if (recordList.Count == 0) return;

    try
    {
      // Unordered, so a duplicate does not stop the insertion of the remaining records.
      await _collection.InsertManyAsync(recordList, new InsertManyOptions { IsOrdered = false });
    }
    catch (MongoBulkWriteException<GameOfferPriceRecord> ex)
      when (ex.WriteConcernError is null && ex.WriteErrors.All(error => error.Category == ServerErrorCategory.DuplicateKey))
    {
      _logger.LogInformation("Skipped {Count} price history records stored by a previous attempt", ex.WriteErrors.Count);
    }
  }
}
