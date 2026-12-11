using GamesFinder.Orchestrator.Domain.Classes.Entities;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.ProfilePictures;

// ContentHash is the ETag value (without quotes) that GET api/ProfilePicture/{userId} returns.
public sealed record ProfilePictureResponse(
  string ContentType,
  int Width,
  int Height,
  long SizeBytes,
  string ContentHash,
  DateTime UpdatedAt)
{
  public static ProfilePictureResponse From(ProfilePicture picture) => new(
    picture.ContentType, picture.Width, picture.Height, picture.SizeBytes, picture.ContentHash, picture.UpdatedAt);
}
