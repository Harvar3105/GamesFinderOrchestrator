using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities;

// A snapshot of an offer price, stored only when the price or the offer availability changes.
public class GameOfferPriceRecord : Entity
{
  public const string OfferIdElement = "offer_id";
  public const string CurrencyElement = "currency";
  public const string ObservedAtElement = "observed_at";

  [BsonElement(OfferIdElement)]
  [BsonRepresentation(BsonType.String)]
  public Guid OfferId { get; set; }
  [BsonElement(CurrencyElement)]
  public ECurrency Currency { get; set; }
  [BsonElement("amount")]
  [BsonRepresentation(BsonType.Decimal128)]
  public decimal Amount { get; set; }
  [BsonElement("available")]
  public bool Available { get; set; }
  [BsonElement(ObservedAtElement)]
  public DateTime ObservedAt { get; set; }

  public GameOfferPriceRecord() { }

  public GameOfferPriceRecord(Guid offerId, Price price, bool available)
  {
    OfferId = offerId;
    Currency = price.Currency;
    Amount = price.Amount;
    Available = available;
    ObservedAt = price.UpdatedAt;
  }
}
