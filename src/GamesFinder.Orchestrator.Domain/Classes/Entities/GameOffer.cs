using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
namespace GamesFinder.Orchestrator.Domain.Classes.Entities;

// A single vendor's offer. Its identity is (Vendor, VendorsGameId): a game can have several offers of one vendor,
// e.g. keys for different regions or platforms.
public class GameOffer : Entity
{
  public const string GameIdElement = "game_id";
  public const string VendorElement = "vendor";
  public const string VendorsGameIdElement = "vendors_game_id";
  public const string PricesElement = "prices";
  public const string ActivationPlatformElement = "activation_platform";
  public const string DevicesElement = "devices";
  public const string ActivationRegionElement = "activation_region";

  [BsonElement(GameIdElement)]
  [BsonRepresentation(BsonType.String)]
  public Guid GameId { get; set; }
  [BsonElement(VendorsGameIdElement)]
  public string VendorsGameId { get; set; } = string.Empty;
  [BsonElement(VendorElement)]
  public EVendor Vendor { get; set; }
  [BsonElement("vendors_url")]
  public string VendorsUrl { get; set; } = string.Empty;
  [BsonElement("available")]
  public bool Available { get; set; }
  // Current prices, one per currency. Their changes are stored in the price history.
  [BsonElement(PricesElement)]
  public List<Price> Prices { get; set; } = [];
  [BsonElement(ActivationPlatformElement)]
  public EActivationPlatform ActivationPlatform { get; set; } = EActivationPlatform.Unknown;
  // Empty when the devices are unknown.
  [BsonElement(DevicesElement)]
  public List<EDevice> Devices { get; set; } = [];
  [BsonElement(ActivationRegionElement)]
  public ERegion ActivationRegion { get; set; } = ERegion.Unknown;
  [BsonElement("offer_name")]
  public string OfferName { get; set; } = string.Empty;

  public Price? GetPrice(ECurrency currency) => Prices.FirstOrDefault(price => price.Currency == currency);

  public override string ToString()
  {
    var prices = string.Join(", ", Prices.Select(price => $"{price.Amount} {price.Currency}"));
    return "🫴:\n" + base.ToString() + $"GameID: {GameId}, Vendor: {Vendor}, VendorsGameId: {VendorsGameId},\nVendorsUrl: {VendorsUrl}, Available: {Available}, Prices: [{prices}],\nPlatform: {ActivationPlatform}, Devices: [{string.Join(", ", Devices)}], Region: {ActivationRegion}, Offer Name: {OfferName}\n";
  }
}
