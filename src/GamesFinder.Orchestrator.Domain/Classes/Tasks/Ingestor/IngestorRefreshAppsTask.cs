using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;

// Fetch the listed Steam apps and return them as games with their Steam offers.
// The results are stored under the keys of IngestorRedisKeys and announced in the ingestor-results queue.
public class IngestorRefreshAppsTask : IngestorTask
{
  public override EIngestorTaskType TaskType => EIngestorTaskType.RefreshApps;

  // Unique Steam app ids, at most IngestorTaskLimits:AppsPerTask (configuration).
  public List<long> AppIds { get; set; } = [];
}
