using System.Text.Json;
using GamesFinder.Orchestrator.Ingestor.Steam;

namespace GamesFinder.Orchestrator.Tests.Ingestor;

public class SteamStoreItemJsonTests
{
  // Trimmed IStoreBrowseService/GetItems item: snake-case names, prices as strings.
  private const string StoreItemJson = """
    {
      "item_type": 0, "id": 1091500, "success": 1, "visible": true, "name": "Cyberpunk 2077",
      "store_url_path": "app/1091500/Cyberpunk_2077", "appid": 1091500, "type": 0, "is_free": false,
      "tagids": [4115, 1695],
      "tags": [{ "tagid": 4115, "weight": 872 }],
      "reviews": { "summary_filtered": { "review_count": 917434, "percent_positive": 87, "review_score": 8 } },
      "basic_info": { "short_description": "Open-world RPG." },
      "assets": { "asset_url_format": "steam/apps/1091500/${FILENAME}?t=1794474878", "header": "header.jpg" },
      "release": { "steam_release_date": 1607558400, "is_coming_soon": true },
      "platforms": { "windows": true, "mac": true, "steamos_linux": false },
      "best_purchase_option": { "packageid": 367653, "final_price_in_cents": "1799", "original_price_in_cents": "5999", "discount_pct": 70 },
      "purchase_options": [{ "packageid": 367653, "final_price_in_cents": "1799" }]
    }
    """;

  [Fact]
  public void Deserialize_ReadsStoreBrowseItem()
  {
    var item = JsonSerializer.Deserialize<SteamStoreItem>(StoreItemJson, SteamStoreItem.JsonOptions)!;

    Assert.Equal(1091500u, item.AppId);
    Assert.Equal(1, item.Success);
    Assert.Equal("Cyberpunk 2077", item.Name);
    Assert.Equal("app/1091500/Cyberpunk_2077", item.StoreUrlPath);
    Assert.Equal([4115u, 1695u], item.TagIds);
    Assert.Equal(4115u, Assert.Single(item.Tags).TagId);
    Assert.Equal(917434, item.Reviews!.SummaryFiltered!.ReviewCount);
    Assert.Equal("Open-world RPG.", item.BasicInfo!.ShortDescription);
    Assert.Equal("header.jpg", item.Assets!.Header);
    Assert.True(item.Release!.IsComingSoon);
    Assert.True(item.Platforms!.Mac);
    Assert.Equal(1799, item.BestPurchaseOption!.FinalPriceInCents);
    Assert.Equal(5999, item.BestPurchaseOption.OriginalPriceInCents);
    Assert.Equal(367653u, Assert.Single(item.PurchaseOptions).PackageId);
  }
}
