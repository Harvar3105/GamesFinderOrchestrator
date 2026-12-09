using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

public interface IGameRepository : IRepository<Game>
{
	Task<Game?> GetBySteamIdAsync(long steamId);
	// Throws on failure: it is used when saving scrape results, which must be retried.
	Task<ICollection<Game>> GetBySteamIdsAsync(IEnumerable<long> steamIds);
	Task<Game?> GetByAppNameAsync(string appName);
	Task<ICollection<Game>> SearchByNameAsync(string namePart, int limit);
	Task<Guid?> GetIdBySteamIdAsync(long steamId);
	Task<List<(long, bool)>> ExistBySteamIdMany(List<long> steamIds);
	Task<bool> ExistsBySteamIdAsync(long steamId);
	Task<bool> ExistsByAppNameAsync(string appName);
	Task<IEnumerable<long>> GetAllSteamIdsAsync();
	Task<int> GetTotalGamesCountAsync();
	Task<List<string>> GetDistinctTagsAsync();
	}