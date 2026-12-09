import { describe, expect, it, vi } from "vitest";
import {
  findNoStockElementIG,
  findPriceElementIG,
  getActivationPlatformIG,
  getActivationRegionIG,
  getCanonicalIGurl,
  getDevicesIG,
  getFirstSteamIdFromMediaSourceIG,
  getSteamIdsFromMediaSourcesIG,
  getVendorsGameNameIG,
  splitIntoBatches,
} from "../../src/utils/instantGaminghHelpers.js";
import { JSDOM } from "jsdom";
import { eCurrency } from "../../src/utils/types/enums/eCurrency.js";
import { eActivationPlatform } from "../../src/utils/types/enums/eActivationPlatform.js";
import { eDevice } from "../../src/utils/types/enums/eDevice.js";
import { eRegion } from "../../src/utils/types/enums/eRegion.js";
import logger from "../../src/utils/logger.js";
import { buildInstantGamingPage, InstantGamingPageOptions } from "../fixtures/instantGamingHtml.js";

const pageDocument = (options: InstantGamingPageOptions = {}) => new JSDOM(buildInstantGamingPage(options)).window.document;

describe("getVendorsGameNameIG", () => {
  it("returns the product title", () => {
    expect(getVendorsGameNameIG(pageDocument({ title: "Elden Ring - PC - Steam" }))).toBe("Elden Ring - PC - Steam");
  });

  it("returns null when there is no title", () => {
    expect(getVendorsGameNameIG(pageDocument({ title: null }))).toBeNull();
  });

  it("decodes HTML entities in the title", () => {
    expect(getVendorsGameNameIG(pageDocument({ title: "Ratchet &amp; Clank - PC" }))).toBe("Ratchet & Clank - PC");
  });
});

describe("splitIntoBatches", () => {
  it("splits an array into batches and keeps the remainder in the last batch", () => {
    expect(splitIntoBatches([1, 2, 3, 4, 5], 2)).toEqual([[1, 2], [3, 4], [5]]);
  });

  it("returns a single batch when the batch size exceeds the array length", () => {
    expect(splitIntoBatches([1, 2], 10)).toEqual([[1, 2]]);
  });

  it("returns no batches for an empty array", () => {
    expect(splitIntoBatches([], 3)).toEqual([]);
  });
});

describe("getSteamIdsFromMediaSourcesIG", () => {
  it("extracts every Steam app id from media URLs", () => {
    const html = buildInstantGamingPage({ steamMediaIds: [1091500, 2050650] });
    expect(getSteamIdsFromMediaSourcesIG(html)).toEqual([1091500, 2050650]);
  });

  it("returns an empty array when there are no Steam media URLs", () => {
    const html = buildInstantGamingPage({ steamMediaIds: [] });
    expect(getSteamIdsFromMediaSourcesIG(html)).toEqual([]);
  });
});

describe("getFirstSteamIdFromMediaSourceIG", () => {
  it("returns the first Steam app id", () => {
    const html = buildInstantGamingPage({ steamMediaIds: [1091500, 2050650] });
    expect(getFirstSteamIdFromMediaSourceIG(html)).toBe(1091500);
  });

  it("returns null when there are no Steam media URLs", () => {
    const html = buildInstantGamingPage({ steamMediaIds: [] });
    expect(getFirstSteamIdFromMediaSourceIG(html)).toBeNull();
  });

  it("ignores Steam URLs that are not media extras", () => {
    expect(getFirstSteamIdFromMediaSourceIG(`<a href="https://store.steampowered.com/app/570/">Dota</a>`)).toBeNull();
  });
});

describe("findNoStockElementIG", () => {
  it("finds the out-of-stock marker", () => {
    expect(findNoStockElementIG(pageDocument({ noStock: true }))).not.toBeNull();
  });

  it("returns null when the product is in stock", () => {
    expect(findNoStockElementIG(pageDocument({ noStock: false }))).toBeNull();
  });

  it("returns null for a missing root", () => {
    expect(findNoStockElementIG(null)).toBeNull();
    expect(findNoStockElementIG(undefined)).toBeNull();
  });
});

