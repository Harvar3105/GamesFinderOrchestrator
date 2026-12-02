export type InstantGamingPlatformLink = {
  slug: string;
  href: string;
};

export type InstantGamingPageOptions = {
  title?: string | null;
  price?: string | null;
  noStock?: boolean;
  canonicalUrl?: string | null;
  steamMediaIds?: number[];
  platform?: InstantGamingPlatformLink | null;
  // "global" — compatible with all countries, "restricted" — with a list of countries, null — no region modal.
  regionCompatibility?: "global" | "restricted" | null;
};

/** Builds a minimal InstantGaming product page with the elements the scraper reads (markup as on real pages). */
export function buildInstantGamingPage({
  title = "Cyberpunk 2077 - PC (Steam)",
  price = "19.99€",
  noStock = false,
  canonicalUrl = "https://www.instant-gaming.com/en/7741-buy-cyberpunk-2077-pc-game-steam/",
  steamMediaIds = [1091500],
  platform = { slug: "steam", href: "https://www.instant-gaming.com/en/pc/steam/" },
  regionCompatibility = "global",
}: InstantGamingPageOptions = {}): string {
  const canonical = canonicalUrl ? `<link rel="canonical" href="${canonicalUrl}">` : "";
  const titleElement = title !== null ? `<h1 class="game-title">${title}</h1>` : "";
  const priceElement = price !== null ? `<div class="total">${price}</div>` : "";
  const noStockElement = noStock ? `<div class="noStock">Out of stock</div>` : "";
  const platformElement = platform
    ? `<a class="platform-container ${platform.slug}" href="${platform.href}"><span>${platform.slug}</span></a>`
    : "";
  const regionModal = regionCompatibility === null
    ? ""
    : `<div class="popin countries-availability-modal" id="product-about-modal">
        <h2 class="title">Region compatibility</h2>
        ${regionCompatibility === "global"
          ? `<span class="readable">This product is compatible with all countries in the world.</span>`
          : `<div class="countries-list"><span>List of countries where this game is compatible:</span></div>`}
      </div>`;
  const media = steamMediaIds
    .map(id => `<video src="https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/${id}/extras/trailer.webm"></video>`)
    .join("\n");

  return `<!DOCTYPE html>
<html>
  <head>
    <title>InstantGaming</title>
    ${canonical}
  </head>
  <body>
    ${titleElement}
    <div class="subinfos">${platformElement}</div>
    <div class="amount">${priceElement}${noStockElement}</div>
    <div class="media">${media}</div>
    ${regionModal}
  </body>
</html>`;
}
