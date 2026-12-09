namespace GamesFinder.Orchestrator.Domain.Classes.Ingestor;

// Bound from the "IngestorTaskLimits" section in both the API and the Ingestor worker
// (appsettings.json, overridden by environment variables such as IngestorTaskLimits__AppsPerTask).
// There are no defaults in code: missing values fail the startup validation.
public sealed class IngestorTaskLimits
{
  public const string SectionName = "IngestorTaskLimits";

  // Apps per IngestorRefreshAppsTask: the API splits requests into tasks of this size, the worker rejects larger tasks.
  // One task of 200 apps takes about 5-10 seconds, far below the RabbitMQ consumer timeout.
  public int AppsPerTask { get; set; }

  // Apps per refresh request to the API; the API splits them into tasks. Used only by the API.
  public int AppsPerRequest { get; set; }
}
