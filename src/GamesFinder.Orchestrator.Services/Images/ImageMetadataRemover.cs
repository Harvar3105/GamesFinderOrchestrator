using System.Buffers.Binary;
using System.Text;
using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Domain.Interfaces.Images;

namespace GamesFinder.Orchestrator.Services.Images;

// Rebuilds the file from an allow-list of segments (JPEG) or chunks (PNG, WebP): everything that is not needed to
// show the image is dropped, unknown parts included, and nothing after the end of the image is copied. The image
// data is copied as it is, so the image is not decoded and loses no quality.
public class ImageMetadataRemover : IImageMetadataRemover
{
  public byte[]? RemoveMetadata(ReadOnlySpan<byte> image, string contentType) => contentType switch
  {
    ImageContentTypes.Jpeg => RemoveFromJpeg(image),
    ImageContentTypes.Png => RemoveFromPng(image),
    ImageContentTypes.Webp => RemoveFromWebp(image),
    _ => throw new ArgumentException($"Unsupported content type {contentType}.", nameof(contentType))
  };

  #region JPEG

  private const byte JpegApp0 = 0xE0;
  private const byte JpegApp1 = 0xE1;
  private const byte JpegApp2 = 0xE2;
  private const byte JpegApp14 = 0xEE;
  private const byte JpegApp15 = 0xEF;
  private const byte JpegComment = 0xFE;
  private const byte JpegStartOfImage = 0xD8;
  private const byte JpegEndOfImage = 0xD9;
  private const byte JpegStartOfScan = 0xDA;

  private static ReadOnlySpan<byte> JfifIdentifier => "JFIF\0"u8;
  private static ReadOnlySpan<byte> IccProfileIdentifier => "ICC_PROFILE\0"u8;
  // Needed by decoders to pick the color transform of the image data.
  private static ReadOnlySpan<byte> AdobeIdentifier => "Adobe"u8;

