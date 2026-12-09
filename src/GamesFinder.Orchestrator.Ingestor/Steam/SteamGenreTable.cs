namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <summary>
/// English names of Steam genres by genre id, read from a CSV file with a header line and <c>id,name</c> lines.
/// TODO: Replace the file with a Steam source of genre names.
/// </summary>
public sealed class SteamGenreTable(IReadOnlyDictionary<int, string> namesById)
{
  public string? GetName(int genreId) => namesById.GetValueOrDefault(genreId);

  public static SteamGenreTable Load(string filePath, ILogger logger)
  {
    if (!File.Exists(filePath))
    {
      logger.LogWarning("⚠️Steam genre table {FilePath} not found, games are stored without genres", filePath);
      return new SteamGenreTable(new Dictionary<int, string>());
    }

    var namesById = new Dictionary<int, string>();
    foreach (var line in File.ReadLines(filePath).Skip(1))
    {
      var separatorIndex = line.IndexOf(',');
      if (separatorIndex < 0 || !int.TryParse(line.AsSpan(0, separatorIndex), out var genreId))
      {
        if (!string.IsNullOrWhiteSpace(line)) logger.LogWarning("⚠️Skipping malformed Steam genre line {Line}", line);
        continue;
      }

      namesById[genreId] = line[(separatorIndex + 1)..].Trim().Trim('"');
    }

    logger.LogInformation("✅Loaded {Count} Steam genres from {FilePath}", namesById.Count, filePath);
    return new SteamGenreTable(namesById);
  }
}
