using System.Text.Json.Serialization;

namespace GamesFinder.Orchestrator.Domain.Enums;

// Discriminator of the tasks in the ingestor-requests queue; written as a string.
[JsonConverter(typeof(JsonStringEnumConverter<EIngestorTaskType>))]
public enum EIngestorTaskType
{
  RefreshApps,
  SyncDelta,
}
