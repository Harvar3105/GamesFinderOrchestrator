using System.Security.Cryptography;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Services.DomainServices;
using GamesFinder.Orchestrator.Services.Images;
using GamesFinder.Orchestrator.Tests.Images;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Services;

public class ProfilePictureServiceTests
{
  private static readonly Guid UserId = Guid.NewGuid();

  private readonly IProfilePictureRepository _repository = Substitute.For<IProfilePictureRepository>();
  private readonly ProfilePictureOptions _options = new()
  {
    MaxSizeBytes = 1024,
    MinWidth = 64,
    MinHeight = 64,
    MaxWidth = 2048,
    MaxHeight = 2048,
    AllowedContentTypes = [ImageContentTypes.Png, ImageContentTypes.Jpeg]
  };

  public ProfilePictureServiceTests()
  {
    _repository.UpsertAsync(default!, default).ReturnsForAnyArgs(true);
  }

  private ProfilePictureService CreateService() =>
    new(_repository, new ImageMetadataRemover(), Microsoft.Extensions.Options.Options.Create(_options));

  private Task<ProfilePictureUploadResult> UploadAsync(byte[] content) =>
    CreateService().UploadAsync(UserId, new MemoryStream(content));

  [Fact]
  public async Task UploadAsync_ValidImage_StoresItWithMetadata()
  {
    var content = TestImages.Png(128, 96);

    var result = await UploadAsync(content);

    Assert.True(result.Succeeded);
    await _repository.Received(1).UpsertAsync(Arg.Is<ProfilePicture>(p =>
      p.Id == UserId &&
      p.Content.SequenceEqual(content) &&
      p.ContentType == ImageContentTypes.Png &&
      p.Width == 128 && p.Height == 96 &&
      p.SizeBytes == content.Length &&
      p.ContentHash == Convert.ToHexStringLower(SHA256.HashData(content))), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UploadAsync_ImageWithExif_IsStoredWithoutIt()
  {
    var content = TestImages.Jpeg(128, 128,
      TestImages.JpegSegment(0xE1, [.. "Exif\0\0"u8, .. TestImages.ExifTiff(1, "GPS location")]));
    var expected = TestImages.Jpeg(128, 128);

    var result = await UploadAsync(content);

    Assert.True(result.Succeeded);
    await _repository.Received(1).UpsertAsync(Arg.Is<ProfilePicture>(p =>
      p.Content.SequenceEqual(expected) &&
      p.SizeBytes == expected.Length &&
      p.ContentHash == Convert.ToHexStringLower(SHA256.HashData(expected))), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UploadAsync_TruncatedImage_IsCorrupted()
  {
    var content = TestImages.Jpeg(128, 128);

    var result = await UploadAsync(content[..^2]);

    Assert.Equal(EProfilePictureUploadError.Corrupted, result.Error);
    await _repository.DidNotReceiveWithAnyArgs().UpsertAsync(default!, default);
  }

  [Fact]
  public async Task UploadAsync_ContentOverTheLimit_IsTooLarge()
  {
    var content = new byte[_options.MaxSizeBytes + 1];
    TestImages.Png(128, 128).CopyTo(content, 0);

    Assert.Equal(EProfilePictureUploadError.TooLarge, (await UploadAsync(content)).Error);
  }

  [Fact]
  public async Task UploadAsync_EmptyContent_IsEmpty()
  {
    Assert.Equal(EProfilePictureUploadError.Empty, (await UploadAsync([])).Error);
  }

  [Fact]
  public async Task UploadAsync_NotAnImage_IsUnknownFormat()
  {
    Assert.Equal(EProfilePictureUploadError.UnknownFormat, (await UploadAsync("plain text"u8.ToArray())).Error);
  }

  [Fact]
  public async Task UploadAsync_FormatOutsideTheAllowedList_IsRejected()
  {
    Assert.Equal(EProfilePictureUploadError.FormatNotAllowed, (await UploadAsync(TestImages.WebpExtended(128, 128))).Error);
  }

  [Theory]
  [InlineData(63, 128)]
  [InlineData(128, 63)]
  [InlineData(2049, 128)]
  [InlineData(128, 2049)]
  public async Task UploadAsync_DimensionsOutOfRange_AreRejected(int width, int height)
  {
    Assert.Equal(EProfilePictureUploadError.DimensionsOutOfRange, (await UploadAsync(TestImages.Png(width, height))).Error);
  }

  [Fact]
  public async Task UploadAsync_RejectedImage_IsNotStored()
  {
    await UploadAsync(TestImages.Png(10, 10));

    await _repository.DidNotReceiveWithAnyArgs().UpsertAsync(default!, default);
  }

  [Fact]
  public async Task UploadAsync_StorageFailure_IsReported()
  {
    _repository.UpsertAsync(default!, default).ReturnsForAnyArgs(false);

    Assert.Equal(EProfilePictureUploadError.StorageFailed, (await UploadAsync(TestImages.Jpeg(128, 128))).Error);
  }
}
