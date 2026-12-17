namespace GamesFinder.Orchestrator.Domain.Enums;

public enum EProfilePictureUploadError
{
  Empty,
  TooLarge,
  UnknownFormat,
  FormatNotAllowed,
  DimensionsOutOfRange,
  // The format is recognized, but the file structure is broken (e.g. truncated).
  Corrupted,
  StorageFailed
}
