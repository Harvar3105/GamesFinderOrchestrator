using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Publisher.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GamesFinder.Orchestrator.Consumers;

// Stores the results of IngestorRefreshAppsTask: games with their Steam offers, and Steam offers that became unavailable.
public class IngestorResultsConsumer : Consumer<IngestorResult>
{
  protected override string QueueName { get; }

  public IngestorResultsConsumer(
    RabbitMqConfig config,
    IServiceProvider serviceProvider,
    ILogger<IngestorResultsConsumer> logger,
    RedisCacheDB redis)
    : base(config, serviceProvider, logger, redis) { QueueName = config.IngestorResultsQueue; }

  protected override async Task SaveToDatabaseAsync(IServiceScope scope, List<IngestorResult> items)
  {
    var scrapeResults = scope.ServiceProvider.GetRequiredService<IScrapeResultsService>();

    var games = items.Select(item => item.Game).OfType<Game>().ToList();
    // Games first: SaveGamesAsync sets the stored game Id on the nested offers.
    await scrapeResults.SaveGamesAsync(games);
    await scrapeResults.SaveOffersAsync(games.SelectMany(game => game.Offers));

    foreach (var appsObservedTogether in items.Select(item => item.UnavailableApp).OfType<UnavailableSteamApp>().GroupBy(app => app.ObservedAt))
    {
      await scrapeResults.MarkOffersUnavailableAsync(
        EVendor.Steam, appsObservedTogether.Select(app => app.SteamId.ToString()), appsObservedTogether.Key);
    }
  }

  protected override async Task<List<IngestorResult>?> GetItemsFromRedisAsync(ulong deliveryTag, string redisKey)
  {
    var games = await _redis.ListRangeAsync<Game>(IngestorRedisKeys.Games(redisKey)) ?? [];
    var unavailableApps = await _redis.ListRangeAsync<UnavailableSteamApp>(IngestorRedisKeys.UnavailableApps(redisKey)) ?? [];

    List<IngestorResult> items =
    [
      .. games.Select(game => new IngestorResult(game, null)),
      .. unavailableApps.Select(app => new IngestorResult(null, app)),
    ];
    if (items.Count == 0) throw new InvalidOperationException($"⚠️No Ingestor results found in Redis for {redisKey}");

    _logger.LogInformation("➡️Ingestor results {Key}: {GameCount} games, {UnavailableCount} unavailable apps",
      redisKey, games.Count(), unavailableApps.Count());
    return items;
  }

  protected override async Task ClearRedisKeyAsync(string redisKey)
  {
    await _redis.ClearKey(IngestorRedisKeys.Games(redisKey));
    await _redis.ClearKey(IngestorRedisKeys.UnavailableApps(redisKey));
  }
}

public record IngestorResult(Game? Game, UnavailableSteamApp? UnavailableApp);
