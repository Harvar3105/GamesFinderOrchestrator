namespace GamesFinder.Orchestrator.API.Controllers.Contracts.Ingestor;

// SinceChangeNumber is null when no change number is stored yet: the sync then only stores the current one.
public sealed record IngestorSyncDeltaResponse(long? SinceChangeNumber);
