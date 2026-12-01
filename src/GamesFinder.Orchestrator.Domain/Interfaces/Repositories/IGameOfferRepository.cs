using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

public interface IGameOfferRepository : IRepository<GameOffer>
{
	Task<ICollection<GameOffer>?> GetByGameIdAsync(Guid gameId, ECurrency? currency = null, bool? isAvailable = null);
	Task<Dictionary<Guid, List<GameOffer>>?> GetByGameIdManyAsync(IEnumerable<Guid> gameIds);
	Task<ICollection<GameOffer>?> GetByVendorAsync(EVendor vendor);
	Task<GameOffer?> GetByVendorsIdAsync(string vendorsGameId, EVendor vendor);
	Task<ICollection<GameOffer>> GetByVendorsIdsAsync(IEnumerable<string> vendorsGameIds, EVendor vendor);
	Task<Guid?> GetOfferIdByVendorsIdAsync(string vendorsGameId, EVendor vendor);
	Task<bool> ExistsByVendorsIdAsync(string vendorsGameId, EVendor vendor);
	Task<bool> ExistsByGameIdAsync(Guid gameId, EVendor vendor);
	Task<long> DeleteByGameIdAsync(Guid gameId);
	Task<Guid?> GetIdByGameIdAsync(Guid gameId, EVendor vendor);
	Task<decimal?> GetMinimalOfferPrice(Guid gameId, ECurrency currency);
	Task<IEnumerable<EVendor>> GetAvailableVendorsByGameIdAsync(Guid gameId);
	Task<Dictionary<Guid, List<EVendor>>> GetAvailableVendorsByGameIdManyAsync(IEnumerable<Guid> gameIds);
	Task<IEnumerable<(Guid, decimal?)>> GetMinimalOfferPriceManyAsync(IEnumerable<Guid> gameIds, ECurrency currency = ECurrency.USD, EVendor? vendor = null);
	Task<IEnumerable<long>> GetAllVendorIds(EVendor vendor);
	Task<IEnumerable<long>> GetExistingVendorIds(IEnumerable<long> vendorIdsToCheck, EVendor vendor);
}