using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Ingestor.Steam;

namespace GamesFinder.Orchestrator.Ingestor.Tasks;

/// <summary>Runs one task: reads Steam, maps the apps and hands the results to the Orchestrator.</summary>
public sealed class IngestorTaskProcessor(
  SteamSession steamSession,
  SteamAppMapper mapper,
  IIngestorResultSink resultSink,
  TimeProvider timeProvider,
  ILogger<IngestorTaskProcessor> logger)
{
  public Task ProcessAsync(IngestorTask task, CancellationToken cancellationToken) => task switch
  {
    IngestorRefreshAppsTask refresh => RefreshAppsAsync(refresh, cancellationToken),
    IngestorSyncDeltaTask syncDelta => SyncDeltaAsync(syncDelta, cancellationToken),
    _ => throw new InvalidIngestorTaskException($"Unknown task {task.GetType().Name}."),
  };

  private async Task RefreshAppsAsync(IngestorRefreshAppsTask task, CancellationToken cancellationToken)
  {
    var appIds = task.AppIds.Distinct().Select(appId => (uint)appId).ToList();
    var (tagNames, sources) = await steamSession.UseAsync(async client =>
      (await client.GetTagNamesAsync(cancellationToken), await client.GetAppsAsync(appIds, cancellationToken)),
      cancellationToken);
    var observedAt = timeProvider.GetUtcNow().UtcDateTime;

    var games = new List<Game>();
    var unavailableApps = new List<UnavailableSteamApp>();
    var skippedCount = 0;
    var failedCount = 0;
    foreach (var source in sources)
    {
      try
      {
        var result = mapper.Map(source, tagNames, observedAt);
        switch (result.Outcome)
        {
          case ESteamAppMappingOutcome.Mapped: games.Add(result.Game!); break;
          case ESteamAppMappingOutcome.Unavailable: unavailableApps.Add(new UnavailableSteamApp { SteamId = source.AppId, ObservedAt = observedAt }); break;
          case ESteamAppMappingOutcome.Skipped: skippedCount++; break;
        }
      }
      catch (Exception exception)
      {
        // One malformed app must not fail the other apps of the task.
        logger.LogWarning(exception, "⚠️Task {TaskId}: could not map Steam app {AppId}", task.TaskId, source.AppId);
        failedCount++;
      }
    }

    if (games.Count > 0 || unavailableApps.Count > 0) await resultSink.SaveAppsAsync(task, games, unavailableApps);

    logger.LogInformation(
      "✅Task {TaskId}: {AppCount} apps, {GameCount} games, {UnavailableCount} unavailable, {SkippedCount} skipped, {FailedCount} failed",
      task.TaskId, appIds.Count, games.Count, unavailableApps.Count, skippedCount, failedCount);
  }

  private async Task SyncDeltaAsync(IngestorSyncDeltaTask task, CancellationToken cancellationToken)
  {
    // Without a stored change number Steam answers "full sync required" with the current change number,
    // which becomes the starting point: nothing is refreshed then.
    var changes = await steamSession.UseAsync(
      client => client.GetAppChangesSinceAsync((uint)(task.SinceChangeNumber ?? 0), cancellationToken),
      cancellationToken);

    var result = new IngestorChanges
    {
      SinceChangeNumber = task.SinceChangeNumber,
      CurrentChangeNumber = changes.CurrentChangeNumber,
      FullSyncRequired = task.SinceChangeNumber is not null && changes.FullSyncRequired,
      AppIds = task.SinceChangeNumber is null ? [] : [.. changes.AppIds.Select(appId => (long)appId)],
    };
    await resultSink.SaveChangesAsync(task, result);

    logger.LogInformation("✅Task {TaskId}: changes since {SinceChangeNumber} to {CurrentChangeNumber}: {AppCount} apps, full sync required: {FullSyncRequired}",
      task.TaskId, task.SinceChangeNumber, result.CurrentChangeNumber, result.AppIds.Count, result.FullSyncRequired);
  }
}
