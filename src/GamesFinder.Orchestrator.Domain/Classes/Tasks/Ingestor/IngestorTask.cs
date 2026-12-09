using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;

// All Ingestor tasks share one queue; TaskType tells the worker which task to read.
public abstract class IngestorTask : ScrapeTask
{
  public abstract EIngestorTaskType TaskType { get; }
}
