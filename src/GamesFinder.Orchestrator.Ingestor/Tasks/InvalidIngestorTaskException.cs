namespace GamesFinder.Orchestrator.Ingestor.Tasks;

/// <summary>The task message cannot be processed at all; it is dropped without a retry.</summary>
public sealed class InvalidIngestorTaskException(string message, Exception? innerException = null)
  : Exception(message, innerException);
