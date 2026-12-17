namespace GamesFinder.Orchestrator.Domain.Interfaces.Images;

// Removes metadata that can reveal personal data (EXIF with GPS location and camera serial numbers, XMP, text
// comments, timestamps) and any data appended after the image. Only the data needed to show the image is kept:
// the image data, color profiles and the EXIF orientation, which is rewritten without any other EXIF fields.
public interface IImageMetadataRemover
{
  // The image without metadata; null when its structure is invalid (truncated, broken chunk or segment lengths).
  // contentType is one of ImageContentTypes, as detected by the content; other values throw ArgumentException.
  byte[]? RemoveMetadata(ReadOnlySpan<byte> image, string contentType);
}
