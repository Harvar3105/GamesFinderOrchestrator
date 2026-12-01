using GamesFinder.Orchestrator.Domain.Classes.Entities;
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

    logger.LogInformation("✅ MongoDB indexes ensured");
  }

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

  private static async Task CreateGameIndexesAsync(IMongoCollection<Game> games, CancellationToken cancellationToken)
  {
    await games.Indexes.CreateOneAsync(new CreateIndexModel<Game>(
      Builders<Game>.IndexKeys.Ascending(Game.NormalizedNameElement),
      new CreateIndexOptions { Name = Game.NormalizedNameElement }),
      cancellationToken: cancellationToken);
  }
}
