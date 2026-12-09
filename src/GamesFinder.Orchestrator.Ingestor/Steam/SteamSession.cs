using GamesFinder.Orchestrator.Ingestor.Options;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <summary>
/// One Steam session shared by consecutive tasks: connecting takes a few seconds, a task only 5-10.
/// It reconnects when Steam closed the connection or a task failed, and closes after the idle timeout.
/// </summary>
public sealed class SteamSession(
  ISteamCatalogClientFactory clientFactory,
  IOptions<IngestorOptions> options,
  TimeProvider timeProvider,
  ILogger<SteamSession> logger) : IAsyncDisposable
{
  private readonly SemaphoreSlim _lock = new(1, 1);
  private ISteamCatalogClient? _client;
  private DateTimeOffset _lastUsedAt;

  /// <summary>Runs the action with a connected client; other tasks and the idle check wait meanwhile.</summary>
  public async Task<TResult> UseAsync<TResult>(Func<ISteamCatalogClient, Task<TResult>> action, CancellationToken cancellationToken)
  {
    await _lock.WaitAsync(cancellationToken);
    try
    {
      if (_client is not { IsConnected: true }) await ReconnectAsync(cancellationToken);
      try
      {
        return await action(_client!);
      }
      catch
      {
        // A failed request may leave the session in a bad state; the next task starts with a new one.
        await CloseAsync();
        throw;
      }
    }
    finally
    {
      _lastUsedAt = timeProvider.GetUtcNow();
      _lock.Release();
    }
  }

  public async Task CloseIfIdleAsync(CancellationToken cancellationToken)
  {
    if (!await _lock.WaitAsync(TimeSpan.Zero, cancellationToken)) return;
    try
    {
      if (_client is not null && timeProvider.GetUtcNow() - _lastUsedAt >= options.Value.SteamSessionIdleTimeout)
      {
        logger.LogInformation("Closing the idle Steam session");
        await CloseAsync();
      }
    }
    finally
    {
      _lock.Release();
    }
  }

  private async Task ReconnectAsync(CancellationToken cancellationToken)
  {
    await CloseAsync();
    _client = await clientFactory.ConnectAsync(cancellationToken);
  }

  private async Task CloseAsync()
  {
    if (_client is null) return;

    try
    {
      await _client.DisposeAsync();
    }
    catch (Exception exception)
    {
      logger.LogWarning(exception, "⚠️Could not close the Steam session cleanly");
    }
    _client = null;
  }

  public async ValueTask DisposeAsync()
  {
    await CloseAsync();
    _lock.Dispose();
  }
}
