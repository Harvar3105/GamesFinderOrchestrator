using System.Buffers.Binary;

namespace GamesFinder.Orchestrator.Tests.Images;

// Minimal image headers: enough for ImageInspector, not decodable images.
public static class TestImages
{
  public static byte[] Png(int width, int height)
  {
    var bytes = new byte[33];
    new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), 13);
    "IHDR"u8.CopyTo(bytes.AsSpan(12));
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)width);
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), (uint)height);
    return bytes;
  }

  // SOI, an APP0 segment, then a SOF0 frame header.
  public static byte[] Jpeg(int width, int height)
  {
    var bytes = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x0B, 0x08 };
    bytes.AddRange([(byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width]);
    bytes.AddRange([0x01, 0x01, 0x11, 0x00]);
    return [.. bytes];
  }

  public static byte[] WebpExtended(int width, int height)
  {
    var bytes = new byte[30];
    "RIFF"u8.CopyTo(bytes);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 22);
    "WEBP"u8.CopyTo(bytes.AsSpan(8));
    "VP8X"u8.CopyTo(bytes.AsSpan(12));
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 10);
    WriteUInt24(bytes.AsSpan(24), width - 1);
    WriteUInt24(bytes.AsSpan(27), height - 1);
    return bytes;
  }

  private static void WriteUInt24(Span<byte> target, int value)
  {
    target[0] = (byte)value;
    target[1] = (byte)(value >> 8);
    target[2] = (byte)(value >> 16);
  }
}
