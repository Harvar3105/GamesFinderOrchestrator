namespace GamesFinder.Orchestrator.Domain.Classes.Ingestor;

// Redis lists written by the Ingestor for an IngestorRefreshAppsTask, derived from the task's RedisResultKey.
public static class IngestorRedisKeys
{
  // Games with their Steam offer in Offers.
  public static string Games(string redisResultKey) => $"{redisResultKey}:games";

  // UnavailableSteamApp items.
  public static string UnavailableApps(string redisResultKey) => $"{redisResultKey}:unavailable";
}
