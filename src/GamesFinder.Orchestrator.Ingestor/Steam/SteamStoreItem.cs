using System.Text.Json;
using System.Text.Json.Serialization;

namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <summary>The part of an <c>IStoreBrowseService/GetItems</c> store item that the catalog uses.</summary>
public sealed record SteamStoreItem
{
  /// <summary>Snake-case names; 64-bit numbers such as prices come as strings.</summary>
  public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
  {
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
  };

  [JsonPropertyName("appid")]
  public uint AppId { get; init; }

  /// <summary>Steam result code, 1 when the store has the item.</summary>
  public int Success { get; init; }

  public string? Name { get; init; }
  public string? StoreUrlPath { get; init; }
  public bool IsFree { get; init; }
  public bool IsComingSoon { get; init; }

  [JsonPropertyName("tagids")]
  public IReadOnlyList<uint> TagIds { get; init; } = [];

  public IReadOnlyList<SteamStoreTag> Tags { get; init; } = [];
  public SteamStoreReviews? Reviews { get; init; }
  public SteamStoreBasicInfo? BasicInfo { get; init; }
  public SteamStoreAssets? Assets { get; init; }
  public SteamStoreRelease? Release { get; init; }
  public SteamStorePlatforms? Platforms { get; init; }
  public SteamStorePurchaseOption? BestPurchaseOption { get; init; }
  public IReadOnlyList<SteamStorePurchaseOption> PurchaseOptions { get; init; } = [];
}

public sealed record SteamStoreTag
{
  [JsonPropertyName("tagid")]
  public uint TagId { get; init; }

  public int Weight { get; init; }
}

public sealed record SteamStoreReviews
{
  public SteamStoreReviewSummary? SummaryFiltered { get; init; }
}

public sealed record SteamStoreReviewSummary
{
  public int ReviewCount { get; init; }
  public int PercentPositive { get; init; }
}

public sealed record SteamStoreBasicInfo
{
  public string? ShortDescription { get; init; }
}

public sealed record SteamStoreAssets
{
  /// <summary>Path with a file placeholder, for example <c>steam/apps/570/${FILENAME}?t=1700000000</c>.</summary>
  public string? AssetUrlFormat { get; init; }

  public string? Header { get; init; }
}

public sealed record SteamStoreRelease
{
  public bool IsComingSoon { get; init; }
}

public sealed record SteamStorePlatforms
{
  public bool Windows { get; init; }
  public bool Mac { get; init; }
  public bool SteamosLinux { get; init; }
}

public sealed record SteamStorePurchaseOption
{
  [JsonPropertyName("packageid")]
  public uint PackageId { get; init; }

  public long FinalPriceInCents { get; init; }

  /// <summary>Price before the discount; zero when there is no discount.</summary>
  public long OriginalPriceInCents { get; init; }
}
