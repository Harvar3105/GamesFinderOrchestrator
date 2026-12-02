using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.Domain.Contracts;

// Offer conditions (vendor, platforms, devices, regions) apply to the same offers that give the price,
// so a game matches only through an offer that satisfies all of them. An empty list does not filter.
public sealed record GamesFilter
{
  public decimal? Min { get; init; } = null;
  public decimal? Max { get; init; } = null;
  public EVendor? Vendor { get; init; } = null;
  public ESort Sort { get; init; } = ESort.newestUpdated;
  public ICollection<string> Tags { get; init; } = [];
  public ICollection<string> Genres { get; init; } = [];
  // The offer is activated on one of these platforms.
  public ICollection<EActivationPlatform> ActivationPlatforms { get; init; } = [];
  // The offer runs on at least one of these devices.
  public ICollection<EDevice> Devices { get; init; } = [];
  // The offer is activated in one of these regions. Global offers work everywhere and Unknown offers are not hidden
  // because their region could not be read, so both always match.
  public ICollection<ERegion> Regions { get; init; } = [];

  public bool HasOfferConditions =>
    Vendor.HasValue || ActivationPlatforms.Count > 0 || Devices.Count > 0 || Regions.Count > 0;

  public bool FiltersByOffers => Min.HasValue || Max.HasValue || HasOfferConditions;
}
