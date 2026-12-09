using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Domain.Classes;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class GameRepository : Repository<Game>, IGameRepository
{
  public const string CollectionName = "games";

  public GameRepository(IMongoDatabase database, ILogger<GameRepository> logger) : base(database, CollectionName, logger)
  {
    
  }

  public async Task<Game?> GetBySteamIdAsync(long steamId)
  {
    try
    {
      return await _collection
        .Find(g => g.SteamID == steamId)
        .FirstOrDefaultAsync();
    }
    catch (Exception ex)
    {
      _logger.LogError(ex.Message);
      return null;
    }
  }

  public async Task<ICollection<Game>> GetBySteamIdsAsync(IEnumerable<long> steamIds)
  {
    var steamIdList = steamIds.Distinct().ToList();
    if (steamIdList.Count == 0) return [];

    return await _collection
      .Find(Builders<Game>.Filter.In(g => g.SteamID, steamIdList))
      .ToListAsync();
  }



  // Exceptions are not swallowed: the workers treat 404 as "not stored" and do not retry it,
  // so a database error must not look like a missing game.
  public async Task<bool> ExistsByAppNameAsync(string appName)
  {
    var filter = BuildAppNameFilter(appName);
    if (filter is null) return false;
    return await _collection.Find(filter).AnyAsync();
  }

  // Links a vendor title (e.g. an InstantGaming product name) to a stored game. A stored name matches
  // when it equals a whole-word sequence of the title, so "Fe" does not match "Fear the Wolves".
  // The most specific match wins: "Portal 2" over "Portal" for "Portal 2", then base games over DLCs.
  public async Task<Game?> GetByAppNameAsync(string appName)
  {
    var filter = BuildAppNameFilter(appName);
    if (filter is null) return null;

    var matches = await _collection.Find(filter).ToListAsync();
    return matches
      .OrderByDescending(g => g.NormalizedName.Length)
      .ThenBy(g => g.IsDLC)
      .FirstOrDefault();
  }

  private static FilterDefinition<Game>? BuildAppNameFilter(string appName)
  {
    var candidates = GameNameNormalizer.GetWordSequences(appName);
    if (candidates.Count == 0) return null;
    return Builders<Game>.Filter.In(Game.NormalizedNameElement, candidates);
  }

  // TODO: Implement FuzzySearch so names with typos or different word order are matched too
  // (e.g. MongoDB Atlas Search with `fuzzy` options or a trigram index).
  public async Task<ICollection<Game>> SearchByNameAsync(string namePart, int limit)
  {
    var pattern = new BsonRegularExpression(Regex.Escape(namePart), "i");
    return await _collection
      .Find(Builders<Game>.Filter.Regex(g => g.Name, pattern))
      .SortBy(g => g.Name)
      .Limit(limit)
      .ToListAsync();
  }

  public async Task<List<(long, bool)>> ExistBySteamIdMany(List<long> steamIds)
  {
    var filter = Builders<Game>.Filter.In(g => g.SteamID, steamIds);
    var existingIds = await _collection
        .Find(filter)
        .Project(g => g.SteamID)
        .ToListAsync();

    return steamIds
        .Select(id => (id, existingIds.Contains(id)))
        .ToList();
  }

  public async Task<bool> ExistsBySteamIdAsync(long steamId)
  {
    var filter = Builders<Game>.Filter.Eq(g => g.SteamID, steamId);
    return await _collection.Find(filter).AnyAsync();
  }

  public async Task<IEnumerable<long>> GetAllSteamIdsAsync()
  {
    return await _collection
      .Find(_ => true)
      .Project(g => g.SteamID)
      .ToListAsync();
  }
  public async Task<(bool, string)> GetExistBySteamIdAsync(long steamId)
  {
    var id = await _collection
      .Find(g => g.SteamID == steamId)
      .Project(g => g.Id)
      .FirstOrDefaultAsync();

    if (id == Guid.Empty)
      return (false, string.Empty);

    var idString = id.ToString();
    if (string.IsNullOrWhiteSpace(idString))
      return (false, string.Empty);

    return (true, idString);
  }

  public async Task<Guid?> GetIdBySteamIdAsync(long steamId)
  {
    var id = await _collection
      .Find(g => g.SteamID == steamId)
      .Project(g => g.Id)
      .FirstOrDefaultAsync();
    if (id != Guid.Empty) return id;
    else return null;
  }

  // Distinct over an array field returns its individual elements. Games without metadata are skipped.
  // Exceptions are not swallowed so that callers do not cache an empty list on a database error.
  public async Task<List<string>> GetDistinctTagsAsync()
  {
    var tags = await (await _collection
      .DistinctAsync<string>("store_metadata.tags", FilterDefinition<Game>.Empty))
      .ToListAsync();

    return tags
      .Where(tag => !string.IsNullOrWhiteSpace(tag))
      .Order(StringComparer.OrdinalIgnoreCase)
      .ToList();
  }

  public async Task<int> GetTotalGamesCountAsync()
  {
    try
    {
      var count = await _collection.CountDocumentsAsync(_ => true);
      return (int)count;
    }
    catch (Exception ex)
    {
      _logger.LogError(ex.Message);
      return 0;
    }
  }
}
