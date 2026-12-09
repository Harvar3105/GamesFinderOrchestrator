using System.ComponentModel.DataAnnotations;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.Ingestor;

public sealed record IngestorRefreshAppsRequest : IValidatableObject
{
  // Steam app ids; duplicates are ignored. At most IngestorTaskLimits:AppsPerRequest.
  [Required]
  [MinLength(1)]
  public List<long> AppIds { get; init; } = [];

  public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
  {
    var maxAppCount = validationContext.GetRequiredService<IOptions<IngestorTaskLimits>>().Value.AppsPerRequest;
    if (AppIds.Count > maxAppCount)
      yield return new ValidationResult($"At most {maxAppCount} app ids are accepted per request.", [nameof(AppIds)]);

    if (AppIds.Any(appId => appId is <= 0 or > uint.MaxValue))
      yield return new ValidationResult($"Steam app ids must be from 1 to {uint.MaxValue}.", [nameof(AppIds)]);
  }
}
