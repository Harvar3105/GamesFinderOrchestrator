namespace GamesFinder.Orchestrator.Domain.Classes.Ingestor;

// A requested Steam app without public data (removed, unknown or hidden); its stored Steam offer becomes unavailable.
public class UnavailableSteamApp
{
  public long SteamId { get; set; }

  public DateTime ObservedAt { get; set; }
}
