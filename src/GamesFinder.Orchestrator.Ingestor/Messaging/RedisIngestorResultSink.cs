using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Ingestor.Tasks;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Publisher.Redis;

namespace GamesFinder.Orchestrator.Ingestor.Messaging;

/// <summary>
/// Writes results to Redis and announces them in a results queue, like the TS workers do;
/// the API consumers read the lists, store the data and delete the keys.
/// </summary>
public sealed class RedisIngestorResultSink(RedisCacheDB redis, IBrockerPublisher publisher, RabbitMqConfig config)
  : IIngestorResultSink
{
  // TODO: Set an expiry on the result keys, so results of lost notifications do not stay in Redis forever.
  public async Task SaveAppsAsync(IngestorRefreshAppsTask task, IReadOnlyList<Game> games, IReadOnlyList<UnavailableSteamApp> unavailableApps)
  {
    var gamesKey = IngestorRedisKeys.Games(task.RedisResultKey);
    var unavailableAppsKey = IngestorRedisKeys.UnavailableApps(task.RedisResultKey);

    // A redelivered task rewrites the lists instead of appending to the ones of the failed attempt.
    await redis.ClearKey(gamesKey);
    await redis.ClearKey(unavailableAppsKey);
    await redis.ListPushAsync(gamesKey, games);
    await redis.ListPushAsync(unavailableAppsKey, unavailableApps);

    await publisher.PublishAsync(Notification(task), config.IngestorResultsQueue);
  }

  public async Task SaveChangesAsync(IngestorSyncDeltaTask task, IngestorChanges changes)
  {
    await redis.ClearKey(task.RedisResultKey);
    await redis.ListPushAsync(task.RedisResultKey, [changes]);

    await publisher.PublishAsync(Notification(task), config.IngestorChangesQueue);
  }

  private static object Notification(IngestorTask task) => new { task.TaskId, task.RedisResultKey };
}
