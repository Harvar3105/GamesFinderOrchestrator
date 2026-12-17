using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

// Deliberately not an IRepository<ProfilePicture>: bulk reads would load many images into memory, and generic writes
// would bypass the validation of IProfilePictureService.
public interface IProfilePictureRepository
{
  // The profile picture with its image bytes.
  Task<ProfilePicture?> GetAsync(Guid userId, CancellationToken cancellationToken = default);
  // The profile picture without its image bytes (Content is empty).
  Task<ProfilePicture?> GetMetadataAsync(Guid userId, CancellationToken cancellationToken = default);
  // Creates or replaces the picture of the user given by profilePicture.Id; CreatedAt is kept on replacement.
  Task<bool> UpsertAsync(ProfilePicture profilePicture, CancellationToken cancellationToken = default);
  // False when the user has no profile picture.
  Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken = default);
}
