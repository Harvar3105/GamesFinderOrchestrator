using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using MongoDB.Driver;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

public class IngestorStateRepository(IMongoDatabase database) : IIngestorStateRepository
{
  public const string CollectionName = "ingestor_state";

  private readonly IMongoCollection<IngestorState> _collection = database.GetCollection<IngestorState>(CollectionName);

  public async Task<long?> GetSteamChangeNumberAsync()
  {
    var state = await _collection.Find(s => s.Id == IngestorState.SteamDocumentId).FirstOrDefaultAsync();
    return state?.SteamChangeNumber;
  }

  public async Task SetSteamChangeNumberAsync(long changeNumber)
  {
    var filter = Builders<IngestorState>.Filter.And(
      Builders<IngestorState>.Filter.Eq(s => s.Id, IngestorState.SteamDocumentId),
      Builders<IngestorState>.Filter.Lt(s => s.SteamChangeNumber, changeNumber));
    var update = Builders<IngestorState>.Update
      .Set(s => s.SteamChangeNumber, changeNumber)
      .Set(s => s.UpdatedAt, DateTime.UtcNow);

    try
    {
      await _collection.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = true });
    }
    catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
    {
      // The document exists with an equal or greater change number: the upsert tried to insert it again.
    }
  }
}
