namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

// Methods throw on failure.
public interface IIngestorStateRepository
{
  // Null when no delta sync has completed yet.
  Task<long?> GetSteamChangeNumberAsync();

  // Stores the change number unless a greater one is stored, so a late or repeated result cannot move the cursor back.
  Task SetSteamChangeNumberAsync(long changeNumber);
}
