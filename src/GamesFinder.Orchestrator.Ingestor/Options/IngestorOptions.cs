namespace GamesFinder.Orchestrator.Ingestor.Options;

// Bound from the "Ingestor" section (appsettings.json, overridden by environment variables such as Ingestor__RequestDelay).
// There are no defaults in code: missing values fail the startup validation.
public sealed class IngestorOptions
{
  public const string SectionName = "Ingestor";

  //FIXME: Country currency codes are hardcoded. Find a solution to fix

  /// <summary>Store country whose prices are in euros.</summary>
  public string EurCountryCode { get; set; } = string.Empty;

  /// <summary>Store country whose prices are in US dollars.</summary>
  public string UsdCountryCode { get; set; } = string.Empty;

  public TimeSpan ConnectTimeout { get; set; }

  /// <summary>The Steam session is closed after this long without tasks and opened again by the next task.</summary>
  public TimeSpan SteamSessionIdleTimeout { get; set; }

  public TimeSpan RequestTimeout { get; set; }

  /// <summary>Apps per StoreBrowse.GetItems request.</summary>
  public int StoreItemsPerRequest { get; set; }

  /// <summary>Pause before every Steam request, to stay below the Steam rate limits.</summary>
  public TimeSpan RequestDelay { get; set; }

  /// <summary>Number of user tags kept per app, most relevant first.</summary>
  public int TagsPerApp { get; set; }

  /// <summary>
  /// CSV file with Steam genre names: a header line, then <c>id,name</c> lines. Relative paths start at the app folder.
  /// TODO: Replace the file with a Steam source of genre names.
  /// </summary>
  public string GenresFilePath { get; set; } = string.Empty;

  public SteamEndpointsOptions Endpoints { get; set; } = new();
}

public sealed class SteamEndpointsOptions
{
  /// <summary>Base address of the public Steam Web API; must end with a slash.</summary>
  public Uri? WebApiBaseUrl { get; set; }

  /// <summary>Path of <c>IStoreService/GetTagList</c>, relative to <see cref="WebApiBaseUrl"/>.</summary>
  public string TagListPath { get; set; } = string.Empty;

  /// <summary>Path of <c>IStoreBrowseService/GetItems</c>, relative to <see cref="WebApiBaseUrl"/>.</summary>
  public string StoreItemsPath { get; set; } = string.Empty;

  /// <summary>Base address of the Steam store pages; must end with a slash.</summary>
  public Uri? StoreBaseUrl { get; set; }

  /// <summary>Base address of the store item images (header image); must end with a slash.</summary>
  public Uri? StoreAssetsBaseUrl { get; set; }
}
