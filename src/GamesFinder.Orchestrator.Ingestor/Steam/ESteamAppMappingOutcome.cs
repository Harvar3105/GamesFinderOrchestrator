namespace GamesFinder.Orchestrator.Ingestor.Steam;

public enum ESteamAppMappingOutcome
{
  /// <summary>The app is a game or a DLC with public store data.</summary>
  Mapped,

  /// <summary>Steam has no public data for the app; its stored Steam offer is marked unavailable.</summary>
  Unavailable,

  /// <summary>The app is neither a game nor a DLC.</summary>
  Skipped,
}
