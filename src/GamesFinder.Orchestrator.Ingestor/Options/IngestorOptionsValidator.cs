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
    if (options.RequestDelay < TimeSpan.Zero) errors.Add($"{IngestorOptions.SectionName}:{nameof(options.RequestDelay)} must not be negative.");
    if (options.StoreItemsPerRequest <= 0) errors.Add(NotPositive(nameof(options.StoreItemsPerRequest)));
    if (options.TagsPerApp <= 0) errors.Add(NotPositive(nameof(options.TagsPerApp)));

    var endpoints = options.Endpoints;
    const string endpointsSection = $"{nameof(options.Endpoints)}:";
    if (endpoints.WebApiBaseUrl is not { IsAbsoluteUri: true } baseUrl || !baseUrl.AbsolutePath.EndsWith('/'))
      errors.Add($"{IngestorOptions.SectionName}:{endpointsSection}{nameof(endpoints.WebApiBaseUrl)} must be an absolute URL ending with a slash.");
    if (string.IsNullOrWhiteSpace(endpoints.TagListPath)) errors.Add(Missing(endpointsSection + nameof(endpoints.TagListPath)));
    if (string.IsNullOrWhiteSpace(endpoints.StoreItemsPath)) errors.Add(Missing(endpointsSection + nameof(endpoints.StoreItemsPath)));

    return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
  }

  private static string Missing(string setting) => $"{IngestorOptions.SectionName}:{setting} is not set.";

  private static string NotPositive(string setting) => $"{IngestorOptions.SectionName}:{setting} must be greater than zero.";
}
