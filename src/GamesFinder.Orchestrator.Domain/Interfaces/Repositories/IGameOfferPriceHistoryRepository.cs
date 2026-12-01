using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

public interface IGameOfferPriceHistoryRepository : IRepository<GameOfferPriceRecord>
{
	// Throws on failure. Records already stored (same offer, currency and observation time) are skipped,
	// so a retried consumer message does not duplicate the history.
	Task InsertIgnoringDuplicatesAsync(IEnumerable<GameOfferPriceRecord> records);
}
