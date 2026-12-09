using GamesFinder.Orchestrator.API.Authorization;
using GamesFinder.Orchestrator.API.Controllers.Contracts.Ingestor;
using GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GamesFinder.Orchestrator.API.Controllers.Workers;

// Tasks for the Ingestor worker. Both endpoints only publish tasks: the work runs in the worker,
// and its progress is visible only in RabbitMQ and in the logs.
[ApiController]
[Route("api/[controller]")]
public class IngestorController(ILogger<IngestorController> logger, IIngestorService ingestorService) : ControllerBase
{
  // Adds or refreshes the listed Steam apps.
  [HttpPost("refreshApps")]
  [Authorize(Roles = UserRoles.AdminOrManager)]
  public async Task<IActionResult> RefreshAppsAsync([FromBody] IngestorRefreshAppsRequest request)
  {
    try
    {
      var appCount = request.AppIds.Distinct().Count();
      var taskCount = await ingestorService.PublishRefreshAppsAsync(request.AppIds);
      return Accepted(new IngestorRefreshAppsResponse(appCount, taskCount));
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "Error publishing Ingestor refresh tasks.");
      return Problem("An error occurred while processing your request.");
    }
  }

  // Refreshes the Steam apps changed since the last delta sync.
  [HttpPost("syncDelta")]
  [Authorize(Roles = UserRoles.AdminOrManager)]
  public async Task<IActionResult> SyncDeltaAsync()
  {
    try
    {
      var sinceChangeNumber = await ingestorService.PublishSyncDeltaAsync();
      return Accepted(new IngestorSyncDeltaResponse(sinceChangeNumber));
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "Error publishing the Ingestor delta sync task.");
      return Problem("An error occurred while processing your request.");
    }
  }
}
