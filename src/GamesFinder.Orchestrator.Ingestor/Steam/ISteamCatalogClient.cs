namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <summary>An anonymous Steam session.</summary>
public interface ISteamCatalogClient : IAsyncDisposable
{
  /// <summary>False after Steam closed the connection; such a client must be replaced.</summary>
  bool IsConnected { get; }

  Task<SteamAppChanges> GetAppChangesSinceAsync(uint changeNumber, CancellationToken cancellationToken);

  /// <summary>Returns one source per requested app id, in the request order.</summary>
  Task<IReadOnlyList<SteamAppSource>> GetAppsAsync(IReadOnlyList<uint> appIds, CancellationToken cancellationToken);

  /// <summary>English names of the Steam user tags by tag id.</summary>
  Task<IReadOnlyDictionary<uint, string>> GetTagNamesAsync(CancellationToken cancellationToken);
}
