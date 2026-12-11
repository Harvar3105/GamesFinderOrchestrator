namespace GamesFinder.Orchestrator.Domain.Enums;

public enum EProfilePictureUploadError
{
  Empty,
  TooLarge,
  UnknownFormat,
  FormatNotAllowed,
  DimensionsOutOfRange,
  StorageFailed
}
