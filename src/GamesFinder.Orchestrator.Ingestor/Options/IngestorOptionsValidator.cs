using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.Ingestor.Options;

public sealed class IngestorOptionsValidator : IValidateOptions<IngestorOptions>
{
  public ValidateOptionsResult Validate(string? name, IngestorOptions options)
  {
    var errors = new List<string>();

    if (string.IsNullOrWhiteSpace(options.EurCountryCode)) errors.Add(Missing(nameof(options.EurCountryCode)));
    if (string.IsNullOrWhiteSpace(options.UsdCountryCode)) errors.Add(Missing(nameof(options.UsdCountryCode)));
    if (string.IsNullOrWhiteSpace(options.GenresFilePath)) errors.Add(Missing(nameof(options.GenresFilePath)));
    if (options.ConnectTimeout <= TimeSpan.Zero) errors.Add(NotPositive(nameof(options.ConnectTimeout)));
    if (options.RequestTimeout <= TimeSpan.Zero) errors.Add(NotPositive(nameof(options.RequestTimeout)));
    if (options.SteamSessionIdleTimeout <= TimeSpan.Zero) errors.Add(NotPositive(nameof(options.SteamSessionIdleTimeout)));
    if (options.RequestDelay < TimeSpan.Zero) errors.Add($"{IngestorOptions.SectionName}:{nameof(options.RequestDelay)} must not be negative.");
    if (options.StoreItemsPerRequest <= 0) errors.Add(NotPositive(nameof(options.StoreItemsPerRequest)));
    if (options.TagsPerApp <= 0) errors.Add(NotPositive(nameof(options.TagsPerApp)));

    var endpoints = options.Endpoints;
    const string endpointsSection = $"{nameof(options.Endpoints)}:";
    if (!IsBaseUrl(endpoints.WebApiBaseUrl)) errors.Add(NotBaseUrl(endpointsSection + nameof(endpoints.WebApiBaseUrl)));
    if (!IsBaseUrl(endpoints.StoreBaseUrl)) errors.Add(NotBaseUrl(endpointsSection + nameof(endpoints.StoreBaseUrl)));
    if (!IsBaseUrl(endpoints.StoreAssetsBaseUrl)) errors.Add(NotBaseUrl(endpointsSection + nameof(endpoints.StoreAssetsBaseUrl)));
    if (string.IsNullOrWhiteSpace(endpoints.TagListPath)) errors.Add(Missing(endpointsSection + nameof(endpoints.TagListPath)));
    if (string.IsNullOrWhiteSpace(endpoints.StoreItemsPath)) errors.Add(Missing(endpointsSection + nameof(endpoints.StoreItemsPath)));

    return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
  }

  // Relative paths are appended to a base address only when it ends with a slash; otherwise its last segment is dropped.
  private static bool IsBaseUrl(Uri? url) => url is { IsAbsoluteUri: true } && url.AbsolutePath.EndsWith('/');

  private static string NotBaseUrl(string setting) =>
    $"{IngestorOptions.SectionName}:{setting} must be an absolute URL ending with a slash.";

  private static string Missing(string setting) => $"{IngestorOptions.SectionName}:{setting} is not set.";

  private static string NotPositive(string setting) => $"{IngestorOptions.SectionName}:{setting} must be greater than zero.";
}
