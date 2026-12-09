using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Ingestor.Steam;
using GamesFinder.Orchestrator.Ingestor.Tasks;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace GamesFinder.Orchestrator.Ingestor.Messaging;

/// <summary>
/// Takes tasks from the ingestor-requests queue one at a time (prefetch 1) and acknowledges a task after its results
/// are handed over. Failure policy of the TS workers: a failed task is requeued once and dropped when it fails again.
/// TODO: Move dropped tasks to a dead-letter queue instead of losing them.
/// </summary>
public sealed class IngestorRequestsConsumer(
  RabbitMqConfig config,
  IngestorTaskProcessor processor,
  SteamSession steamSession,
  IOptions<IngestorTaskLimits> limits,
  ILogger<IngestorRequestsConsumer> logger) : BackgroundService
{
  private static readonly TimeSpan IdleCheckInterval = TimeSpan.FromMinutes(1);

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    var factory = new ConnectionFactory
    {
      HostName = config.HostName,
      Port = config.Port,
      UserName = config.UserName,
      Password = config.Password,
      ClientProvidedName = "ingestor",
    };
    await using var connection = await factory.CreateConnectionAsync(stoppingToken);
    await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

    await channel.QueueDeclareAsync(config.IngestorRequestsQueue, durable: true, exclusive: false, autoDelete: false,
      arguments: null, cancellationToken: stoppingToken);
    await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, stoppingToken);

    var consumer = new AsyncEventingBasicConsumer(channel);
    consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);
    await channel.BasicConsumeAsync(config.IngestorRequestsQueue, autoAck: false, consumer, stoppingToken);
    logger.LogInformation("✅Ingestor listening on queue {Queue}", config.IngestorRequestsQueue);

    using var idleCheck = new PeriodicTimer(IdleCheckInterval);
    try
    {
      while (await idleCheck.WaitForNextTickAsync(stoppingToken)) await steamSession.CloseIfIdleAsync(stoppingToken);
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
    {
    }
  }

  private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
  {
    try
    {
      var task = IngestorTaskParser.Parse(delivery.Body.Span, limits.Value.AppsPerTask);
      logger.LogInformation("➡️Task {TaskId} ({TaskType}) received", task.TaskId, task.TaskType);
      await processor.ProcessAsync(task, stoppingToken);
      await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
    }
    catch (InvalidIngestorTaskException exception)
    {
      logger.LogError(exception, "💥Dropping an invalid task");
      await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, CancellationToken.None);
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
    {
      logger.LogWarning("⚠️Shutdown interrupted a task, it goes back to the queue");
      await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
    }
    catch (Exception exception)
    {
      if (delivery.Redelivered)
      {
        logger.LogError(exception, "💥Task failed again after a retry and is dropped");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
        return;
      }

      logger.LogWarning(exception, "⚠️Task failed, it goes back to the queue for one retry");
      await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
    }
  }
}
