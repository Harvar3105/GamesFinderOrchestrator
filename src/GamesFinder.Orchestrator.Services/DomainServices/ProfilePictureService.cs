using System.Security.Cryptography;
using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Images;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Services.Images;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.Services.DomainServices;

public class ProfilePictureService(
  IProfilePictureRepository profilePictureRepository,
  IImageMetadataRemover imageMetadataRemover,
  IOptions<ProfilePictureOptions> options) : IProfilePictureService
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

    // Metadata such as the GPS location is removed before the picture is hashed and stored.
    var cleaned = imageMetadataRemover.RemoveMetadata(bytes, image.ContentType);
    if (cleaned is null)
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.Corrupted);
    bytes = cleaned;

    // TODO: Re-encode the image on the server (e.g. with SkiaSharp) to verify that the image data decodes and to
    // normalize the stored size; the image data itself is copied without decoding now.
    var profilePicture = new ProfilePicture(userId)
    {
      Content = bytes,
      ContentType = image.ContentType,
      SizeBytes = bytes.Length,
      Width = image.Width,
      Height = image.Height,
      ContentHash = Convert.ToHexStringLower(SHA256.HashData(bytes)),
      UpdatedAt = DateTime.UtcNow
    };

    if (!await profilePictureRepository.UpsertAsync(profilePicture, cancellationToken))
      return ProfilePictureUploadResult.Failure(EProfilePictureUploadError.StorageFailed);

    return ProfilePictureUploadResult.Success(profilePicture);
  }

  public Task<ProfilePicture?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
    profilePictureRepository.GetAsync(userId, cancellationToken);

  public Task<ProfilePicture?> GetMetadataAsync(Guid userId, CancellationToken cancellationToken = default) =>
    profilePictureRepository.GetMetadataAsync(userId, cancellationToken);

  public Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken = default) =>
    profilePictureRepository.DeleteAsync(userId, cancellationToken);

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
