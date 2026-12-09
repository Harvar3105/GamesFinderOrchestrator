using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;

// Stores worker results: merges them with stored entities and records offer price changes.
// Methods throw on failure so that the consumer requeues the message; repeating a save is safe.
public interface IScrapeResultsService
{
  Task SaveGamesAsync(IEnumerable<Game> scrapedGames);
  Task SaveOffersAsync(IEnumerable<GameOffer> scrapedOffers);
  // Marks stored offers the vendor no longer has as unavailable; other fields of the offers are kept.
  Task MarkOffersUnavailableAsync(EVendor vendor, IEnumerable<string> vendorsGameIds, DateTime observedAt);
}
