using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Publisher.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GamesFinder.Orchestrator.Consumers;

// Handles the result of IngestorSyncDeltaTask: requests the changed apps and moves the Steam sync cursor.
public class IngestorChangesConsumer : Consumer<IngestorChanges>
{
  protected override string QueueName { get; }

  public IngestorChangesConsumer(
    RabbitMqConfig config,
    IServiceProvider serviceProvider,
    ILogger<IngestorChangesConsumer> logger,
    RedisCacheDB redis)
    : base(config, serviceProvider, logger, redis) { QueueName = config.IngestorChangesQueue; }

  protected override async Task SaveToDatabaseAsync(IServiceScope scope, List<IngestorChanges> items)
  {
    var ingestorService = scope.ServiceProvider.GetRequiredService<IIngestorService>();
    foreach (var changes in items) await ingestorService.ApplyChangesAsync(changes);
  }
}
