using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Publisher.Redis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace GamesFinder.Orchestrator.Publisher;

// RabbitMQ and Redis registration shared by the API and the Ingestor worker.
// Sections: RabbitMQ and Redis; in environment variables "__" maps to ":" (RabbitMQ__HostName).
public static class MessagingServiceCollectionExtensions
{
  public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
  {
    services.AddSingleton(new RabbitMqConfig(
      hostName: configuration.GetValue<string>("RabbitMQ:HostName")!,
      port: configuration.GetValue<int>("RabbitMQ:Port"),
      defaultQueue: configuration.GetValue<string>("RabbitMQ:DefaultQueue")!,
      steamRequestsQueue: configuration.GetValue<string>("RabbitMQ:SteamRequestsQueue")!,
      steamResultsQueue: configuration.GetValue<string>("RabbitMQ:SteamResultsQueue")!,
      instantGamingRequestsQueue: configuration.GetValue<string>("RabbitMQ:InstantGamingRequestsQueue")!,
      instantGamingResultsQueue: configuration.GetValue<string>("RabbitMQ:InstantGamingResultsQueue")!,
      ingestorRequestsQueue: GetRequired(configuration, "RabbitMQ:IngestorRequestsQueue"),
      ingestorResultsQueue: GetRequired(configuration, "RabbitMQ:IngestorResultsQueue"),
      ingestorChangesQueue: GetRequired(configuration, "RabbitMQ:IngestorChangesQueue"),
      userName: configuration.GetValue<string>("RabbitMQ:Username")!,
      password: configuration.GetValue<string>("RabbitMQ:Password")!
    ));

    services.AddSingleton(new RedisConfig(
      host: configuration.GetValue<string>("Redis:Host")!,
      port: configuration.GetValue<int>("Redis:Port"),
      password: configuration.GetValue<string>("Redis:Password"),
      database: configuration.GetValue<int>("Redis:Database")
    ));
    services.AddSingleton<IConnectionMultiplexer>(serviceProvider =>
    {
      var config = serviceProvider.GetRequiredService<RedisConfig>();
      return ConnectionMultiplexer.Connect(new ConfigurationOptions
      {
        EndPoints = { $"{config.Host}:{config.Port}" },
        Password = config.Password,
        DefaultDatabase = config.Database
      });
    });

    services.AddSingleton<RedisCacheDB>();
    services.AddSingleton<IBrockerPublisher, RabbitMqPublisher>();
    services.AddSingleton<PublisherFactory>();
    return services;
  }

  // TODO: Validate the other RabbitMQ and Redis settings the same way; they are read as before for now.
  private static string GetRequired(IConfiguration configuration, string key)
  {
    var value = configuration.GetValue<string>(key);
    return string.IsNullOrWhiteSpace(value)
      ? throw new InvalidOperationException($"💥Setting {key} is not set.")
      : value;
  }
}
