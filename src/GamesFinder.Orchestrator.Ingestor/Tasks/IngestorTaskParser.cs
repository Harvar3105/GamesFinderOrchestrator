using System.Text.Json;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Ingestor.Tasks;

/// <summary>Reads a task published by the API (System.Text.Json with default settings, PascalCase).</summary>
public static class IngestorTaskParser
{
  private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

  public static IngestorTask Parse(ReadOnlySpan<byte> body, int maxAppsPerTask)
  {
    IngestorTask? task;
    try
    {
      using var document = JsonDocument.Parse(body.ToArray());
      if (!TryGetProperty(document.RootElement, nameof(IngestorTask.TaskType), out var taskTypeElement))
        throw new InvalidIngestorTaskException("The task has no TaskType.");

      var taskType = taskTypeElement.Deserialize<EIngestorTaskType>(JsonOptions);
      task = taskType switch
      {
        EIngestorTaskType.RefreshApps => document.RootElement.Deserialize<IngestorRefreshAppsTask>(JsonOptions),
        EIngestorTaskType.SyncDelta => document.RootElement.Deserialize<IngestorSyncDeltaTask>(JsonOptions),
        _ => throw new InvalidIngestorTaskException($"Unknown task type {taskType}."),
      };
    }
    catch (JsonException exception)
    {
      throw new InvalidIngestorTaskException($"The task is not valid JSON: {exception.Message}", exception);
    }

    if (task is null) throw new InvalidIngestorTaskException("The task is empty.");
    Validate(task, maxAppsPerTask);
    return task;
  }

  private static void Validate(IngestorTask task, int maxAppsPerTask)
  {
    if (string.IsNullOrWhiteSpace(task.RedisResultKey))
      throw new InvalidIngestorTaskException($"Task {task.TaskId} has no RedisResultKey.");

    switch (task)
    {
      case IngestorRefreshAppsTask refresh:
        if (refresh.AppIds.Count == 0 || refresh.AppIds.Count > maxAppsPerTask)
          throw new InvalidIngestorTaskException($"Task {task.TaskId} must have 1 to {maxAppsPerTask} app ids.");
        if (refresh.AppIds.Any(appId => appId is <= 0 or > uint.MaxValue))
          throw new InvalidIngestorTaskException($"Task {task.TaskId} has an app id out of the Steam range.");
        break;

      case IngestorSyncDeltaTask { SinceChangeNumber: < 0 or > uint.MaxValue }:
        throw new InvalidIngestorTaskException($"Task {task.TaskId} has a change number out of the Steam range.");
    }
  }

  private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
  {
    value = default;
    if (element.ValueKind != JsonValueKind.Object) return false;

    foreach (var property in element.EnumerateObject())
    {
      if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
      value = property.Value;
      return true;
    }
    return false;
  }
}
