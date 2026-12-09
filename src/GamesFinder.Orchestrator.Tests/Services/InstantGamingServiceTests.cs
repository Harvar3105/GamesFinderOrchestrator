using GamesFinder.Orchestrator.Domain.Classes;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.InstantGaming;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Publisher;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Services.ApplicationServices;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Services;

public class InstantGamingServiceTests
{
  private readonly IBrockerPublisher _broker = Substitute.For<IBrockerPublisher>();
  private readonly IGameOfferRepository _offers = Substitute.For<IGameOfferRepository>();
  private readonly List<InstantGamingScrapeTask> _published = [];

  public InstantGamingServiceTests()
  {
    _broker.When(broker => broker.PublishAsync(Arg.Any<object>(), Arg.Any<string?>()))
      .Do(call => _published.Add((InstantGamingScrapeTask)call.ArgAt<object>(0)));
  }

  private InstantGamingService CreateService(int workerCount, int? overrideBatchSize, int maxBatchSize)
  {
    var config = new RabbitMqConfig("localhost", 5672, "default", "ig-requests", "ig-results",
      "ingestor-requests", "ingestor-results", "ingestor-changes", "guest", "guest");
    var factory = new PublisherFactory(_broker, NullLoggerFactory.Instance, config);
    var options = new WorkersOptions(workerCount, overrideBatchSize, maxBatchSize);
    return new InstantGamingService(factory, options, _offers, NullLogger<InstantGamingService>.Instance);
  }

  private static List<string> Ids(int count) => Enumerable.Range(1, count).Select(id => id.ToString()).ToList();

  [Fact]
  public async Task PublishIdsScrapeTaskAsync_CapsTheBatchPerWorkerAtTheMaximum()
  {
    var service = CreateService(workerCount: 5, overrideBatchSize: null, maxBatchSize: 200);

    await service.PublishIdsScrapeTaskAsync(Ids(10_000), updateExisting: true);

    Assert.Equal(50, _published.Count);
    Assert.All(_published, task => Assert.Equal(200, task.VendorsIds.Count()));
  }

  [Fact]
  public async Task PublishIdsScrapeTaskAsync_SpreadsSmallRequestsOverTheWorkers()
  {
    var service = CreateService(workerCount: 5, overrideBatchSize: null, maxBatchSize: 200);

    await service.PublishIdsScrapeTaskAsync(Ids(450), updateExisting: true);

    Assert.Equal([90, 90, 90, 90, 90], _published.Select(task => task.VendorsIds.Count()));
  }

  [Fact]
  public async Task PublishIdsScrapeTaskAsync_CapsTheOverrideBatchSizeAtTheMaximum()
  {
    var service = CreateService(workerCount: 5, overrideBatchSize: 500, maxBatchSize: 200);

    await service.PublishIdsScrapeTaskAsync(Ids(450), updateExisting: true);

    Assert.Equal([200, 200, 50], _published.Select(task => task.VendorsIds.Count()));
  }

  [Fact]
  public async Task PublishIdsScrapeTaskAsync_KeepsEveryIdOnceAndInOrder()
  {
    var service = CreateService(workerCount: 1, overrideBatchSize: null, maxBatchSize: 7);

    await service.PublishIdsScrapeTaskAsync(Ids(20), updateExisting: true);

    Assert.Equal(Enumerable.Range(1, 20).Select(id => (long)id), _published.SelectMany(task => task.VendorsIds));
  }

  [Fact]
  public async Task PublishIdsScrapeTaskAsync_SkipsIdsOfStoredOffers()
  {
    _offers.GetAllVendorIds(EVendor.InstantGaming).Returns([2L, 4L]);
    var service = CreateService(workerCount: 1, overrideBatchSize: null, maxBatchSize: 200);

    await service.PublishIdsScrapeTaskAsync(Ids(5));

    Assert.Equal([1L, 3L, 5L], Assert.Single(_published).VendorsIds);
  }

  [Fact]
  public void WorkersOptions_RejectsANonPositiveMaximum()
  {
    Assert.Throws<ArgumentOutOfRangeException>(() => new WorkersOptions(5, null, 0));
  }
}
