import { beforeEach, describe, expect, it, vi } from "vitest";
import { validate as isUuid, version as uuidVersion } from "uuid";
import { fetchInstantGamingOffer } from "../../src/instantGaming/instantGamingFetcher.js";
import { fetchHTML, HttpStatusError, WrongDataError } from "../../src/utils/fetch.js";
import getSteamAndGameIdsFromHtml from "../../src/utils/getSteamIdFromHtml.js";
import { eCurrency } from "../../src/utils/types/enums/eCurrency.js";
import { eVendor } from "../../src/utils/types/enums/eVendor.js";
import { eActivationPlatform } from "../../src/utils/types/enums/eActivationPlatform.js";
import { eDevice } from "../../src/utils/types/enums/eDevice.js";
import { eRegion } from "../../src/utils/types/enums/eRegion.js";
import { isGameOffer } from "../../src/utils/types/entities/gameOffer.js";
import { buildInstantGamingPage } from "../fixtures/instantGamingHtml.js";

vi.mock("../../src/utils/fetch.js", async importOriginal => ({
  ...(await importOriginal<typeof import("../../src/utils/fetch.js")>()),
  fetchHTML: vi.fn(),
}));

vi.mock("../../src/utils/getSteamIdFromHtml.js", async importOriginal => ({
  ...(await importOriginal<typeof import("../../src/utils/getSteamIdFromHtml.js")>()),
  default: vi.fn(),
}));

const fetchHTMLMock = vi.mocked(fetchHTML);
const getSteamAndGameIdsMock = vi.mocked(getSteamAndGameIdsFromHtml);

const VENDOR_ID = 7741;
const GAME_ID = "5f0c5f4e-3c1a-4d8e-9a59-2f6a8a0c1b11";
const CANONICAL_URL = "https://www.instant-gaming.com/en/7741-buy-cyberpunk-2077-pc-game-steam/";

