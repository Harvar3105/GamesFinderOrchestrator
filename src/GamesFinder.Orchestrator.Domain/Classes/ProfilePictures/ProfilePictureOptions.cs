namespace GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;

// Bound from the "ProfilePicture" section (appsettings.json of the API, overridden by environment variables such as
// ProfilePicture__MaxSizeBytes). There are no defaults in code: missing values fail the startup validation.
public sealed class ProfilePictureOptions
{
  public const string SectionName = "ProfilePicture";

  public static readonly IReadOnlyList<string> SupportedContentTypes = ImageContentTypes.All;

  public long MaxSizeBytes { get; set; }
  public int MinWidth { get; set; }
  public int MinHeight { get; set; }
  public int MaxWidth { get; set; }
  public int MaxHeight { get; set; }
  public List<string> AllowedContentTypes { get; set; } = [];

  public bool IsAllowed(string contentType) =>
    AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase);
}
