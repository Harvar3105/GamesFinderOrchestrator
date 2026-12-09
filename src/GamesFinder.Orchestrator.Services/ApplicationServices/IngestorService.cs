using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;
using GamesFinder.Orchestrator.Publisher;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.Services.ApplicationServices;

// The Orchestrator side of the Ingestor: splits work into tasks and keeps the Steam sync cursor.
// TODO: Request a delta sync on a schedule.
// TODO: Track the status and progress of Ingestor tasks; now only RabbitMQ (queue length) and the logs show them.
public class IngestorService(
  PublisherFactory publisherFactory,
  IIngestorStateRepository stateRepository,
  IOptions<IngestorTaskLimits> limits,
  ILogger<IngestorService> logger)
  : IIngestorService
{
  private readonly IPublisher<IngestorRefreshAppsTask> _refreshPublisher = publisherFactory.Create<IngestorRefreshAppsTask>();
  private readonly IPublisher<IngestorSyncDeltaTask> _syncDeltaPublisher = publisherFactory.Create<IngestorSyncDeltaTask>();

  public async Task<int> PublishRefreshAppsAsync(IEnumerable<long> appIds)
  {
    var tasks = appIds
      .Distinct()
      .Chunk(limits.Value.AppsPerTask)
      .Select(chunk => new IngestorRefreshAppsTask { AppIds = [.. chunk], RedisResultKey = NewRedisResultKey("refresh") })
      .ToList();

    foreach (var task in tasks) await _refreshPublisher.PublishIdsScrapeTaskAsync(task);

    logger.LogInformation("✅Published {TaskCount} Ingestor refresh tasks", tasks.Count);
    return tasks.Count;
  }

  public async Task<long?> PublishSyncDeltaAsync()
  {
    var sinceChangeNumber = await stateRepository.GetSteamChangeNumberAsync();
    await _syncDeltaPublisher.PublishIdsScrapeTaskAsync(new IngestorSyncDeltaTask
    {
      SinceChangeNumber = sinceChangeNumber,
      RedisResultKey = NewRedisResultKey("sync-delta"),
    });
    return sinceChangeNumber;
  }

  public async Task ApplyChangesAsync(IngestorChanges changes)
  {
    if (changes.FullSyncRequired)
    {
      // TODO: Implement a full sync (e.g. IStoreService/GetAppList, which needs a Steam Web API key). The cursor stays as it is.
      logger.LogWarning("⚠️Steam requires a full sync since change {ChangeNumber}; a full sync is not implemented yet",
        changes.SinceChangeNumber);
      return;
    }

    // The apps are requested before the cursor moves: if saving the cursor fails, the retry requests them again.
    if (changes.AppIds.Count > 0) await PublishRefreshAppsAsync(changes.AppIds);
    await stateRepository.SetSteamChangeNumberAsync(changes.CurrentChangeNumber);

    logger.LogInformation("✅Steam change number {ChangeNumber} stored, {AppCount} changed apps requested",
      changes.CurrentChangeNumber, changes.AppIds.Count);
  }

  private static string NewRedisResultKey(string taskName) => $"ingestor:{taskName}:result:{Guid.NewGuid()}";
}
