namespace GamesFinder.Orchestrator.Domain.Classes.Integrations;

// A game of platform wishlists that the GamesFinder catalog does not have, with the number of users who wish for it.
public sealed record MissingIntegrationGame(string ExternalAppId, int UserCount);
