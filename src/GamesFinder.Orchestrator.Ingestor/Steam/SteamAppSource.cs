using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <summary>Raw Steam data of one app.</summary>
/// <param name="ChangeNumber">PICS change number, null when PICS returned no data for the app.</param>
/// <param name="AppType">PICS app type such as <c>Game</c> or <c>DLC</c>, null when unknown.</param>
/// <param name="StoreItems">Store data per price currency; a currency is missing when the store has no data for its country.</param>
public sealed record SteamAppSource(
  uint AppId,
  uint? ChangeNumber,
  string? AppType,
  IReadOnlyList<int> GenreIds,
  IReadOnlyDictionary<ECurrency, SteamStoreItem> StoreItems);
