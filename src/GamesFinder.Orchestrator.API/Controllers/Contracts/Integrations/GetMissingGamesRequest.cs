using System.ComponentModel.DataAnnotations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.Integrations;

public sealed record GetMissingGamesRequest
{
  [Required]
  public EIntegrationPlatform? Platform { get; init; }

  [Range(1, 500)]
  public int Limit { get; init; } = 100;
}
