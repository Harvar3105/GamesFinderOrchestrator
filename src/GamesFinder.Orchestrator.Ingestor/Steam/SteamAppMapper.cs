using System.Net;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Ingestor.Options;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.Ingestor.Steam;

/// <summary>
/// Maps Steam data of one app to a <see cref="Game"/> with its Steam offer. The game gets a new Id:
/// the Orchestrator replaces it with the Id of the stored game with the same Steam id.
/// </summary>
public sealed class SteamAppMapper(IOptions<IngestorOptions> options, SteamGenreTable genres)
{
  // Store metadata does not depend on the country, so it is taken from the first store item found in this order.
  private static readonly ECurrency[] MetadataCurrencyOrder = [ECurrency.USD, ECurrency.EUR];

  private readonly SteamEndpointsOptions _endpoints = options.Value.Endpoints;

  public SteamAppMappingResult Map(SteamAppSource source, IReadOnlyDictionary<uint, string> tagNames, DateTime observedAt)
  {
    if (source.ChangeNumber is null) return new(ESteamAppMappingOutcome.Unavailable, null);

    bool isDlc;
    if (string.Equals(source.AppType, "game", StringComparison.OrdinalIgnoreCase)) isDlc = false;
    else if (string.Equals(source.AppType, "dlc", StringComparison.OrdinalIgnoreCase)) isDlc = true;
    else return new(ESteamAppMappingOutcome.Skipped, null);

    var storeItem = MetadataCurrencyOrder
      .Select(currency => source.StoreItems.GetValueOrDefault(currency))
      .FirstOrDefault(item => item is not null);
    if (storeItem is null || string.IsNullOrWhiteSpace(storeItem.Name)) return new(ESteamAppMappingOutcome.Unavailable, null);

    var name = storeItem.Name.Trim();
    var storeUrl = GetStoreUrl(source.AppId, storeItem).ToString();
    var reviews = storeItem.Reviews?.SummaryFiltered;
    var (positiveReviews, negativeReviews) = GetReviewCounts(reviews);

    var game = new Game(
      name,
      source.AppId,
      description: GetDescription(storeItem),
      steamUrl: storeUrl,
      headerImage: GetHeaderImageUrl(storeItem)?.ToString(),
      storeMetadata: new Game.GameStoreMetadata
      {
        Tags = GetTags(storeItem, tagNames),
        Genres = [.. source.GenreIds.Select(genres.GetName).OfType<string>().Distinct()],
        PositiveReviews = positiveReviews,
        NegativeReviews = negativeReviews,
        PositiveReviewsPercent = positiveReviews + negativeReviews > 0 ? reviews!.PercentPositive : 0,
      })
    {
      IsDLC = isDlc,
      IsReleased = !(storeItem.IsComingSoon || storeItem.Release?.IsComingSoon == true),
      InPackages = GetPackageIds(source.StoreItems.Values),
    };

    var prices = GetPrices(source.StoreItems, observedAt);
    game.InitialPrices = [.. prices.Select(price => price.Initial)];
    game.Offers =
    [
      new GameOffer
      {
        GameId = game.Id,
        Vendor = EVendor.Steam,
        VendorsGameId = source.AppId.ToString(),
        VendorsUrl = storeUrl,
        OfferName = name,
        Available = source.StoreItems.Values.Any(item => item.IsFree || item.BestPurchaseOption is not null),
        Prices = [.. prices.Select(price => price.Final)],
        ActivationPlatform = EActivationPlatform.Steam,
        ActivationRegion = ERegion.Global,
        Devices = GetDevices(storeItem),
      },
    ];

    return new(ESteamAppMappingOutcome.Mapped, game);
  }

  // FIXME: GetItems returns no short description for some apps (e.g. Portal, 400), so they are stored without one.
  // Planned fix: correct such anomalies manually through the frontend (see Known issues in PROJECT_STRUCTURE.md).
  private static string? GetDescription(SteamStoreItem storeItem)
  {
    var description = WebUtility.HtmlDecode(storeItem.BasicInfo?.ShortDescription)?.Trim();
    return string.IsNullOrEmpty(description) ? null : description;
  }

  private Uri GetStoreUrl(uint appId, SteamStoreItem storeItem)
  {
    var path = string.IsNullOrWhiteSpace(storeItem.StoreUrlPath) ? $"app/{appId}/" : storeItem.StoreUrlPath.TrimStart('/');
    return new Uri(_endpoints.StoreBaseUrl!, path);
  }

  private Uri? GetHeaderImageUrl(SteamStoreItem storeItem)
  {
    var assets = storeItem.Assets;
    if (string.IsNullOrEmpty(assets?.AssetUrlFormat) || string.IsNullOrEmpty(assets.Header)) return null;

    return new Uri(_endpoints.StoreAssetsBaseUrl!, assets.AssetUrlFormat.Replace("${FILENAME}", assets.Header));
  }

  private static List<long> GetPackageIds(IEnumerable<SteamStoreItem> storeItems) =>
  [
    .. storeItems
      .SelectMany(item => item.PurchaseOptions)
      .Where(option => option.PackageId > 0)
      .Select(option => (long)option.PackageId)
      .Distinct()
      .Order(),
  ];

  private static List<string> GetTags(SteamStoreItem storeItem, IReadOnlyDictionary<uint, string> tagNames)
  {
    var tagIds = storeItem.Tags.Count > 0
      ? storeItem.Tags.OrderByDescending(tag => tag.Weight).Select(tag => tag.TagId)
      : storeItem.TagIds;

    return [.. tagIds.Select(tagId => tagNames.GetValueOrDefault(tagId)).OfType<string>().Distinct()];
  }

  // Steam reports the review count and the positive share; the counts are derived from them.
  private static (int Positive, int Negative) GetReviewCounts(SteamStoreReviewSummary? summary)
  {
    if (summary is null || summary.ReviewCount <= 0) return (0, 0);

    var positiveCount = (int)Math.Round(summary.ReviewCount * summary.PercentPositive / 100.0);
    return (positiveCount, summary.ReviewCount - positiveCount);
  }

  private static List<EDevice> GetDevices(SteamStoreItem storeItem)
  {
    var devices = new List<EDevice>();
    if (storeItem.Platforms?.Windows == true) devices.Add(EDevice.PC);
    if (storeItem.Platforms?.Mac == true) devices.Add(EDevice.Mac);
    if (storeItem.Platforms?.SteamosLinux == true) devices.Add(EDevice.Linux);
    return devices;
  }

  // The initial price (without a discount) belongs to the game, the final price to the Steam offer. A free app costs zero.
  private static List<(Price Initial, Price Final)> GetPrices(IReadOnlyDictionary<ECurrency, SteamStoreItem> storeItems, DateTime observedAt)
  {
    var prices = new List<(Price, Price)>();
    foreach (var (currency, item) in storeItems.OrderBy(currencyItem => currencyItem.Key))
    {
      decimal initialAmount, finalAmount;
      if (item.IsFree)
      {
        (initialAmount, finalAmount) = (0, 0);
      }
      else if (item.BestPurchaseOption is { } option)
      {
        finalAmount = option.FinalPriceInCents / 100m;
        initialAmount = option.OriginalPriceInCents > 0 ? option.OriginalPriceInCents / 100m : finalAmount;
      }
      else
      {
        continue;
      }

      prices.Add((
        new Price { Currency = currency, Amount = initialAmount, UpdatedAt = observedAt },
        new Price { Currency = currency, Amount = finalAmount, UpdatedAt = observedAt }));
    }

    return prices;
  }
}
