using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <param name="Game">The mapped game with its Steam offer in <see cref="Game.Offers"/>; set only for <see cref="ESteamAppMappingOutcome.Mapped"/>.</param>
public sealed record SteamAppMappingResult(ESteamAppMappingOutcome Outcome, Game? Game);
