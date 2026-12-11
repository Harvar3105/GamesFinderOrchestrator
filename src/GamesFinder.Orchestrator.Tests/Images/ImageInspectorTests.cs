using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Services.Images;

namespace GamesFinder.Orchestrator.Tests.Images;

public class ImageInspectorTests
{
  [Fact]
  public void Inspect_Png_ReadsTypeAndDimensions()
  {
    Assert.Equal(new ImageInfo(ImageContentTypes.Png, 300, 200), ImageInspector.Inspect(TestImages.Png(300, 200)));
  }

  [Fact]
  public void Inspect_Jpeg_SkipsSegmentsBeforeTheFrameHeader()
  {
    Assert.Equal(new ImageInfo(ImageContentTypes.Jpeg, 640, 480), ImageInspector.Inspect(TestImages.Jpeg(640, 480)));
  }

  [Fact]
  public void Inspect_ExtendedWebp_ReadsCanvasSize()
  {
    Assert.Equal(new ImageInfo(ImageContentTypes.Webp, 1024, 768), ImageInspector.Inspect(TestImages.WebpExtended(1024, 768)));
  }

  [Fact]
  public void Inspect_UnknownSignature_ReturnsNull()
  {
    Assert.Null(ImageInspector.Inspect("GIF89a not supported"u8));
  }

  [Fact]
  public void Inspect_TruncatedPng_ReturnsNull()
  {
    Assert.Null(ImageInspector.Inspect(TestImages.Png(10, 10).AsSpan(0, 20)));
  }

  [Fact]
  public void Inspect_ZeroDimensions_ReturnsNull()
  {
    Assert.Null(ImageInspector.Inspect(TestImages.Png(0, 10)));
  }
}
