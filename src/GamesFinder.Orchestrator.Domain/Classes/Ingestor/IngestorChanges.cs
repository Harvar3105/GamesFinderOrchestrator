namespace GamesFinder.Orchestrator.Domain.Classes.Ingestor;

// Result of an IngestorSyncDeltaTask.
public class IngestorChanges
{
  public long? SinceChangeNumber { get; set; }

  // The Steam change number the catalog is in sync with once the changed apps are refreshed.
  public long CurrentChangeNumber { get; set; }

  // Steam refused to return the changes because SinceChangeNumber is too old; AppIds is empty then.
  public bool FullSyncRequired { get; set; }

  public List<long> AppIds { get; set; } = [];
}
