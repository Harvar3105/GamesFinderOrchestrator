using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;

// Find the Steam apps changed since the stored change number. The result is one IngestorChanges stored under
// RedisResultKey and announced in the ingestor-changes queue; the Orchestrator then requests the changed apps.
public class IngestorSyncDeltaTask : IngestorTask
{
  public override EIngestorTaskType TaskType => EIngestorTaskType.SyncDelta;

  // Null when no change number is stored yet: the worker then returns only the current change number.
  public long? SinceChangeNumber { get; set; }
}
