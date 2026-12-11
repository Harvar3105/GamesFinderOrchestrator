using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;

public sealed record ProfilePictureUploadResult(ProfilePicture? ProfilePicture, EProfilePictureUploadError? Error)
{
  public bool Succeeded => Error is null;

  public static ProfilePictureUploadResult Success(ProfilePicture profilePicture) => new(profilePicture, null);
  public static ProfilePictureUploadResult Failure(EProfilePictureUploadError error) => new(null, error);
}
