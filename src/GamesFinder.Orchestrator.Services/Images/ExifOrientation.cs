using System.Buffers.Binary;

namespace GamesFinder.Orchestrator.Services.Images;

// Reads and writes the EXIF Orientation tag (0x0112) of a TIFF structure, the format of EXIF data.
internal static class ExifOrientation
{
  public const ushort Normal = 1;

  // "Exif\0\0" precedes the TIFF structure in JPEG APP1 segments and in some WebP EXIF chunks.
  public static ReadOnlySpan<byte> ExifHeader => "Exif\0\0"u8;

  private const ushort OrientationTag = 0x0112;
  private const ushort ShortType = 3;
  private const int TiffHeaderSize = 8;
  private const int IfdEntrySize = 12;

  // The orientation (1..8) from the first IFD; null when the tag is absent or the structure is invalid.
  public static ushort? Read(ReadOnlySpan<byte> tiff)
  {
    if (tiff.StartsWith(ExifHeader))
      tiff = tiff[ExifHeader.Length..];
    if (tiff.Length < TiffHeaderSize)
      return null;

    bool littleEndian;
    if (tiff[0] == 'I' && tiff[1] == 'I')
      littleEndian = true;
    else if (tiff[0] == 'M' && tiff[1] == 'M')
      littleEndian = false;
    else
      return null;

    if (ReadUInt16(tiff[2..], littleEndian) != 42)
      return null;

    var ifdOffset = ReadUInt32(tiff[4..], littleEndian);
    if (ifdOffset < TiffHeaderSize || ifdOffset > tiff.Length - 2)
      return null;

    var entryCount = ReadUInt16(tiff[(int)ifdOffset..], littleEndian);
    var entriesStart = (int)ifdOffset + 2;
    for (var index = 0; index < entryCount; index++)
    {
      var entry = entriesStart + index * IfdEntrySize;
      if (entry + IfdEntrySize > tiff.Length)
        return null;
      if (ReadUInt16(tiff[entry..], littleEndian) != OrientationTag)
        continue;

      if (ReadUInt16(tiff[(entry + 2)..], littleEndian) != ShortType || ReadUInt32(tiff[(entry + 4)..], littleEndian) != 1)
        return null;
      var orientation = ReadUInt16(tiff[(entry + 8)..], littleEndian);
      return orientation is >= 1 and <= 8 ? orientation : null;
    }

    return null;
  }

  // A little-endian TIFF structure whose only field is the orientation.
  public static byte[] CreateTiff(ushort orientation)
  {
    var tiff = new byte[TiffHeaderSize + 2 + IfdEntrySize + 4];
    "II"u8.CopyTo(tiff);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(2), 42);
    BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), TiffHeaderSize);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(8), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(10), OrientationTag);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(12), ShortType);
    BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(14), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(18), orientation);
    // The rest is zero: the padding of the value field and the offset of the next IFD (none).
    return tiff;
  }

  private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, bool littleEndian) =>
    littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(bytes) : BinaryPrimitives.ReadUInt16BigEndian(bytes);

  private static uint ReadUInt32(ReadOnlySpan<byte> bytes, bool littleEndian) =>
    littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt32BigEndian(bytes);
}
