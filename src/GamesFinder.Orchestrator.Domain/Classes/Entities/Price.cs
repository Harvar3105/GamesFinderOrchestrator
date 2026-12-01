using GamesFinder.Orchestrator.Domain.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GamesFinder.Orchestrator.Domain.Classes.Entities;

// A price in one currency. Entities keep at most one price per currency.
// TODO: Prices of one currency may differ between storefront regions (e.g. Steam USD in the US and in Latin America);
// add a storefront region to the price when such regions are scraped.
public class Price
{
  public const string CurrencyElement = "currency";
  public const string AmountElement = "amount";

  [BsonElement(CurrencyElement)]
  public ECurrency Currency { get; set; }
  [BsonElement(AmountElement)]
  [BsonRepresentation(BsonType.Decimal128)]
  public decimal Amount { get; set; }
  // Time of the scrape that observed the price; set by the worker.
  [BsonElement("updated_at")]
  public DateTime UpdatedAt { get; set; }

  // Incoming prices replace stored prices of the same currency; prices in other currencies are kept.
  public static List<Price> MergeByCurrency(IEnumerable<Price> stored, IEnumerable<Price> incoming)
  {
    var incomingByCurrency = incoming
      .GroupBy(price => price.Currency)
      .ToDictionary(group => group.Key, group => group.Last());

    return stored
      .Where(price => !incomingByCurrency.ContainsKey(price.Currency))
      .Concat(incomingByCurrency.Values)
      .OrderBy(price => price.Currency)
      .ToList();
  }
}
