using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class ProfilePictureRepository(IMongoDatabase database, ILogger<ProfilePictureRepository> logger)
  : IProfilePictureRepository
{
  public const string CollectionName = "profile_pictures";

  private readonly IMongoCollection<ProfilePicture> _collection = database.GetCollection<ProfilePicture>(CollectionName);

  public async Task<ProfilePicture?> GetAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    return await _collection.Find(p => p.Id == userId).FirstOrDefaultAsync(cancellationToken);
  }

  public async Task<ProfilePicture?> GetMetadataAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    return await _collection
      .Find(p => p.Id == userId)
      .Project<ProfilePicture>(Builders<ProfilePicture>.Projection.Exclude(p => p.Content))
      .FirstOrDefaultAsync(cancellationToken);
  }

  public async Task<bool> UpsertAsync(ProfilePicture profilePicture, CancellationToken cancellationToken = default)
  {
    var update = Builders<ProfilePicture>.Update
      .Set(p => p.Content, profilePicture.Content)
      .Set(p => p.ContentType, profilePicture.ContentType)
      .Set(p => p.SizeBytes, profilePicture.SizeBytes)
      .Set(p => p.Width, profilePicture.Width)
      .Set(p => p.Height, profilePicture.Height)
      .Set(p => p.ContentHash, profilePicture.ContentHash)
      .Set(p => p.UpdatedAt, profilePicture.UpdatedAt)
      .SetOnInsert(p => p.CreatedAt, profilePicture.CreatedAt);

    try
    {
      var result = await _collection.UpdateOneAsync(
        p => p.Id == profilePicture.Id,
        update,
        new UpdateOptions { IsUpsert = true },
        cancellationToken);

      return result.IsAcknowledged;
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "💥 Failed to store the profile picture of user {UserId}", profilePicture.Id);
      return false;
    }
  }

  public async Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    var result = await _collection.DeleteOneAsync(p => p.Id == userId, cancellationToken);
    return result.DeletedCount > 0;
  }
}
