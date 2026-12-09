using GamesFinder.Orchestrator.Ingestor.Options;
using GamesFinder.Orchestrator.Ingestor.Steam;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<IngestorOptions>()
  .Bind(builder.Configuration.GetSection(IngestorOptions.SectionName))
  .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<IngestorOptions>, IngestorOptionsValidator>();

builder.Services.AddSingleton<ISteamCatalogClientFactory, SteamCatalogClientFactory>();
builder.Services.AddSingleton(serviceProvider => SteamGenreTable.Load(
  Path.Combine(AppContext.BaseDirectory, serviceProvider.GetRequiredService<IOptions<IngestorOptions>>().Value.GenresFilePath),
  serviceProvider.GetRequiredService<ILogger<SteamGenreTable>>()));
builder.Services.AddSingleton<SteamAppMapper>();

// TODO: Register RabbitMQ, Redis and the consumer of the ingestor-requests queue.

builder.Build().Run();
