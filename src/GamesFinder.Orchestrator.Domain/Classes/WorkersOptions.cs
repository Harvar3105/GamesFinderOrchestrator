namespace GamesFinder.Orchestrator.Domain.Classes;

public class WorkersOptions
{
  public int InstantGamingWorkerCount { get; }
  public int? InstantGamingOverrideBatchSize { get; }
  // Upper bound of ids in one InstantGaming task, applied to the calculated and to the override batch size.
  public int InstantGamingMaxBatchSize { get; }

  public WorkersOptions(int instantGamingWorkerCount, int? instantGamingOverrideBatchSize, int instantGamingMaxBatchSize)
  {
    if (instantGamingMaxBatchSize <= 0)
      throw new ArgumentOutOfRangeException(nameof(instantGamingMaxBatchSize), "Workers:InstantGamingMaxBatchSize must be greater than zero.");

    InstantGamingWorkerCount = instantGamingWorkerCount;
    InstantGamingOverrideBatchSize = instantGamingOverrideBatchSize;
    InstantGamingMaxBatchSize = instantGamingMaxBatchSize;
  }
}
