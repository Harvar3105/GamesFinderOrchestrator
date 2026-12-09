namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <param name="FullSyncRequired">Steam refused to return the changes because the change number is too old.</param>
public sealed record SteamAppChanges(bool FullSyncRequired, uint CurrentChangeNumber, IReadOnlyList<uint> AppIds);
