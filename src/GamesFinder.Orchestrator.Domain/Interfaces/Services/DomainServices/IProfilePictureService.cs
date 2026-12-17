using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;

// Profile pictures of users, stored apart from UserData (see ProfilePicture).
public interface IProfilePictureService
{
  // Validates the image (size, format detected from the content, dimensions) and replaces the user's profile picture.
  Task<ProfilePictureUploadResult> UploadAsync(Guid userId, Stream content, CancellationToken cancellationToken = default);
  // The profile picture with its image bytes.
  Task<ProfilePicture?> GetAsync(Guid userId, CancellationToken cancellationToken = default);
  // The profile picture without its image bytes (Content is empty).
  Task<ProfilePicture?> GetMetadataAsync(Guid userId, CancellationToken cancellationToken = default);
  // False when the user has no profile picture.
  Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken = default);
}