describe("findPriceElementIG", () => {
  it("parses a euro price", () => {
    expect(findPriceElementIG(pageDocument({ price: "19.99€" }))).toEqual({ currency: eCurrency.EUR, price: 19.99 });
  });

  it("parses a dollar price", () => {
    expect(findPriceElementIG(pageDocument({ price: "$5.49" }))).toEqual({ currency: eCurrency.USD, price: 5.49 });
  });

  it("parses an integer price", () => {
    expect(findPriceElementIG(pageDocument({ price: "40 €" }))).toEqual({ currency: eCurrency.EUR, price: 40 });
  });

  it("returns null when the currency symbol is unknown", () => {
    expect(findPriceElementIG(pageDocument({ price: "19.99 zł" }))).toBeNull();
  });

  it("returns null when there is no price element", () => {
    expect(findPriceElementIG(pageDocument({ price: null }))).toBeNull();
  });

  it("returns null when the price element has no number", () => {
    expect(findPriceElementIG(pageDocument({ price: "€" }))).toBeNull();
  });

  // FIXME: a zero price is treated as "no price" because of the falsy check in findPriceElementIG.
  it("returns null for a zero price (current behavior)", () => {
    expect(findPriceElementIG(pageDocument({ price: "0.00€" }))).toBeNull();
  });

  it("returns null for a missing root", () => {
    expect(findPriceElementIG(null)).toBeNull();
  });
});

describe("getCanonicalIGurl", () => {
  it("returns the canonical link", () => {
    const url = "https://www.instant-gaming.com/en/7741-buy-cyberpunk-2077-pc-steam/";
    expect(getCanonicalIGurl(pageDocument({ canonicalUrl: url }))).toBe(url);
  });

  it("returns null when there is no canonical link", () => {
    expect(getCanonicalIGurl(pageDocument({ canonicalUrl: null }))).toBeNull();
  });

  it("returns null for a missing root", () => {
    expect(getCanonicalIGurl(undefined)).toBeNull();
  });
});

const XBOX_PLATFORM = { slug: "microsoft-store", href: "https://www.instant-gaming.com/en/xbox/" };
const UBISOFT_PLATFORM = { slug: "ubisoft-connect", href: "https://www.instant-gaming.com/en/pc/ubisoft-connect/" };

describe("getActivationPlatformIG", () => {
  it("maps the platform link class to the activation platform", () => {
    expect(getActivationPlatformIG(pageDocument())).toBe(eActivationPlatform.Steam);
    expect(getActivationPlatformIG(pageDocument({ platform: UBISOFT_PLATFORM }))).toBe(eActivationPlatform.UbisoftConnect);
    expect(getActivationPlatformIG(pageDocument({ platform: XBOX_PLATFORM }))).toBe(eActivationPlatform.MicrosoftStore);
  });

  it("returns Unknown when the page has no platform link", () => {
    expect(getActivationPlatformIG(pageDocument({ platform: null }))).toBe(eActivationPlatform.Unknown);
  });

  it("returns Other and logs an unrecognized platform", () => {
    const platform = { slug: "new-launcher", href: "https://www.instant-gaming.com/en/pc/new-launcher/" };

    expect(getActivationPlatformIG(pageDocument({ platform }))).toBe(eActivationPlatform.Other);
    expect(vi.mocked(logger.warn)).toHaveBeenCalledWith(expect.stringContaining("new-launcher"));
  });
});

