namespace GamesFinder.Orchestrator.Ingestor.Steam;

public interface ISteamCatalogClientFactory
{
  Task<ISteamCatalogClient> ConnectAsync(CancellationToken cancellationToken);
}
