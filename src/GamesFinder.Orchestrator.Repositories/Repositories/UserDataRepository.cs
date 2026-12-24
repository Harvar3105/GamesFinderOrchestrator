using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class UserDataRepository : Repository<UserData>, IUserDataRepository
{
  public const string CollectionName = "users_data";

  private const int DuplicateKeyErrorCode = 11000;

  public UserDataRepository(IMongoDatabase database, ILogger<Repository<UserData>> logger) : base(database, CollectionName, logger)
  {
  }

  // Throws on failures other than a concurrent change: retrying them as conflicts would hide them.
  public async Task<bool> TryReplaceWishlistAsync(Guid userId, long expectedVersion, List<UserWishlistItem> wishlist,
    CancellationToken cancellationToken = default)
  {
    var filterBuilder = Builders<UserData>.Filter;
    var versionFilter = expectedVersion == 0
      // Documents written before the wishlist existed have no version.
      ? filterBuilder.Or(
        filterBuilder.Eq(u => u.WishlistVersion, 0),
        filterBuilder.Exists(UserData.WishlistVersionElement, false))
      : filterBuilder.Eq(u => u.WishlistVersion, expectedVersion);
    var filter = filterBuilder.And(filterBuilder.Eq(u => u.Id, userId), versionFilter);

    var now = DateTime.UtcNow;
    var update = Builders<UserData>.Update
      .Set(u => u.Wishlist, wishlist)
      .Set(u => u.WishlistVersion, expectedVersion + 1)
      .Set(u => u.UpdatedAt, now)
      .SetOnInsert(u => u.CreatedAt, now);

    try
    {
      // With a version that changed, the filter matches nothing and the upsert tries to insert a document with the
      // same Id, which fails with a duplicate key error.
      var result = await _collection.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = true },
        cancellationToken);
      return result.MatchedCount > 0 || result.UpsertedId is not null;
    }
    catch (MongoWriteException ex) when (ex.WriteError.Code == DuplicateKeyErrorCode)
    {
      return false;
    }
  }

  public Task<bool> HideGameAsync(Guid userId, Guid gameId)
  {
    return UpsertAsync(userId, Builders<UserData>.Update.AddToSet(u => u.HiddenGameIds, gameId));
  }

  public Task<bool> UnhideGameAsync(Guid userId, Guid gameId)
  {
    return UpsertAsync(userId, Builders<UserData>.Update.Pull(u => u.HiddenGameIds, gameId));
  }

  public Task<bool> UpdatePreferencesAsync(Guid userId, ECurrency preferredCurrency, string? region)
  {
    var update = Builders<UserData>.Update
      .Set(u => u.PreferredCurrency, preferredCurrency)
      .Set(u => u.Region, region?.ToUpperInvariant());

    return UpsertAsync(userId, update);
  }

  private async Task<bool> UpsertAsync(Guid userId, UpdateDefinition<UserData> update,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var now = DateTime.UtcNow;
      update = update
        .Set(u => u.UpdatedAt, now)
        .SetOnInsert(u => u.CreatedAt, now);

      var result = await _collection.UpdateOneAsync(
        u => u.Id == userId,
        update,
        new UpdateOptions { IsUpsert = true },
        cancellationToken);

      return result.IsAcknowledged;
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "💥 Failed to update user data {UserId}", userId);
      return false;
    }
  }
}
