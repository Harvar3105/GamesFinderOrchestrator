using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Ingestor.Options;
using GamesFinder.Orchestrator.Ingestor.Steam;
using GamesFinder.Orchestrator.Ingestor.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Ingestor;

public class IngestorTaskProcessorTests
{
  private readonly ISteamCatalogClient _client = Substitute.For<ISteamCatalogClient>();
  private readonly ISteamCatalogClientFactory _clientFactory = Substitute.For<ISteamCatalogClientFactory>();
  private readonly IIngestorResultSink _sink = Substitute.For<IIngestorResultSink>();
  private readonly IngestorTaskProcessor _processor;

  public IngestorTaskProcessorTests()
  {
    var options = Microsoft.Extensions.Options.Options.Create(new IngestorOptions
    {
      SteamSessionIdleTimeout = TimeSpan.FromMinutes(5),
      Endpoints = new SteamEndpointsOptions
      {
        StoreBaseUrl = new Uri("https://store.steampowered.com/"),
        StoreAssetsBaseUrl = new Uri("https://shared.akamai.steamstatic.com/store_item_assets/"),
      },
    });
    _client.IsConnected.Returns(true);
    _client.GetTagNamesAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<uint, string>());
    _clientFactory.ConnectAsync(Arg.Any<CancellationToken>()).Returns(_client);

    var session = new SteamSession(_clientFactory, options, TimeProvider.System, NullLogger<SteamSession>.Instance);
    var mapper = new SteamAppMapper(options, new SteamGenreTable(new Dictionary<int, string>()));
    _processor = new IngestorTaskProcessor(session, mapper, _sink, TimeProvider.System, NullLogger<IngestorTaskProcessor>.Instance);
  }

  [Fact]
  public async Task RefreshApps_SplitsAppsIntoGamesAndUnavailable()
  {
    var task = new IngestorRefreshAppsTask { AppIds = [400, 228980, 999], RedisResultKey = "key" };
    _client.GetAppsAsync(Arg.Any<IReadOnlyList<uint>>(), Arg.Any<CancellationToken>()).Returns(
    [
      Source(400, "game"),
      Source(228980, "tool"),
      new SteamAppSource(999, null, null, [], new Dictionary<ECurrency, SteamStoreItem>()),
    ]);
    IReadOnlyList<Game> games = [];
    IReadOnlyList<UnavailableSteamApp> unavailable = [];
    await _sink.SaveAppsAsync(task, Arg.Do<IReadOnlyList<Game>>(saved => games = saved), Arg.Do<IReadOnlyList<UnavailableSteamApp>>(saved => unavailable = saved));

    await _processor.ProcessAsync(task, CancellationToken.None);

    Assert.Equal(400, Assert.Single(games).SteamID);
    Assert.Equal(999, Assert.Single(unavailable).SteamId);
  }

  [Fact]
  public async Task RefreshApps_OnlySkippedApps_SavesNothing()
  {
    _client.GetAppsAsync(Arg.Any<IReadOnlyList<uint>>(), Arg.Any<CancellationToken>()).Returns([Source(228980, "tool")]);

    await _processor.ProcessAsync(new IngestorRefreshAppsTask { AppIds = [228980], RedisResultKey = "key" }, CancellationToken.None);

    await _sink.DidNotReceiveWithAnyArgs().SaveAppsAsync(default!, default!, default!);
  }

  [Fact]
  public async Task SyncDelta_WithoutChangeNumber_ReturnsOnlyTheCurrentOne()
  {
    _client.GetAppChangesSinceAsync(0, Arg.Any<CancellationToken>()).Returns(new SteamAppChanges(FullSyncRequired: true, 42014923, []));
    IngestorChanges? changes = null;
    await _sink.SaveChangesAsync(Arg.Any<IngestorSyncDeltaTask>(), Arg.Do<IngestorChanges>(saved => changes = saved));

    await _processor.ProcessAsync(new IngestorSyncDeltaTask { SinceChangeNumber = null, RedisResultKey = "key" }, CancellationToken.None);

    Assert.NotNull(changes);
    Assert.Equal((null, 42014923L, false), (changes.SinceChangeNumber, changes.CurrentChangeNumber, changes.FullSyncRequired));
    Assert.Empty(changes.AppIds);
  }

  [Fact]
  public async Task SyncDelta_WithChangeNumber_ReturnsChangedApps()
  {
    _client.GetAppChangesSinceAsync(42014900, Arg.Any<CancellationToken>()).Returns(new SteamAppChanges(false, 42014923, [400, 620]));
    IngestorChanges? changes = null;
    await _sink.SaveChangesAsync(Arg.Any<IngestorSyncDeltaTask>(), Arg.Do<IngestorChanges>(saved => changes = saved));

    await _processor.ProcessAsync(new IngestorSyncDeltaTask { SinceChangeNumber = 42014900, RedisResultKey = "key" }, CancellationToken.None);

    Assert.Equal([400L, 620L], changes!.AppIds);
    Assert.False(changes.FullSyncRequired);
  }

  [Fact]
  public async Task SyncDelta_TooOldChangeNumber_ReportsFullSyncRequired()
  {
    _client.GetAppChangesSinceAsync(1, Arg.Any<CancellationToken>()).Returns(new SteamAppChanges(true, 42014923, []));
    IngestorChanges? changes = null;
    await _sink.SaveChangesAsync(Arg.Any<IngestorSyncDeltaTask>(), Arg.Do<IngestorChanges>(saved => changes = saved));

    await _processor.ProcessAsync(new IngestorSyncDeltaTask { SinceChangeNumber = 1, RedisResultKey = "key" }, CancellationToken.None);

    Assert.True(changes!.FullSyncRequired);
  }

  [Fact]
  public async Task FailedSteamRequest_NextTaskOpensANewSession()
  {
    _client.GetAppChangesSinceAsync(Arg.Any<uint>(), Arg.Any<CancellationToken>())
      .Returns<SteamAppChanges>(_ => throw new TimeoutException(), _ => new SteamAppChanges(false, 2, []));
    var task = new IngestorSyncDeltaTask { SinceChangeNumber = 1, RedisResultKey = "key" };

    await Assert.ThrowsAsync<TimeoutException>(() => _processor.ProcessAsync(task, CancellationToken.None));
    await _processor.ProcessAsync(task, CancellationToken.None);

    await _clientFactory.Received(2).ConnectAsync(Arg.Any<CancellationToken>());
    await _client.Received(1).DisposeAsync();
  }

  [Fact]
  public async Task ConsecutiveTasks_ShareOneSession()
  {
    _client.GetAppChangesSinceAsync(Arg.Any<uint>(), Arg.Any<CancellationToken>()).Returns(new SteamAppChanges(false, 2, []));
    var task = new IngestorSyncDeltaTask { SinceChangeNumber = 1, RedisResultKey = "key" };

    await _processor.ProcessAsync(task, CancellationToken.None);
    await _processor.ProcessAsync(task, CancellationToken.None);

    await _clientFactory.Received(1).ConnectAsync(Arg.Any<CancellationToken>());
  }

  private static SteamAppSource Source(uint appId, string appType) => new(
    appId, 1, appType, [],
    new Dictionary<ECurrency, SteamStoreItem>
    {
      [ECurrency.USD] = new() { AppId = appId, Success = 1, Name = $"App {appId}", IsFree = true },
    });
}
