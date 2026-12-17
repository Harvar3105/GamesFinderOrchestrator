using System.Buffers.Binary;
using System.Text;
using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Services.Images;

namespace GamesFinder.Orchestrator.Tests.Images;

public class ImageMetadataRemoverTests
{
  private const string Secret = "SECRET";
  private static readonly byte[] TrailingData = Encoding.ASCII.GetBytes("appended " + Secret);
  private static readonly byte[] ExifHeader = "Exif\0\0"u8.ToArray();
  private static readonly byte[] IccProfile = Encoding.ASCII.GetBytes("icc profile");

  private readonly ImageMetadataRemover _remover = new();

  // The little-endian TIFF structure with only the orientation that the remover writes.
  private static byte[] OrientationTiff(ushort orientation)
  {
    var tiff = new byte[26];
    "II"u8.CopyTo(tiff);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(2), 42);
    BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), 8);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(8), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(10), 0x0112);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(12), 3);
    BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(14), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(18), orientation);
    return tiff;
  }

  private static byte[] Text(string value) => Encoding.ASCII.GetBytes(value);

  private static bool Contains(byte[] data, string text) => data.AsSpan().IndexOf(Text(text)) >= 0;

  [Fact]
  public void Jpeg_MetadataAndTrailingData_AreRemoved()
  {
    var image = TestImages.Jpeg(640, 480,
      TestImages.JpegSegment(0xE1, [.. ExifHeader, .. TestImages.ExifTiff(1, "GPS " + Secret)]),
      TestImages.JpegSegment(0xE1, Text("http://ns.adobe.com/xap/1.0/\0xmp " + Secret)),
      TestImages.JpegSegment(0xFE, Text("comment " + Secret)),
      TestImages.JpegSegment(0xED, Text("Photoshop 3.0\0" + Secret)),
      TestImages.JpegSegment(0xE2, Text("MPF\0second image " + Secret)));

    var result = _remover.RemoveMetadata([.. image, .. TrailingData], ImageContentTypes.Jpeg);

    Assert.Equal(TestImages.Jpeg(640, 480), result);
  }

  [Fact]
  public void Jpeg_ColorSegments_AreKept()
  {
    var image = TestImages.Jpeg(640, 480,
      TestImages.JpegSegment(0xE2, [.. Text("ICC_PROFILE\0"), .. IccProfile]),
      TestImages.JpegSegment(0xEE, Text("Adobe color transform")));

    Assert.Equal(image, _remover.RemoveMetadata(image, ImageContentTypes.Jpeg));
  }

  [Fact]
  public void Jpeg_Orientation_IsKeptWithoutOtherExifFields()
  {
    var image = TestImages.Jpeg(640, 480,
      TestImages.JpegSegment(0xE1, [.. ExifHeader, .. TestImages.ExifTiff(6, "GPS " + Secret)]));

    var result = _remover.RemoveMetadata(image, ImageContentTypes.Jpeg);

    Assert.Equal(TestImages.Jpeg(640, 480, TestImages.JpegSegment(0xE1, [.. ExifHeader, .. OrientationTiff(6)])), result);
  }

  [Fact]
  public void Jpeg_Result_IsStillInspectable()
  {
    var image = TestImages.Jpeg(640, 480, TestImages.JpegSegment(0xFE, Text("comment")));

    var result = _remover.RemoveMetadata(image, ImageContentTypes.Jpeg);

    Assert.Equal(new ImageInfo(ImageContentTypes.Jpeg, 640, 480), ImageInspector.Inspect(result!));
  }

  [Fact]
  public void Jpeg_WithoutEndOfImage_IsRejected()
  {
    var image = TestImages.Jpeg(640, 480);

    Assert.Null(_remover.RemoveMetadata(image.AsSpan(0, image.Length - 2), ImageContentTypes.Jpeg));
  }

  [Fact]
  public void Jpeg_SegmentLongerThanTheFile_IsRejected()
  {
    var image = TestImages.Jpeg(640, 480);

    Assert.Null(_remover.RemoveMetadata(image.AsSpan(0, 10), ImageContentTypes.Jpeg));
  }

  [Fact]
  public void Png_MetadataAndTrailingData_AreRemoved()
  {
    var image = TestImages.Png(300, 200,
      ("iCCP", IccProfile),
      ("tEXt", Text("Author\0" + Secret)),
      ("zTXt", Text("Comment\0\0" + Secret)),
      ("iTXt", Text("XML:com.adobe.xmp\0\0\0\0\0" + Secret)),
      ("tIME", [0x07, 0xEA, 0x0C, 0x11, 0x0A, 0x00, 0x00]),
      ("eXIf", TestImages.ExifTiff(1, "GPS " + Secret)),
      ("prVt", Text(Secret)),
      ("pHYs", [0, 0, 0x0B, 0x13, 0, 0, 0x0B, 0x13, 1]));

    var result = _remover.RemoveMetadata([.. image, .. TrailingData], ImageContentTypes.Png);

    Assert.Equal(TestImages.Png(300, 200, ("iCCP", IccProfile), ("pHYs", [0, 0, 0x0B, 0x13, 0, 0, 0x0B, 0x13, 1])), result);
  }

  [Fact]
  public void Png_Orientation_IsKeptWithoutOtherExifFields()
  {
    var image = TestImages.Png(300, 200, ("eXIf", TestImages.ExifTiff(8, "GPS " + Secret)));

    var result = _remover.RemoveMetadata(image, ImageContentTypes.Png)!;

    Assert.False(Contains(result, Secret));
    // The chunk is length (4), type (4), data and a CRC (4) computed over the type and the data.
    var chunkStart = result.AsSpan().IndexOf("eXIf"u8) - 4;
    Assert.Equal(26u, BinaryPrimitives.ReadUInt32BigEndian(result.AsSpan(chunkStart)));
    Assert.Equal(OrientationTiff(8), result.AsSpan(chunkStart + 8, 26).ToArray());
    // Reference value computed with zlib's crc32.
    Assert.Equal(0xA2C2031Bu,BinaryPrimitives.ReadUInt32BigEndian(result.AsSpan(chunkStart + 34)));
    Assert.Equal(TestImages.Png(300, 200).Length + 38, result.Length);
  }

  [Fact]
  public void Png_UnknownCriticalChunk_IsRejected()
  {
    Assert.Null(_remover.RemoveMetadata(TestImages.Png(300, 200, ("ABCD", [1, 2, 3])), ImageContentTypes.Png));
  }

  [Fact]
  public void Png_WithoutEnd_IsRejected()
  {
    var image = TestImages.Png(300, 200);

    Assert.Null(_remover.RemoveMetadata(image.AsSpan(0, image.Length - 12), ImageContentTypes.Png));
  }

  [Fact]
  public void Webp_MetadataAndTrailingData_AreRemoved()
  {
    const byte iccExifXmpFlags = 0x20 | 0x08 | 0x04;
    var image = TestImages.WebpExtended(1024, 768, iccExifXmpFlags,
      ("ICCP", IccProfile),
      ("EXIF", TestImages.ExifTiff(1, "GPS " + Secret)),
      ("XMP ", Text("<x:xmpmeta>" + Secret + "</x:xmpmeta>")),
      ("ABCD", Text(Secret)));

    var result = _remover.RemoveMetadata([.. image, .. TrailingData], ImageContentTypes.Webp);

    Assert.Equal(TestImages.WebpExtended(1024, 768, 0x20, ("ICCP", IccProfile)), result);
  }

  [Fact]
  public void Webp_Orientation_IsKeptWithoutOtherExifFields()
  {
    var image = TestImages.WebpExtended(1024, 768, 0x08,
      ("EXIF", [.. ExifHeader, .. TestImages.ExifTiff(3, "GPS " + Secret)]));

    var result = _remover.RemoveMetadata(image, ImageContentTypes.Webp);

    Assert.Equal(TestImages.WebpExtended(1024, 768, 0x08, ("EXIF", OrientationTiff(3))), result);
  }

  [Fact]
  public void Webp_ChunkBeyondTheRiffSize_IsRejected()
  {
    var image = TestImages.WebpExtended(1024, 768);
    BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(4), 20);

    Assert.Null(_remover.RemoveMetadata(image, ImageContentTypes.Webp));
  }

  [Fact]
  public void UnsupportedContentType_Throws()
  {
    Assert.Throws<ArgumentException>(() => _remover.RemoveMetadata([1, 2, 3], "image/gif"));
  }
}
