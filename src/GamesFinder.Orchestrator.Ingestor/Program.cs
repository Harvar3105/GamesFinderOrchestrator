using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Ingestor.Messaging;
using GamesFinder.Orchestrator.Ingestor.Options;
using GamesFinder.Orchestrator.Ingestor.Steam;
using GamesFinder.Orchestrator.Ingestor.Tasks;
using GamesFinder.Orchestrator.Publisher;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<IngestorOptions>()
  .Bind(builder.Configuration.GetSection(IngestorOptions.SectionName))
  .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<IngestorOptions>, IngestorOptionsValidator>();

builder.Services.AddOptions<IngestorTaskLimits>()
  .Bind(builder.Configuration.GetSection(IngestorTaskLimits.SectionName))
  .Validate(limits => limits.AppsPerTask > 0, $"{IngestorTaskLimits.SectionName}:{nameof(IngestorTaskLimits.AppsPerTask)} must be greater than zero.")
  .ValidateOnStart();

builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddSingleton<ISteamCatalogClientFactory, SteamCatalogClientFactory>();
builder.Services.AddSingleton(serviceProvider => SteamGenreTable.Load(
  Path.Combine(AppContext.BaseDirectory, serviceProvider.GetRequiredService<IOptions<IngestorOptions>>().Value.GenresFilePath),
  serviceProvider.GetRequiredService<ILogger<SteamGenreTable>>()));
builder.Services.AddSingleton<SteamAppMapper>();
builder.Services.AddSingleton<SteamSession>();

builder.Services.AddSingleton<IIngestorResultSink, RedisIngestorResultSink>();
builder.Services.AddSingleton<IngestorTaskProcessor>();
builder.Services.AddHostedService<IngestorRequestsConsumer>();

builder.Build().Run();
