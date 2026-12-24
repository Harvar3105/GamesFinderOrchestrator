namespace GamesFinder.Orchestrator.Domain.Interfaces.Repositories;

// Operations over all project data of one user, which is spread across several collections.
public interface IUserAccountRepository
{
  // Removes the user's integrations, profile picture and UserData. Idempotent: a repeated call finishes an interrupted removal.
  Task DeleteAllUserDataAsync(Guid userId, CancellationToken cancellationToken = default);
}