describe("getDevicesIG", () => {
  const devices = (title: string | null, platform: { slug: string; href: string } | null = XBOX_PLATFORM) =>
    getDevicesIG(pageDocument({ title, platform }));

  it("takes the device from the title and the platform link category", () => {
    expect(devices("Watch Dogs 2 - PC (Ubisoft Connect)", UBISOFT_PLATFORM)).toEqual([eDevice.PC]);
  });

  it("splits Xbox products by console generation", () => {
    expect(devices("Battlefield 2042 - XBOX One & XBOX Series X|S"))
      .toEqual([eDevice.XboxOne, eDevice.XboxSeriesX, eDevice.XboxSeriesS]);
    expect(devices("Forza Horizon 5 - Xbox Series X/S")).toEqual([eDevice.XboxSeriesX, eDevice.XboxSeriesS]);
    expect(devices("Starfield - Xbox Series X")).toEqual([eDevice.XboxSeriesX]);
    expect(devices("Upcycle Tycoon - Xbox One")).toEqual([eDevice.XboxOne]);
  });

  it("splits PlayStation products by console generation", () => {
    const playStation = { slug: "playstation-network", href: "https://www.instant-gaming.com/en/playstation/" };

    expect(devices("Elden Ring - PS5", playStation)).toEqual([eDevice.PlayStation5]);
    expect(devices("Horizon Zero Dawn - PS4 & PS5", playStation)).toEqual([eDevice.PlayStation4, eDevice.PlayStation5]);
    expect(devices("Ghost of Tsushima - PlayStation 4", playStation)).toEqual([eDevice.PlayStation4]);
    expect(devices("Marvel's Spider-Man 2 - Playstation5 (PSN)", playStation)).toEqual([eDevice.PlayStation5]);
    expect(devices("Marvel's Spider-Man 2 - PlayStation®5", playStation)).toEqual([eDevice.PlayStation5]);
    expect(devices("Marvel's Spider-Man 2 – PS5", playStation)).toEqual([eDevice.PlayStation5]);
  });

  it("does not treat Switch 2 products as Switch products", () => {
    const nintendo = { slug: "nintendo-eshop", href: "https://www.instant-gaming.com/en/nintendo/" };

    expect(devices("Mario Kart 8 Deluxe - Nintendo Switch", nintendo)).toEqual([eDevice.NintendoSwitch]);
    expect(devices("Mario Kart World - Nintendo Switch 2", nintendo)).toEqual([]);
  });

  it("combines devices of multi-platform products", () => {
    expect(devices("Game Pass - Xbox One / PC")).toEqual([eDevice.PC, eDevice.XboxOne]);
  });

  it("ignores the game name, so names containing a device word do not count", () => {
    expect(devices("PC Building Simulator - Xbox One")).toEqual([eDevice.XboxOne]);
  });

  it("gives no console device when neither the title nor the link names the generation", () => {
    expect(devices("XBOX Game Pass Essential 12 Month (Microsoft Store)")).toEqual([]);
  });

  it("returns no devices when neither the title nor the platform link names one", () => {
    expect(devices(null, null)).toEqual([]);
  });
});

describe("getActivationRegionIG", () => {
  const region = (canonicalUrl: string, options: InstantGamingPageOptions = {}) =>
    getActivationRegionIG(pageDocument({ canonicalUrl, ...options }), canonicalUrl);

  it("returns Global when the product is compatible with all countries", () => {
    expect(region("https://www.instant-gaming.com/en/7741-buy-monster-truck-championship-patriot-pack-pc-game-steam/"))
      .toBe(eRegion.Global);
  });

  it("takes the region of a restricted product from the URL suffix after the platform", () => {
    expect(region("https://www.instant-gaming.com/en/7044-buy-monster-truck-championship-pc-game-steam-europe/", { regionCompatibility: "restricted" }))
      .toBe(eRegion.Europe);
    expect(region("https://www.instant-gaming.com/en/1365-buy-watch-dogs-2-pc-game-ubisoft-connect-europe/", {
      regionCompatibility: "restricted",
      platform: UBISOFT_PLATFORM,
    })).toBe(eRegion.Europe);
  });

  it("returns Other for combined regions", () => {
    expect(region("https://www.instant-gaming.com/en/3285-buy-kartkraft-pc-game-steam-europe-and-us-and-canada/", { regionCompatibility: "restricted" }))
      .toBe(eRegion.Other);
  });

  it("returns Unknown for a restricted product without a region in the URL", () => {
    expect(region("https://www.instant-gaming.com/en/7741-buy-cyberpunk-2077-pc-game-steam/", { regionCompatibility: "restricted" }))
      .toBe(eRegion.Unknown);
    expect(region("https://www.instant-gaming.com/7741-/?currency=EUR", { regionCompatibility: "restricted" }))
      .toBe(eRegion.Unknown);
  });

  it("returns Unknown when the page has no region modal", () => {
    expect(region("https://www.instant-gaming.com/en/7741-buy-cyberpunk-2077-pc-game-steam/", { regionCompatibility: null }))
      .toBe(eRegion.Unknown);
  });
});
