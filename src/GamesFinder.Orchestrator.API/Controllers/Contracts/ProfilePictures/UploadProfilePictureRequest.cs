using System.ComponentModel.DataAnnotations;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.ProfilePictures;

// Multipart form; the format is detected from the file content, so its name and Content-Type are ignored.
public sealed class UploadProfilePictureRequest
{
  [Required] public IFormFile File { get; init; } = null!;
}
