using GamesFinder.Orchestrator.Domain.Classes;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.InstantGaming;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;
using GamesFinder.Orchestrator.Publisher;
using Microsoft.Extensions.Logging;

namespace GamesFinder.Orchestrator.Services.ApplicationServices;

public class InstantGamingService : VendorsService<InstantGamingScrapeTask>, IInstantGamingService
{
  private readonly WorkersOptions _workersOptions;
  private readonly IGameOfferRepository _offerRepository;
  public InstantGamingService(PublisherFactory factory, WorkersOptions workersOptions, IGameOfferRepository offerRepository, ILogger<InstantGamingService> logger)
    : base(factory.Create<InstantGamingScrapeTask>(), logger)
  {
    _offerRepository = offerRepository;
    _workersOptions = workersOptions;
  }

  public override string TaskRedisKeyPrefix => $"instantgaming:scrape:result:{Guid.NewGuid()}";

  public async Task PublishIdsScrapeTaskAsync(List<string> vendorsIds, bool updateExisting = false)
  {
    if (vendorsIds == null || vendorsIds.Count() == 0)
    {
      _logger.LogWarning("Steam ID list cannot be empty.");
      throw new ArgumentException("Steam ID list cannot be empty.");
    }

    var parsedVendorIds = ParseVendorIds(vendorsIds);

    List<long> selectedVendorIds = [];
    if (updateExisting)
    {
      selectedVendorIds = parsedVendorIds;
    }
    else
    {
      selectedVendorIds = await RemoveExistingVendorIds(parsedVendorIds);
    }

    var batchSize = GetBatchSize(selectedVendorIds.Count());
    await PublishTask(selectedVendorIds, batchSize);
  }

  public async Task PublishRangeScrapeTaskAsync(int minId, int maxId, bool updateExisting = false)
  {
    if (minId < 0 || maxId < 0 || maxId <= minId)
    {
      _logger.LogWarning($"Invalid range for Instant Gaming scrape task: StartId={minId}, EndId={maxId}");
      throw new ArgumentException("Invalid range for Instant Gaming scrape task.");
    }

    var ids = Enumerable.Range(minId, maxId - minId + 1).ToList();
    List<long> selectedVendorIds = [];
    if (updateExisting)
    {
      selectedVendorIds = ids.Select(id => (long)id).ToList();
    }
    else
    {
      selectedVendorIds = await RemoveExistingVendorIds(ids.Select(id => (long)id).ToList());
    }

    var batchSize = GetBatchSize(selectedVendorIds.Count());
    await PublishTask(selectedVendorIds, batchSize);
  }

  public async Task PublishUpToMaxIdScrapeTaskAsync(int maxId, bool updateExisting = false) // Max id is exclusive
  {
    if (maxId < 0)
    {
      _logger.LogWarning("Invalid upToId for Instant Gaming scrape task: UpToId={UpToId}", maxId);
      throw new ArgumentException("Invalid upToId for Instant Gaming scrape task.");
    }

    var ids = Enumerable.Range(0, maxId).ToList();
    List<long> selectedVendorIds = [];
    if (updateExisting)
    {
      selectedVendorIds = ids.Select(id => (long)id).ToList();
    }
    else
    {
      selectedVendorIds = await RemoveExistingVendorIds(ids.Select(id => (long)id).ToList());
    }

    var batchSize = GetBatchSize(selectedVendorIds.Count());
    await PublishTask(selectedVendorIds, batchSize);
  }

  // Ids are spread over the workers, but one task never holds more than InstantGamingMaxBatchSize ids, so a large
  // request becomes more tasks instead of bigger ones.
  private int GetBatchSize(int totalItems)
  {
    var batchSize = _workersOptions.InstantGamingOverrideBatchSize
      ?? CalculateBatchSize(totalItems, _workersOptions.InstantGamingWorkerCount);
    return Math.Clamp(batchSize, 1, _workersOptions.InstantGamingMaxBatchSize);
  }

  private async Task<List<long>> RemoveExistingVendorIds(List<long> vendorIds)
  {
    var existingVendorIds = (await _offerRepository.GetAllVendorIds(EVendor.InstantGaming)).ToHashSet();
    return vendorIds.Where(id => !existingVendorIds.Contains(id)).ToList();
  }

  private async Task PublishTask(List<long> vendorIds, int batchSize)
  {
    foreach (var batch in vendorIds.Chunk(batchSize))
    {
      var task = new InstantGamingScrapeTask
      {
        VendorsIds = batch.ToList(),
        RedisResultKey = TaskRedisKeyPrefix,
      };
      await BatchPublishAsync(task);
    }
  }

  private List<long> ParseVendorIds(List<string> vendorsIds)
  {
    var parsedVendorIds = new List<long>();
    foreach (var id in vendorsIds)
    {
      if (long.TryParse(id, out var parsedId))
      {
        parsedVendorIds.Add(parsedId);
      }
      else
      {
        _logger.LogWarning("Invalid vendor ID: {VendorId}. Skipping.", id);
      }
    }
    return parsedVendorIds;
  }
}