describe("fetchInstantGamingOffer", () => {
  beforeEach(() => {
    fetchHTMLMock.mockReset().mockResolvedValue(buildInstantGamingPage({ canonicalUrl: CANONICAL_URL }));
    getSteamAndGameIdsMock.mockReset().mockResolvedValue({ steamId: 1091500, gameId: GAME_ID });
  });

  describe("request", () => {
    it("requests the product page in the given currency through the proxy", async () => {
      await fetchInstantGamingOffer(VENDOR_ID, eCurrency.USD, "http://proxy.test:8080");

      expect(fetchHTMLMock).toHaveBeenCalledWith("https://www.instant-gaming.com/7741-/?currency=USD", "http://proxy.test:8080");
    });

    it("defaults to EUR when no currency is given", async () => {
      await fetchInstantGamingOffer(VENDOR_ID);

      expect(fetchHTMLMock).toHaveBeenCalledWith("https://www.instant-gaming.com/7741-/?currency=EUR", undefined);
    });

    it("propagates HTTP errors from the page fetch", async () => {
      fetchHTMLMock.mockRejectedValue(new HttpStatusError(429, "Too many requests"));

      await expect(fetchInstantGamingOffer(VENDOR_ID)).rejects.toMatchObject({ name: "HttpStatusError", status: 429 });
      expect(getSteamAndGameIdsMock).not.toHaveBeenCalled();
    });
  });

  describe("validation", () => {
    it("accepts console-only products", async () => {
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({
        title: "Forza Horizon 5 - Xbox Series X|S",
        platform: { slug: "microsoft-store", href: "https://www.instant-gaming.com/en/xbox/" },
      }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(offer.devices).toEqual([eDevice.XboxSeriesX, eDevice.XboxSeriesS]);
      expect(offer.activationPlatform).toBe(eActivationPlatform.MicrosoftStore);
      expect(getSteamAndGameIdsMock).toHaveBeenCalled();
    });

    it("accepts products whose devices are not named", async () => {
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({
        title: "Minecraft - Nintendo",
        platform: { slug: "nintendo-eshop", href: "https://www.instant-gaming.com/en/nintendo/" },
      }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(offer.devices).toEqual([]);
    });

    it("looks the game up with the raw page and the title read from it", async () => {
      const page = buildInstantGamingPage({ title: "Elden Ring - PC - Steam" });
      fetchHTMLMock.mockResolvedValue(page);

      await fetchInstantGamingOffer(VENDOR_ID);

      expect(getSteamAndGameIdsMock).toHaveBeenCalledWith(page, "Elden Ring - PC - Steam");
    });

    it("rejects offers that cannot be linked to a game", async () => {
      getSteamAndGameIdsMock.mockResolvedValue(null);

      await expect(fetchInstantGamingOffer(VENDOR_ID)).rejects.toBeInstanceOf(WrongDataError);
    });

    it("rejects offers whose Steam id is unknown to the backend", async () => {
      getSteamAndGameIdsMock.mockResolvedValue({ steamId: 1091500, gameId: null as unknown as string });

      await expect(fetchInstantGamingOffer(VENDOR_ID)).rejects.toBeInstanceOf(WrongDataError);
    });
  });

  describe("offer fields", () => {
    it("builds a complete game offer from the page", async () => {
      const offer = await fetchInstantGamingOffer(VENDOR_ID, eCurrency.EUR);

      expect(isGameOffer(offer)).toBe(true);
      expect(offer).toMatchObject({
        gameId: GAME_ID,
        vendorsGameId: "7741",
        vendor: eVendor.InstatnGaming,
        vendorsUrl: CANONICAL_URL,
        available: true,
        prices: [{ currency: eCurrency.EUR, amount: 19.99 }],
        activationPlatform: eActivationPlatform.Steam,
        devices: [eDevice.PC],
        activationRegion: eRegion.Global,
        offerName: "Cyberpunk 2077 - PC (Steam)",
      });
      expect(Number.isNaN(Date.parse(offer.createdAt))).toBe(false);
      expect(Number.isNaN(Date.parse(offer.updatedAt))).toBe(false);
    });

    // The backend keeps the id of a stored offer with the same vendor id.
    it("generates a uuid v4 offer id", async () => {
      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(isUuid(offer.id) && uuidVersion(offer.id)).toBe(4);
    });

    it("stamps the price with the scrape time in ISO format", async () => {
      const before = Date.now();
      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(offer.prices[0].updatedAt).toBe(new Date(offer.prices[0].updatedAt).toISOString());
      expect(Date.parse(offer.prices[0].updatedAt)).toBeGreaterThanOrEqual(before);
    });

    it("marks out-of-stock offers as unavailable", async () => {
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({ noStock: true }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(offer.available).toBe(false);
    });

    it("stores no prices when the price cannot be parsed", async () => {
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({ price: null }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(offer.prices).toEqual([]);
      expect(isGameOffer(offer)).toBe(true);
    });

    it("takes the currency from the price symbol, not from the request", async () => {
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({ price: "$21.49" }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID, eCurrency.EUR);

      expect(offer.prices).toMatchObject([{ amount: 21.49, currency: eCurrency.USD }]);
    });

    it("takes the region of a restricted product from the canonical URL", async () => {
      const canonicalUrl = "https://www.instant-gaming.com/en/7044-buy-monster-truck-championship-pc-game-steam-europe/";
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({ canonicalUrl, regionCompatibility: "restricted" }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID);

      expect(offer.activationRegion).toBe(eRegion.Europe);
    });

    it("uses the request URL when the page has no canonical link", async () => {
      fetchHTMLMock.mockResolvedValue(buildInstantGamingPage({ canonicalUrl: null }));

      const offer = await fetchInstantGamingOffer(VENDOR_ID, eCurrency.USD);

      expect(offer.vendorsUrl).toBe("https://www.instant-gaming.com/7741-/?currency=USD");
    });
  });
});
