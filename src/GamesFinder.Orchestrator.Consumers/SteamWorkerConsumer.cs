using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Publisher.Redis;
using Microsoft.Extensions.Logging;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using Microsoft.Extensions.DependencyInjection;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;

namespace GamesFinder.Orchestrator.Consumers;

public class SteamWorkerConsumer : Consumer<GameOrOffer>
{
  protected override string QueueName { get; }
  public SteamWorkerConsumer(
    RabbitMqConfig config,
    IServiceProvider serviceProvider,
    ILogger<SteamWorkerConsumer> logger,
    RedisCacheDB redis)
    : base(config, serviceProvider, logger, redis) { QueueName = config.SteamResultsQueue; }

  protected override async Task SaveToDatabaseAsync(IServiceScope scope, List<GameOrOffer> items)
  {
    var scrapeResults = scope.ServiceProvider.GetRequiredService<IScrapeResultsService>();

    var games = items.Where(i => i.IsGame).Select(i => i.Game!).ToList();
    var offers = items.Where(i => !i.IsGame).Select(i => i.Offer!).ToList();
    offers.AddRange(games.SelectMany(g => g.Offers ?? []));

    // Games first: offers reference them.
    await scrapeResults.SaveGamesAsync(games);
    await scrapeResults.SaveOffersAsync(offers);
  }

  protected override async Task<List<GameOrOffer>?> GetItemsFromRedisAsync(ulong deliveryTag, string redisKey)
  {
    List<GameOrOffer>? items = [];
    try
    {
      var games = await _redis.ListRangeAsync<Game>($"{redisKey}:games");
      var offers = await _redis.ListRangeAsync<GameOffer>($"{redisKey}:offers");
      _logger.LogInformation($"Retrieved {games?.Count()} games and {offers?.Count()} offers from Redis for key: {redisKey}");
      _logger.LogInformation($"Game example: {games?.FirstOrDefault()?.ToString() ?? "No games retrieved"}, Offer example: {offers?.FirstOrDefault()?.ToString() ?? "No offers retrieved"}");

      var incapsulatedGames = games?.Select(g => new GameOrOffer(game: g, offer: null));
      var incapsulatedOffers = offers?.Select(o => new GameOrOffer(game: null, offer: o)); 
      
      if (incapsulatedGames != null) items.AddRange(incapsulatedGames);
      if (incapsulatedOffers != null) items.AddRange(incapsulatedOffers);
      return items;
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Redis error");
      await _channel!.BasicNackAsync(deliveryTag, false, true);
      return null;
    }
  }

  protected override async Task ClearRedisKeyAsync(string redisKey)
  {
    await _redis.ClearKey(redisKey);
    await _redis.ClearKey($"{redisKey}:games");
    await _redis.ClearKey($"{redisKey}:offers");
  }
}

public record GameOrOffer
{
  public Game? Game { get; set; }
  public GameOffer? Offer { get; set; }
  public bool IsGame => Game != null;

  public GameOrOffer(Game? game, GameOffer? offer)
  {
    Game = game;
    Offer = offer;
  }
}
