using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Publisher;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Services.ApplicationServices;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Services;

public class IngestorServiceTests
{
  private const string RequestsQueue = "ingestor-requests";

  private readonly IBrockerPublisher _broker = Substitute.For<IBrockerPublisher>();
  private readonly IIngestorStateRepository _state = Substitute.For<IIngestorStateRepository>();
  private readonly List<(object Task, string? Queue)> _published = [];
  private readonly IngestorService _service;

  public IngestorServiceTests()
  {
    _broker.When(broker => broker.PublishAsync(Arg.Any<object>(), Arg.Any<string?>()))
      .Do(call => _published.Add((call.ArgAt<object>(0), call.ArgAt<string?>(1))));

    var config = new RabbitMqConfig("localhost", 5672, "default", "steam-requests", "steam-results", "ig-requests", "ig-results",
      RequestsQueue, "ingestor-results", "ingestor-changes", "guest", "guest");
    var factory = new PublisherFactory(_broker, NullLoggerFactory.Instance, config);
    var limits = Microsoft.Extensions.Options.Options.Create(new IngestorTaskLimits { AppsPerTask = 200, AppsPerRequest = 100_000 });
    _service = new IngestorService(factory, _state, limits, NullLogger<IngestorService>.Instance);
  }

  [Fact]
  public async Task PublishRefreshAppsAsync_SplitsUniqueIdsIntoTasksOf200()
  {
    var appIds = Enumerable.Range(1, 450).Select(id => (long)id).Concat([1, 2, 3]);

    var taskCount = await _service.PublishRefreshAppsAsync(appIds);

    Assert.Equal(3, taskCount);
    var tasks = _published.Select(published => Assert.IsType<IngestorRefreshAppsTask>(published.Task)).ToList();
    Assert.Equal([200, 200, 50], tasks.Select(task => task.AppIds.Count));
    Assert.Equal(450, tasks.SelectMany(task => task.AppIds).Distinct().Count());
    Assert.All(_published, published => Assert.Equal(RequestsQueue, published.Queue));
    Assert.Equal(3, tasks.Select(task => task.RedisResultKey).Distinct().Count());
  }

  [Fact]
  public async Task PublishSyncDeltaAsync_SendsTheStoredChangeNumber()
  {
    _state.GetSteamChangeNumberAsync().Returns(42014923L);

    var sinceChangeNumber = await _service.PublishSyncDeltaAsync();

    Assert.Equal(42014923L, sinceChangeNumber);
    var task = Assert.IsType<IngestorSyncDeltaTask>(Assert.Single(_published).Task);
    Assert.Equal(42014923L, task.SinceChangeNumber);
  }

  [Fact]
  public async Task ApplyChangesAsync_RequestsChangedAppsThenStoresTheChangeNumber()
  {
    await _service.ApplyChangesAsync(new IngestorChanges { SinceChangeNumber = 1, CurrentChangeNumber = 2, AppIds = [400, 620] });

    var task = Assert.IsType<IngestorRefreshAppsTask>(Assert.Single(_published).Task);
    Assert.Equal([400L, 620L], task.AppIds);
    await _state.Received(1).SetSteamChangeNumberAsync(2);
  }

  [Fact]
  public async Task ApplyChangesAsync_NoChangedApps_OnlyStoresTheChangeNumber()
  {
    await _service.ApplyChangesAsync(new IngestorChanges { SinceChangeNumber = null, CurrentChangeNumber = 42014923 });

    Assert.Empty(_published);
    await _state.Received(1).SetSteamChangeNumberAsync(42014923);
  }

  [Fact]
  public async Task ApplyChangesAsync_FullSyncRequired_KeepsTheChangeNumber()
  {
    await _service.ApplyChangesAsync(new IngestorChanges { SinceChangeNumber = 1, CurrentChangeNumber = 42014923, FullSyncRequired = true });

    Assert.Empty(_published);
    await _state.DidNotReceive().SetSteamChangeNumberAsync(Arg.Any<long>());
  }
}
