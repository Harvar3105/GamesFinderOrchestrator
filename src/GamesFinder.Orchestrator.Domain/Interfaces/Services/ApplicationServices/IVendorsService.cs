using GamesFinder.Orchestrator.Domain.Classes.Tasks;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;

namespace GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;

public interface IVendorsService<TTask>
{
  protected abstract Task BatchPublishAsync(TTask task);
  protected int CalculateBatchSize(int totalItems, int workersCount);
  string TaskRedisKeyPrefix { get; }
}