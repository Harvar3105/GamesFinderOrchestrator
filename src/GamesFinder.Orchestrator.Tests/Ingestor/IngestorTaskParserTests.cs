using System.Text;
using System.Text.Json;
using GamesFinder.Orchestrator.Domain.Classes.Tasks.Ingestor;
using GamesFinder.Orchestrator.Ingestor.Tasks;

namespace GamesFinder.Orchestrator.Tests.Ingestor;

public class IngestorTaskParserTests
{
  private const int MaxAppsPerTask = 200;

  // The API publishes tasks through RabbitMqPublisher: JsonSerializer.Serialize(object) with default settings.
  private static byte[] Published(object task) => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(task));

  [Fact]
  public void Parse_PublishedRefreshTask_ReadsIt()
  {
    var published = new IngestorRefreshAppsTask { AppIds = [400, 620], RedisResultKey = "ingestor:refresh:result:1" };

    var task = Assert.IsType<IngestorRefreshAppsTask>(IngestorTaskParser.Parse(Published(published), MaxAppsPerTask));

    Assert.Equal(published.TaskId, task.TaskId);
    Assert.Equal([400L, 620L], task.AppIds);
    Assert.Equal("ingestor:refresh:result:1", task.RedisResultKey);
  }

  [Theory]
  [InlineData(null)]
  [InlineData(42014923L)]
  public void Parse_PublishedSyncDeltaTask_ReadsIt(long? sinceChangeNumber)
  {
    var published = new IngestorSyncDeltaTask { SinceChangeNumber = sinceChangeNumber, RedisResultKey = "ingestor:sync-delta:result:1" };

    var task = Assert.IsType<IngestorSyncDeltaTask>(IngestorTaskParser.Parse(Published(published), MaxAppsPerTask));

    Assert.Equal(sinceChangeNumber, task.SinceChangeNumber);
  }

  [Fact]
  public void Parse_TaskTypeWrittenAsString()
  {
    var json = JsonSerializer.Serialize(new IngestorSyncDeltaTask { RedisResultKey = "key" });

    Assert.Contains("\"TaskType\":\"SyncDelta\"", json);
  }

  [Theory]
  [InlineData("not json")]
  [InlineData("[]")]
  [InlineData("""{"RedisResultKey":"key","AppIds":[400]}""")]
  [InlineData("""{"TaskType":"Unknown","RedisResultKey":"key"}""")]
  [InlineData("""{"TaskType":"RefreshApps","RedisResultKey":"key","AppIds":[]}""")]
  [InlineData("""{"TaskType":"RefreshApps","RedisResultKey":"key","AppIds":[0]}""")]
  [InlineData("""{"TaskType":"RefreshApps","RedisResultKey":"key","AppIds":[4294967296]}""")]
  [InlineData("""{"TaskType":"RefreshApps","AppIds":[400]}""")]
  [InlineData("""{"TaskType":"SyncDelta","RedisResultKey":"key","SinceChangeNumber":-1}""")]
  public void Parse_InvalidTask_Throws(string body)
  {
    Assert.Throws<InvalidIngestorTaskException>(() => IngestorTaskParser.Parse(Encoding.UTF8.GetBytes(body), MaxAppsPerTask));
  }

  [Fact]
  public void Parse_TooManyAppIds_Throws()
  {
    var published = new IngestorRefreshAppsTask { AppIds = [.. Enumerable.Range(1, 201).Select(id => (long)id)], RedisResultKey = "key" };

    Assert.Throws<InvalidIngestorTaskException>(() => IngestorTaskParser.Parse(Published(published), MaxAppsPerTask));
  }
}
