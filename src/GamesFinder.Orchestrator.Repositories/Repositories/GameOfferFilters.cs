using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Contracts;
using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;

namespace GamesFinder.Orchestrator.Repositories.Repositories;

// The single definition of the offer conditions of GamesFilter, shared by the catalog aggregation and price queries.
// Enums are stored as strings.
internal static class GameOfferFilters
{
  private static readonly ERegion[] AlwaysMatchingRegions = [ERegion.Global, ERegion.Unknown];

  public static BsonDocument BuildConditions(GamesFilter filter)
  {
    var conditions = new BsonDocument();

    if (filter.Vendor.HasValue)
      conditions.Add(GameOffer.VendorElement, filter.Vendor.Value.ToString());
    if (filter.ActivationPlatforms.Count > 0)
      conditions.Add(GameOffer.ActivationPlatformElement, In(filter.ActivationPlatforms));
    if (filter.Devices.Count > 0)
      conditions.Add(GameOffer.DevicesElement, In(filter.Devices));
    if (filter.Regions.Count > 0)
      conditions.Add(GameOffer.ActivationRegionElement, In(filter.Regions.Concat(AlwaysMatchingRegions)));

    return conditions;
  }

  private static BsonDocument In<TEnum>(IEnumerable<TEnum> values) where TEnum : struct, Enum
  {
    return new BsonDocument("$in", new BsonArray(values.Distinct().Select(value => value.ToString())));
  }
}
