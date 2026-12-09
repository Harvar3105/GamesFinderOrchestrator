import { v4 } from "uuid";
import { fetchHTML, readHtmlDocument, WrongDataError } from "../utils/fetch.js";
import { GameOffer } from "../utils/types/entities/gameOffer.js";
import { eActivationPlatform } from "../utils/types/enums/eActivationPlatform.js";
import { eCurrency } from "../utils/types/enums/eCurrency.js";
import { eDevice } from "../utils/types/enums/eDevice.js";
import { eRegion } from "../utils/types/enums/eRegion.js";
import { eVendor } from "../utils/types/enums/eVendor.js";
import {
  findNoStockElementIG,
  findPriceElementIG,
  getActivationPlatformIG,
  getActivationRegionIG,
  getCanonicalIGurl,
  getDevicesIG,
  getVendorsGameNameIG,
} from "../utils/instantGaminghHelpers.js";
import logger from "../utils/logger.js";
import getSteamAndGameIdsFromHtml from "../utils/getSteamIdFromHtml.js";

type InstantGamingPage = {
  title: string | null;
  devices: eDevice[];
  price: { currency: eCurrency; price: number } | null;
  available: boolean;
  url: string;
  activationPlatform: eActivationPlatform;
  activationRegion: eRegion;
};

// Everything the offer needs is read in one pass over one DOM, which is closed before the backend is called.
function readInstantGamingPage(html: string, requestUrl: string): InstantGamingPage {
  return readHtmlDocument(html, doc => {
    const url = getCanonicalIGurl(doc) ?? requestUrl;
    return {
      title: getVendorsGameNameIG(doc),
      devices: getDevicesIG(doc),
      price: findPriceElementIG(doc),
      available: !findNoStockElementIG(doc),
      url,
      activationPlatform: getActivationPlatformIG(doc),
      activationRegion: getActivationRegionIG(doc, url),
    };
  });
}

// vendorId is the id of the offer (product) in the InstantGaming system.
export async function fetchInstantGamingOffer(vendorId: number, currency?: eCurrency, proxy?: string): Promise<GameOffer> {
  const url = `https://www.instant-gaming.com/${encodeURIComponent(vendorId)}-/?currency=${encodeURIComponent(currency?.toString().toUpperCase() || 'EUR')}`;
  const html = await fetchHTML(url, proxy);
  const observedAt = new Date().toISOString();
  const page = readInstantGamingPage(html, url);

  // TODO: Accept offers for other devices once games are not Steam-centric.
  if (!page.devices.includes(eDevice.PC)) {
    logger.info(`⛔ Skipping offer ${url} because it is not a PC game`);
    throw new WrongDataError("Wrong platform recieved.");
  }

  const steamAndGameIds = await getSteamAndGameIdsFromHtml(html, page.title);
  if (!steamAndGameIds || !steamAndGameIds.gameId) {
    logger.error(`❌Could not extract gameId from HTML of ${url}`);
    throw new WrongDataError("Could not get gameId from html and backend.");
  }

  // The backend keeps the id of a stored offer with the same vendor id, so a new id is enough here.
  return {
    id: v4(),
    createdAt: new Date().toUTCString(),
    updatedAt: new Date().toUTCString(),
    gameId: steamAndGameIds.gameId,
    vendorsGameId: vendorId.toString(),
    vendor: eVendor.InstatnGaming,
    vendorsUrl: page.url,
    available: page.available,
    prices: page.price ? [{ currency: page.price.currency, amount: page.price.price, updatedAt: observedAt }] : [],
    activationPlatform: page.activationPlatform,
    devices: page.devices,
    activationRegion: page.activationRegion,
    offerName: page.title ?? `UNKNOWN NAME - ${vendorId}`
  };
}