  private static byte[]? RemoveFromJpeg(ReadOnlySpan<byte> data)
  {
    if (data.Length < 4 || data[0] != 0xFF || data[1] != JpegStartOfImage)
      return null;

    using var output = new MemoryStream(data.Length);
    output.Write([0xFF, JpegStartOfImage]);
    var exifSeen = false;
    var position = 2;

    while (true)
    {
      if (position >= data.Length || data[position] != 0xFF)
        return null;

      // Fill bytes before a marker are not copied.
      while (position < data.Length && data[position] == 0xFF)
        position++;
      if (position >= data.Length)
        return null;

      var marker = data[position++];
      if (marker == JpegEndOfImage)
      {
        output.Write([0xFF, JpegEndOfImage]);
        return output.ToArray();
      }
      if (marker is 0x00 or JpegStartOfImage)
        return null;

      // Standalone markers carry no length field.
      if (marker == 0x01 || marker is >= 0xD0 and <= 0xD7)
      {
        output.Write([0xFF, marker]);
        continue;
      }

      if (position + 2 > data.Length)
        return null;
      var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(position, 2));
      if (segmentLength < 2 || position + segmentLength > data.Length)
        return null;
      var segmentEnd = position + segmentLength;
      var payload = data[(position + 2)..segmentEnd];

      if (marker == JpegApp1 && payload.StartsWith(ExifOrientation.ExifHeader))
      {
        // Only the orientation of the first EXIF segment is kept, written in its place.
        if (!exifSeen && ExifOrientation.Read(payload) is { } orientation and not ExifOrientation.Normal)
          WriteJpegExif(output, orientation);
        exifSeen = true;
      }
      else if (IsKeptJpegSegment(marker, payload))
      {
        output.Write([0xFF, marker]);
        output.Write(data[position..segmentEnd]);
      }

      position = segmentEnd;

      if (marker == JpegStartOfScan)
      {
        var scanEnd = FindJpegScanEnd(data, position);
        if (scanEnd < 0)
          return null;
        output.Write(data[position..scanEnd]);
        position = scanEnd;
      }
    }
  }

  // APPn segments and comments carry metadata; the ones needed to show the image are kept by their identifier.
  // XMP (APP1), the multi-picture format with extra images (APP2), Photoshop data (APP13) and others are dropped.
  private static bool IsKeptJpegSegment(byte marker, ReadOnlySpan<byte> payload) => marker switch
  {
    JpegApp0 => payload.StartsWith(JfifIdentifier),
    JpegApp2 => payload.StartsWith(IccProfileIdentifier),
    JpegApp14 => payload.StartsWith(AdobeIdentifier),
    >= JpegApp0 and <= JpegApp15 => false,
    JpegComment => false,
    _ => true
  };

  // The position of the marker that ends the entropy-coded data of a scan, or -1 when the data is truncated.
  // Inside the data 0xFF is followed by a stuffed 0x00 or by a restart marker (D0..D7).
  private static int FindJpegScanEnd(ReadOnlySpan<byte> data, int start)
  {
    var position = start;
    while (position < data.Length)
    {
      var offset = data[position..].IndexOf((byte)0xFF);
      if (offset < 0)
        return -1;
      position += offset;

      var next = position + 1;
      while (next < data.Length && data[next] == 0xFF)
        next++;
      if (next >= data.Length)
        return -1;

      if (data[next] == 0x00 || data[next] is >= 0xD0 and <= 0xD7)
      {
        position = next + 1;
        continue;
      }

      return position;
    }

    return -1;
  }

  private static void WriteJpegExif(MemoryStream output, ushort orientation)
  {
    var tiff = ExifOrientation.CreateTiff(orientation);
    Span<byte> header = stackalloc byte[4];
    header[0] = 0xFF;
    header[1] = JpegApp1;
    BinaryPrimitives.WriteUInt16BigEndian(header[2..], (ushort)(2 + ExifOrientation.ExifHeader.Length + tiff.Length));
    output.Write(header);
    output.Write(ExifOrientation.ExifHeader);
    output.Write(tiff);
  }

  #endregion

  #region PNG

  private const int PngChunkOverhead = 12; // length (4) + type (4) + CRC (4)

  private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

  // Chunks needed to show the image, its colors and its animation (APNG). Text chunks (tEXt, zTXt, iTXt), tIME,
  // eXIf (replaced by the orientation only) and all unknown ancillary chunks are dropped.
  private static readonly HashSet<string> KeptPngChunks =
  [
    "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "cHRM", "gAMA", "iCCP", "sBIT", "sRGB", "cICP", "mDCV", "cLLI", "bKGD",
    "pHYs", "acTL", "fcTL", "fdAT"
  ];

  private static readonly uint[] PngCrcTable = CreatePngCrcTable();

  private static byte[]? RemoveFromPng(ReadOnlySpan<byte> data)
  {
    if (!data.StartsWith(PngSignature))
      return null;

    using var output = new MemoryStream(data.Length);
    output.Write(PngSignature);
    var exifSeen = false;
    var position = PngSignature.Length;

    while (position + PngChunkOverhead <= data.Length)
    {
      var length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(position, 4));
      if (length > data.Length - position - PngChunkOverhead)
        return null;

      var chunkEnd = position + PngChunkOverhead + (int)length;
      var type = Encoding.ASCII.GetString(data.Slice(position + 4, 4));
      if (!type.All(char.IsAsciiLetter) || (position == PngSignature.Length && type != "IHDR"))
        return null;

      if (type == "eXIf")
      {
        var payload = data.Slice(position + 8, (int)length);
        if (!exifSeen && ExifOrientation.Read(payload) is { } orientation and not ExifOrientation.Normal)
          WritePngChunk(output, "eXIf"u8, ExifOrientation.CreateTiff(orientation));
        exifSeen = true;
      }
      else if (KeptPngChunks.Contains(type))
      {
        output.Write(data[position..chunkEnd]);
      }
      // A critical chunk (uppercase first letter) that is unknown cannot be dropped without breaking the image.
      else if (char.IsUpper(type[0]))
      {
        return null;
      }

      if (type == "IEND")
        return output.ToArray();

      position = chunkEnd;
    }

    return null;
  }

  private static void WritePngChunk(MemoryStream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
  {
    Span<byte> field = stackalloc byte[4];
    BinaryPrimitives.WriteUInt32BigEndian(field, (uint)payload.Length);
    output.Write(field);
    output.Write(type);
    output.Write(payload);
    BinaryPrimitives.WriteUInt32BigEndian(field, PngCrc(type, payload));
    output.Write(field);
  }

  // CRC-32 (ISO 3309) of the chunk type and data, as the PNG specification defines it.
  private static uint PngCrc(ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
  {
    var crc = 0xFFFFFFFFu;
    foreach (var value in type)
      crc = PngCrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
    foreach (var value in payload)
      crc = PngCrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
    return crc ^ 0xFFFFFFFFu;
  }

  private static uint[] CreatePngCrcTable()
  {
    var table = new uint[256];
    for (uint index = 0; index < table.Length; index++)
    {
      var value = index;
      for (var bit = 0; bit < 8; bit++)
        value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
      table[index] = value;
    }

    return table;
  }

  #endregion

  #region WebP

  private const int RiffHeaderSize = 12; // "RIFF" + size (4) + "WEBP"
  private const int RiffChunkHeaderSize = 8; // FourCC + size (4)
  private const byte Vp8xExifFlag = 0x08;
  private const byte Vp8xXmpFlag = 0x04;

  // Image data, alpha, animation and the color profile. EXIF (replaced by the orientation only), XMP and unknown
  // chunks are dropped.
  private static readonly HashSet<string> KeptWebpChunks = ["VP8 ", "VP8L", "VP8X", "ALPH", "ANIM", "ANMF", "ICCP"];

  private static byte[]? RemoveFromWebp(ReadOnlySpan<byte> data)
  {
    if (data.Length < RiffHeaderSize || !data.StartsWith("RIFF"u8) || !data.Slice(8, 4).SequenceEqual("WEBP"u8))
      return null;

    var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
    if (riffSize < 4 || riffSize > data.Length - 8)
      return null;
    // Data after the declared RIFF size is not part of the image and is not copied.
    var end = 8 + (int)riffSize;

    using var output = new MemoryStream(end);
    output.Write(data[..RiffHeaderSize]);
    var vp8xFlagsPosition = -1;
    var exifSeen = false;
    var exifWritten = false;
    var imageFound = false;
    var position = RiffHeaderSize;

    while (position < end)
    {
      if (position + RiffChunkHeaderSize > end)
        return null;

      var fourCc = Encoding.ASCII.GetString(data.Slice(position, 4));
      var size = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(position + 4, 4));
      if (size > end - position - RiffChunkHeaderSize)
        return null;
      var payload = data.Slice(position + RiffChunkHeaderSize, (int)size);

      if (fourCc == "EXIF")
      {
        // Metadata is valid only in the extended format, whose VP8X chunk comes first and declares it.
        if (!exifSeen && vp8xFlagsPosition >= 0 &&
            ExifOrientation.Read(payload) is { } orientation and not ExifOrientation.Normal)
        {
          WriteRiffChunk(output, "EXIF"u8, ExifOrientation.CreateTiff(orientation));
          exifWritten = true;
        }
        exifSeen = true;
      }
      else if (KeptWebpChunks.Contains(fourCc))
      {
        if (fourCc == "VP8X")
        {
          if (position != RiffHeaderSize || size < 1)
            return null;
          vp8xFlagsPosition = (int)output.Position + RiffChunkHeaderSize;
        }
        imageFound |= fourCc is "VP8 " or "VP8L" or "ANMF";
        WriteRiffChunk(output, data.Slice(position, 4), payload);
      }

      // A chunk of odd size is followed by a padding byte; some encoders omit it after the last chunk.
      position = Math.Min(end, position + RiffChunkHeaderSize + (int)size + (int)(size & 1));
    }

    if (!imageFound)
      return null;

    var result = output.ToArray();
    BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)(result.Length - 8));
    if (vp8xFlagsPosition >= 0)
    {
      var flags = (byte)(result[vp8xFlagsPosition] & ~(Vp8xExifFlag | Vp8xXmpFlag));
      result[vp8xFlagsPosition] = exifWritten ? (byte)(flags | Vp8xExifFlag) : flags;
    }

    return result;
  }

  private static void WriteRiffChunk(MemoryStream output, ReadOnlySpan<byte> fourCc, ReadOnlySpan<byte> payload)
  {
    Span<byte> size = stackalloc byte[4];
    BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)payload.Length);
    output.Write(fourCc);
    output.Write(size);
    output.Write(payload);
    if (payload.Length % 2 == 1)
      output.WriteByte(0);
  }

  #endregion
}
