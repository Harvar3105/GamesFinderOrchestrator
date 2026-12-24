namespace GamesFinder.Orchestrator.Domain.Enums;

public enum EWishlistChangeResult
{
  Done,
  // The wishlist item (or the integration) does not exist.
  NotFound,
  // The game is not in the catalog.
  GameNotFound,
  // The item comes from a linked platform, so a removal would be undone by the next sync; it can only be blacklisted.
  HasPlatformSources,
  // The wishlist kept changing concurrently and the change was not stored.
  Conflict
}
