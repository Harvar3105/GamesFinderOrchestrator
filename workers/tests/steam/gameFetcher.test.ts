import { describe, expect, it } from "vitest";
import { getSteamDevices, getSteamPrices } from "../../src/steam/gameFetcher.js";
import { eCurrency } from "../../src/utils/types/enums/eCurrency.js";
import { eDevice } from "../../src/utils/types/enums/eDevice.js";

const OBSERVED_AT = "2026-12-01T12:00:00.000Z";

describe("getSteamPrices", () => {
  const priceOverview = { currency: "EUR", initial: 5999, final: 2999 };

  it("converts the final and the initial price from cents", () => {
    expect(getSteamPrices(priceOverview, "final", OBSERVED_AT))
      .toEqual([{ currency: eCurrency.EUR, amount: 29.99, updatedAt: OBSERVED_AT }]);
    expect(getSteamPrices(priceOverview, "initial", OBSERVED_AT))
      .toEqual([{ currency: eCurrency.EUR, amount: 59.99, updatedAt: OBSERVED_AT }]);
  });

  it("returns no prices for free or unreleased games without a price overview", () => {
    expect(getSteamPrices(undefined, "final", OBSERVED_AT)).toEqual([]);
  });

  it("returns no prices for an unsupported currency", () => {
    expect(getSteamPrices({ ...priceOverview, currency: "GBP" }, "final", OBSERVED_AT)).toEqual([]);
  });

  it("returns no prices when the amount is missing", () => {
    expect(getSteamPrices({ currency: "USD" }, "final", OBSERVED_AT)).toEqual([]);
  });
});

describe("getSteamDevices", () => {
  it("maps the supported operating systems to devices", () => {
    expect(getSteamDevices({ windows: true, mac: true, linux: false })).toEqual([eDevice.PC, eDevice.Mac]);
    expect(getSteamDevices({ windows: true, mac: true, linux: true })).toEqual([eDevice.PC, eDevice.Mac, eDevice.Linux]);
  });

  it("returns no devices when the platforms are missing", () => {
    expect(getSteamDevices(undefined)).toEqual([]);
  });
});
