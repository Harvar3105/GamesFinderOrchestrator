using GamesFinder.Orchestrator.Domain.Classes.Ingestor;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;

public interface IIngestorService
{
  // Splits the app ids into IngestorRefreshAppsTask batches; returns the number of published tasks.
  Task<int> PublishRefreshAppsAsync(IEnumerable<long> appIds);

  // Publishes an IngestorSyncDeltaTask from the stored change number; returns that change number.
  Task<long?> PublishSyncDeltaAsync();

  // Requests the changed apps, then stores the new change number. Throws on failure; repeating it is safe.
  Task ApplyChangesAsync(IngestorChanges changes);
}
