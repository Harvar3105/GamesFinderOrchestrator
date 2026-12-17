using System.Buffers.Binary;
using System.Text;

namespace GamesFinder.Orchestrator.Tests.Images;

// Structurally complete images (all segments or chunks up to the end of the image) whose image data is not
// decodable: enough for ImageInspector and ImageMetadataRemover.
public static class TestImages
{
  // Entropy-coded data with a stuffed byte (FF 00) and a restart marker (FF D0).
  public static readonly byte[] JpegScanData = [0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56];

  // Signature, IHDR, the given chunks, an empty IDAT and IEND. CRCs are zero: nothing in the tests checks them.
  public static byte[] Png(int width, int height, params (string Type, byte[] Data)[] chunks)
  {
    var header = new byte[13];
    BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
    BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
    header[8] = 8;
    header[9] = 2;

    var bytes = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    AddPngChunk(bytes, "IHDR", header);
    foreach (var (type, data) in chunks)
      AddPngChunk(bytes, type, data);
    AddPngChunk(bytes, "IDAT", []);
    AddPngChunk(bytes, "IEND", []);
    return [.. bytes];
  }

  // SOI, a JFIF APP0 segment, the given segments (see JpegSegment), a SOF0 frame header, a scan and EOI.
  public static byte[] Jpeg(int width, int height, params byte[][] segments)
  {
    var bytes = new List<byte> { 0xFF, 0xD8 };
    bytes.AddRange(JpegSegment(0xE0, [.. "JFIF\0"u8, 0x01, 0x02, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]));
    foreach (var segment in segments)
      bytes.AddRange(segment);
    bytes.AddRange(JpegSegment(0xC0, [0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x01, 0x01, 0x11, 0x00]));
    bytes.AddRange(JpegSegment(0xDA, [0x01, 0x01, 0x00, 0x00, 0x3F, 0x00]));
    bytes.AddRange(JpegScanData);
    bytes.AddRange([0xFF, 0xD9]);
    return [.. bytes];
  }

  public static byte[] JpegSegment(byte marker, byte[] payload)
  {
    var segment = new byte[4 + payload.Length];
    segment[0] = 0xFF;
    segment[1] = marker;
    BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(payload.Length + 2));
    payload.CopyTo(segment, 4);
    return segment;
  }

  // RIFF header, a VP8X chunk with the given flags, the given chunks and a lossless image chunk (VP8L).
  public static byte[] WebpExtended(int width, int height, byte flags = 0, params (string FourCc, byte[] Data)[] chunks)
  {
    var extendedHeader = new byte[10];
    extendedHeader[0] = flags;
    WriteUInt24(extendedHeader.AsSpan(4), width - 1);
    WriteUInt24(extendedHeader.AsSpan(7), height - 1);

    var bytes = new List<byte>();
    bytes.AddRange("RIFF"u8.ToArray());
    bytes.AddRange(new byte[4]);
    bytes.AddRange("WEBP"u8.ToArray());
    AddRiffChunk(bytes, "VP8X", extendedHeader);
    foreach (var (fourCc, data) in chunks)
      AddRiffChunk(bytes, fourCc, data);
    AddRiffChunk(bytes, "VP8L", [0x2F, 0x00, 0x00, 0x00, 0x00]);

    var result = bytes.ToArray();
    BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)(result.Length - 8));
    return result;
  }

  // A big-endian TIFF structure (EXIF data) with the orientation, followed by the given text, which stands for
  // the other EXIF fields such as the GPS location.
  public static byte[] ExifTiff(ushort orientation, string otherFields)
  {
    var tiff = new byte[26];
    "MM"u8.CopyTo(tiff);
    BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(2), 42);
    BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(4), 8);
    BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(8), 1);
    BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(10), 0x0112);
    BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(12), 3);
    BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(14), 1);
    BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(18), orientation);
    return [.. tiff, .. Encoding.ASCII.GetBytes(otherFields)];
  }

  private static void AddPngChunk(List<byte> bytes, string type, byte[] data)
  {
    var length = new byte[4];
    BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
    bytes.AddRange(length);
    bytes.AddRange(Encoding.ASCII.GetBytes(type));
    bytes.AddRange(data);
    bytes.AddRange(new byte[4]);
  }

  private static void AddRiffChunk(List<byte> bytes, string fourCc, byte[] data)
  {
    var size = new byte[4];
    BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)data.Length);
    bytes.AddRange(Encoding.ASCII.GetBytes(fourCc));
    bytes.AddRange(size);
    bytes.AddRange(data);
    if (data.Length % 2 == 1)
      bytes.Add(0);
  }

  private static void WriteUInt24(Span<byte> target, int value)
  {
    target[0] = (byte)value;
    target[1] = (byte)(value >> 8);
    target[2] = (byte)(value >> 16);
  }
}
