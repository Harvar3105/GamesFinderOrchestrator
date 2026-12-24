using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Repositories.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories;

// Single place for MongoDB index definitions of all collections. Creating an existing index with the
// same definition is a no-op, so this runs on every startup. Register it before the consumers:
// hosted services start in registration order.
public class MongoIndexInitializer(IServiceScopeFactory scopeFactory, ILogger<MongoIndexInitializer> logger) : IHostedService
{
  public async Task StartAsync(CancellationToken cancellationToken)
  {
    // IMongoDatabase is registered as scoped.
    using var scope = scopeFactory.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<IMongoDatabase>();

    await CreateGameIndexesAsync(database.GetCollection<Game>(GameRepository.CollectionName), cancellationToken);
    await CreateGameOfferIndexesAsync(database.GetCollection<GameOffer>(GameOfferRepository.CollectionName), cancellationToken);
    await CreatePriceHistoryIndexesAsync(
      database.GetCollection<GameOfferPriceRecord>(GameOfferPriceHistoryRepository.CollectionName), cancellationToken);
    await CreateUserIntegrationIndexesAsync(
      database.GetCollection<UserIntegration>(UserIntegrationRepository.CollectionName), cancellationToken);

    logger.LogInformation("✅ MongoDB indexes ensured");
  }

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

  private static async Task CreateGameIndexesAsync(IMongoCollection<Game> games, CancellationToken cancellationToken)
  {
    var keys = Builders<Game>.IndexKeys;
    await games.Indexes.CreateManyAsync(
    [
      new CreateIndexModel<Game>(
        keys.Ascending(Game.NormalizedNameElement),
        new CreateIndexOptions { Name = Game.NormalizedNameElement }),
      // Saved games are matched to stored ones by Steam id.
      // TODO: Make it unique once it is confirmed that no game is stored twice.
      new CreateIndexModel<Game>(
        keys.Ascending(Game.SteamIdElement),
        new CreateIndexOptions { Name = Game.SteamIdElement }),
    ], cancellationToken);
  }

  // The unique index defines the offer identity. Its creation fails while the collection holds duplicates.
  private static async Task CreateGameOfferIndexesAsync(IMongoCollection<GameOffer> offers, CancellationToken cancellationToken)
  {
    var keys = Builders<GameOffer>.IndexKeys;
    await offers.Indexes.CreateManyAsync(
    [
      new CreateIndexModel<GameOffer>(
        keys.Ascending(GameOffer.VendorElement).Ascending(GameOffer.VendorsGameIdElement),
        new CreateIndexOptions { Name = "vendor_vendors_game_id", Unique = true }),
      new CreateIndexModel<GameOffer>(
        keys.Ascending(GameOffer.GameIdElement),
        new CreateIndexOptions { Name = GameOffer.GameIdElement }),
    ], cancellationToken);
  }

  // The unique index makes repeated saves of the same scrape result idempotent.
  private static async Task CreatePriceHistoryIndexesAsync(IMongoCollection<GameOfferPriceRecord> history, CancellationToken cancellationToken)
  {
    await history.Indexes.CreateOneAsync(new CreateIndexModel<GameOfferPriceRecord>(
      Builders<GameOfferPriceRecord>.IndexKeys
        .Ascending(GameOfferPriceRecord.OfferIdElement)
        .Ascending(GameOfferPriceRecord.CurrencyElement)
        .Ascending(GameOfferPriceRecord.ObservedAtElement),
      new CreateIndexOptions { Name = "offer_id_currency_observed_at", Unique = true }),
      cancellationToken: cancellationToken);
  }

  // A user links at most one account of a platform, and a platform account belongs to at most one user. The first
  // index also serves the lookups of a user's integrations.
  // TODO: Add an index on the external app ids of wishlist items once missing games are matched again after the
  // catalog gets them.
  private static async Task CreateUserIntegrationIndexesAsync(IMongoCollection<UserIntegration> integrations,
    CancellationToken cancellationToken)
  {
    var keys = Builders<UserIntegration>.IndexKeys;
    await integrations.Indexes.CreateManyAsync(
    [
      new CreateIndexModel<UserIntegration>(
        keys.Ascending(UserIntegration.UserIdElement).Ascending(UserIntegration.PlatformElement),
        new CreateIndexOptions { Name = "user_id_platform", Unique = true }),
      new CreateIndexModel<UserIntegration>(
        keys.Ascending(UserIntegration.PlatformElement).Ascending(UserIntegration.ExternalUserIdElement),
        new CreateIndexOptions { Name = "platform_external_user_id", Unique = true }),
    ], cancellationToken);
  }
}
