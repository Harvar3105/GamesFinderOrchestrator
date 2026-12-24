using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Classes.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class UserIntegrationRepository(IMongoDatabase database) : IUserIntegrationRepository
{
  public const string CollectionName = "user_integrations";

  private const string WishlistItemsPath = $"{IHasWishlist.WishlistElement}.{IntegrationWishlist.ItemsElement}";
  private const string UserCountElement = "user_count";

  private readonly IMongoCollection<UserIntegration> _collection = database.GetCollection<UserIntegration>(CollectionName);

  private static int _bsonMappingsRegistered;

  // The platform name is the discriminator of an integration document. Call on startup, before the collection is
  // used; later calls do nothing (the BSON registrations are global and cannot be repeated).
  public static void RegisterBsonMappings()
  {
    if (Interlocked.Exchange(ref _bsonMappingsRegistered, 1) == 1) return;

    BsonSerializer.RegisterSerializer(typeof(EIntegrationPlatform), new EnumSerializer<EIntegrationPlatform>(BsonType.String));
    BsonSerializer.RegisterDiscriminatorConvention(typeof(UserIntegration),
      new ScalarDiscriminatorConvention(UserIntegration.PlatformElement));
  }

  public async Task<ICollection<UserIntegration>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    return await _collection.Find(i => i.UserId == userId).ToListAsync(cancellationToken);
  }

  public async Task<UserIntegration?> GetAsync(Guid userId, EIntegrationPlatform platform,
    CancellationToken cancellationToken = default)
  {
    return await _collection.Find(ByUserAndPlatform(userId, platform)).FirstOrDefaultAsync(cancellationToken);
  }

  public async Task<bool> ReplaceWishlistAsync(Guid userId, EIntegrationPlatform platform, IntegrationWishlist wishlist,
    CancellationToken cancellationToken = default)
  {
    var update = Builders<UserIntegration>.Update
      .Set(new StringFieldDefinition<UserIntegration, IntegrationWishlist>(IHasWishlist.WishlistElement), wishlist)
      .Set(i => i.UpdatedAt, DateTime.UtcNow);

    var result = await _collection.UpdateOneAsync(ByUserAndPlatform(userId, platform), update,
      cancellationToken: cancellationToken);
    return result.MatchedCount > 0;
  }

  public async Task<bool> SetWishlistSyncStatusAsync(Guid userId, EIntegrationPlatform platform,
    EWishlistSyncStatus status, DateTime syncedAt, CancellationToken cancellationToken = default)
  {
    var update = Builders<UserIntegration>.Update
      .Set($"{IHasWishlist.WishlistElement}.{IntegrationWishlist.SyncStatusElement}", status.ToString())
      .Set($"{IHasWishlist.WishlistElement}.{IntegrationWishlist.SyncedAtElement}", syncedAt)
      .Set(i => i.UpdatedAt, DateTime.UtcNow);

    var result = await _collection.UpdateOneAsync(ByUserAndPlatform(userId, platform), update,
      cancellationToken: cancellationToken);
    return result.MatchedCount > 0;
  }

  public async Task<bool> DeleteAsync(Guid userId, EIntegrationPlatform platform,
    CancellationToken cancellationToken = default)
  {
    var result = await _collection.DeleteOneAsync(ByUserAndPlatform(userId, platform), cancellationToken);
    return result.DeletedCount > 0;
  }

  // A platform wishlist holds an external app id once (see UserIntegrationService), so the count of items is the
  // count of users.
  public async Task<ICollection<MissingIntegrationGame>> GetMissingGamesAsync(EIntegrationPlatform platform, int limit,
    CancellationToken cancellationToken = default)
  {
    var documents = await _collection.Aggregate()
      .Match(ByPlatform(platform))
      .Unwind(WishlistItemsPath)
      .Match(new BsonDocument($"{WishlistItemsPath}.{IntegrationWishlistItem.GameIdElement}", BsonNull.Value))
      .Group(new BsonDocument
      {
        { "_id", $"${WishlistItemsPath}.{IntegrationWishlistItem.ExternalAppIdElement}" },
        { UserCountElement, new BsonDocument("$sum", 1) }
      })
      .Sort(new BsonDocument { { UserCountElement, -1 }, { "_id", 1 } })
      .Limit(limit)
      .ToListAsync(cancellationToken);

    return documents
      .Select(d => new MissingIntegrationGame(d["_id"].AsString, d[UserCountElement].AsInt32))
      .ToList();
  }

  private static FilterDefinition<UserIntegration> ByPlatform(EIntegrationPlatform platform) =>
    Builders<UserIntegration>.Filter.Eq(UserIntegration.PlatformElement, platform.ToString());

  private static FilterDefinition<UserIntegration> ByUserAndPlatform(Guid userId, EIntegrationPlatform platform) =>
    Builders<UserIntegration>.Filter.And(
      Builders<UserIntegration>.Filter.Eq(i => i.UserId, userId),
      ByPlatform(platform));
}
