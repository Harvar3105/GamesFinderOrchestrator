using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;

namespace GamesFinder.Orchestrator.Ingestor.Tasks;

/// <summary>Hands task results to the Orchestrator, which stores them.</summary>
public interface IIngestorResultSink
{
  Task SaveAppsAsync(IngestorRefreshAppsTask task, IReadOnlyList<Game> games, IReadOnlyList<UnavailableSteamApp> unavailableApps);

  Task SaveChangesAsync(IngestorSyncDeltaTask task, IngestorChanges changes);
}
