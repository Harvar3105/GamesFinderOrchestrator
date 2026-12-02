using System.ComponentModel.DataAnnotations;
using GamesFinder.Orchestrator.Domain.Enums;

namespace GamesFinder.Orchestrator.API.Controllers.Contracts.GameOffers;

// Identifies an offer by its identity: the vendor and the id of the offer in the vendor's system.
// A game id does not identify an offer: a game can have several offers of one vendor (regions, platforms).
// Nullable so that a missing parameter fails validation instead of binding to the first enum value.
public sealed record GameOfferLookupRequest
{
  // Id of the offer in the vendor's system (Steam app id, InstantGaming product id), compared case-insensitively.
  [Required(AllowEmptyStrings = false)]
  public string? VendorId { get; init; }

  [Required]
  public EVendor? Vendor { get; init; }
}
