import { v4 } from "uuid";
import { fetchHTML, parseHtmlToDocument, WrongDataError } from "../utils/fetch.js";
import { GameOffer } from "../utils/types/entities/gameOffer.js";
import { eCurrency } from "../utils/types/enums/eCurrency.js";
import { eDevice } from "../utils/types/enums/eDevice.js";
import { eVendor } from "../utils/types/enums/eVendor.js";
import {
  findNoStockElementIG,
  findPriceElementIG,
  getActivationPlatformIG,
  getActivationRegionIG,
  getCanonicalIGurl,
  getDevicesIG,
} from "../utils/instantGaminghHelpers.js";
import logger from "../utils/logger.js";
import getSteamAndGameIdsFromHtml, { getVendorsGameNameFromHtml } from "../utils/getSteamIdFromHtml.js";

// vendorId is the id of the offer (product) in the InstantGaming system.
export async function fetchInstantGamingOffer(vendorId: number, currency?: eCurrency, proxy?: string): Promise<GameOffer> {
  const url = `https://www.instant-gaming.com/${encodeURIComponent(vendorId)}-/?currency=${encodeURIComponent(currency?.toString().toUpperCase() || 'EUR')}`;
  const data = await fetchHTML(url, proxy);
  const observedAt = new Date().toISOString();
  const doc = parseHtmlToDocument(data);

  // TODO: Accept offers for other devices once games are not Steam-centric.
  const devices = getDevicesIG(doc);
  if (!devices.includes(eDevice.PC)) {
    logger.info(`⛔ Skipping offer ${url} because it is not a PC game`);
    throw new WrongDataError("Wrong platform recieved.");
  }
  
  const steamAndGameIds = await getSteamAndGameIdsFromHtml(data);
  if (!steamAndGameIds || !steamAndGameIds.gameId) {
    logger.error(`❌Could not extract gameId from HTML of ${url}`);
    throw new WrongDataError("Could not get gameId from html and backend.");
  }

  const priceElement = findPriceElementIG(doc);
  const canonicalUrl = getCanonicalIGurl(doc) ?? url;

  // The backend keeps the id of a stored offer with the same vendor id, so a new id is enough here.
  return {
    id: v4(),
    createdAt: new Date().toUTCString(),
    updatedAt: new Date().toUTCString(),
    gameId: steamAndGameIds.gameId,
    vendorsGameId: vendorId.toString(),
    vendor: eVendor.InstatnGaming,
    vendorsUrl: canonicalUrl,
    available: findNoStockElementIG(doc) ? false : true,
    prices: priceElement ? [{ currency: priceElement.currency, amount: priceElement.price, updatedAt: observedAt }] : [],
    activationPlatform: getActivationPlatformIG(doc),
    devices: devices,
    activationRegion: getActivationRegionIG(doc, canonicalUrl),
    offerName: getVendorsGameNameFromHtml(data) ?? `UNKNOWN NAME - ${vendorId}`
  };
}
