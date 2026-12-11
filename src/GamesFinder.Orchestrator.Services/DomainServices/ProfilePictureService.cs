using System.Security.Cryptography;
using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Services.Images;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.Services.DomainServices;

public class ProfilePictureService(IUserDataRepository userDataRepository, IOptions<ProfilePictureOptions> options) : IProfilePictureService
{
  private const int ReadBufferSize = 81920;

  private readonly ProfilePictureOptions _options = options.Value;

  public async Task<ProfilePictureUploadResult> UploadAsync(Guid userId, Stream content,
    CancellationToken cancellationToken = default)
  {
    var bytes = await ReadWithLimitAsync(content, _options.MaxSizeBytes, cancellationToken);
    if (bytes is null)
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.TooLarge);
    if (bytes.Length == 0)
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.Empty);

    var image = ImageInspector.Inspect(bytes);
    if (image is null)
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.UnknownFormat);
    if (!_options.IsAllowed(image.ContentType))
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.FormatNotAllowed);
    if (image.Width < _options.MinWidth || image.Width > _options.MaxWidth ||
        image.Height < _options.MinHeight || image.Height > _options.MaxHeight)
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.DimensionsOutOfRange);

    // TODO: Re-encode the image on the server (e.g. with SkiaSharp) to drop EXIF metadata such as GPS location,
    // discard data appended after the image and normalize the stored size; only the header is validated now.
    var profilePicture = new ProfilePicture
    {
      Content = bytes,
      ContentType = image.ContentType,
      SizeBytes = bytes.Length,
      Width = image.Width,
      Height = image.Height,
      ContentHash = Convert.ToHexStringLower(SHA256.HashData(bytes)),
      UpdatedAt = DateTime.UtcNow
    };

    if (!await userDataRepository.SetProfilePictureAsync(userId, profilePicture, cancellationToken))
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.StorageFailed);

    return ProfilePictureUploadResult.Success(profilePicture);
  }

  public Task<ProfilePicture?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
    userDataRepository.GetProfilePictureAsync(userId, cancellationToken);

  public Task<ProfilePicture?> GetMetadataAsync(Guid userId, CancellationToken cancellationToken = default) =>
    userDataRepository.GetProfilePictureMetadataAsync(userId, cancellationToken);

  public Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken = default) =>
    userDataRepository.DeleteProfilePictureAsync(userId, cancellationToken);

  // Null when the content is larger than maxBytes; reading stops there.
  private static async Task<byte[]?> ReadWithLimitAsync(Stream content, long maxBytes,
    CancellationToken cancellationToken)
  {
    using var buffer = new MemoryStream();
    var chunk = new byte[ReadBufferSize];
    int read;
    while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
    {
      if (buffer.Length + read > maxBytes)
        return null;
      buffer.Write(chunk, 0, read);
    }

    return buffer.ToArray();
  }
}
