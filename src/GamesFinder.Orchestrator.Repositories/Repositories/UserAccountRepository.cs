using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class UserAccountRepository(IMongoDatabase database) : IUserAccountRepository
{
  private readonly IMongoCollection<UserIntegration> _integrations =
    database.GetCollection<UserIntegration>(UserIntegrationRepository.CollectionName);
  private readonly IMongoCollection<ProfilePicture> _profilePictures =
    database.GetCollection<ProfilePicture>(ProfilePictureRepository.CollectionName);
  private readonly IMongoCollection<UserData> _usersData =
    database.GetCollection<UserData>(UserDataRepository.CollectionName);

  // TODO: Wrap the deletions in a transaction once MongoDB runs as a replica set (transactions are not available on
  // a standalone server). Until then the dependent data goes first and UserData last, and all deletions are
  // idempotent, so a repeated call finishes a removal that failed halfway.
  public async Task DeleteAllUserDataAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    await _integrations.DeleteManyAsync(i => i.UserId == userId, cancellationToken);
    await _profilePictures.DeleteOneAsync(p => p.Id == userId, cancellationToken);
    await _usersData.DeleteOneAsync(u => u.Id == userId, cancellationToken);
  }
}
