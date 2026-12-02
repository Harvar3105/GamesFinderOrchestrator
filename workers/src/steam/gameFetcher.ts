import { v4 } from "uuid";
import { Game } from "../utils/types/entities/game.js";
import { getECurrencyFromString } from "../utils/types/enums/eCurrency.js";
import { eSteamStorefront } from "../utils/types/enums/eSteamStorefront.js";
import { eVendor } from "../utils/types/enums/eVendor.js";
import { eActivationPlatform } from "../utils/types/enums/eActivationPlatform.js";
import { eDevice } from "../utils/types/enums/eDevice.js";
import { eRegion } from "../utils/types/enums/eRegion.js";
import { GameOffer } from "../utils/types/entities/gameOffer.js";
import { Price } from "../utils/types/entities/price.js";
import { fetchJson, WrongDataError } from "../utils/fetch.js";
import { checkGameExists, checkGameOfferExists, getGameIdBySteamIdAsync } from "../backendUtils.js";
import { fetchGameStoreMetadata } from "./gameMetadataFetcher.js";
import { config } from "../utils/config.js";
import logger from "../utils/logger.js";

export class SkippedError extends Error {
  constructor(){
    super("Skipped");
  }
}

export async function fetchSteamGame(id: number, updateGame: boolean, updateDeal: boolean, storefront: eSteamStorefront = eSteamStorefront.US ): Promise<Game | GameOffer> {
  const url = `https://store.steampowered.com/api/appdetails?appids=${id}&cc=${storefront}&l=en`;

  let gameExists = await checkGameExists({steamId: id});

  let gameId;
  if (gameExists) {
    gameId = await getGameIdBySteamIdAsync(id);
  }
  else {
    gameId = v4();
  }

  // An offer can exist only for a stored game. A failed check (null) is treated as "no offer", as before.
  let offerExists = gameExists && gameId ? await checkGameOfferExists(id.toString(), eVendor.Steam) ?? false : false;

  if (gameExists && offerExists && !updateGame && !updateDeal) throw new SkippedError();
  
  const data = await fetchJson({url: url, timeoutMS: config.steamApiTimeoutMs});
  if (!data?.[id]?.success) throw new WrongDataError(`No data were returned. ${data?.[id]}`);

  const game = data[id].data;
  const observedAt = new Date().toISOString();

  const isReleased = !game.release_date.coming_soon;
  const vendorsUrl = `https://store.steampowered.com/app/${id}`

  const currentPrices = getSteamPrices(game.price_overview, 'final', observedAt);
  const initialPrices = getSteamPrices(game.price_overview, 'initial', observedAt);
  if (game.price_overview && currentPrices.length === 0) {
    logger.warn(`⚠️Could not read the price of Steam game ${id}: ${JSON.stringify(game.price_overview)}`);
  }

  let offers: GameOffer[] | null = null;
  if (!offerExists || updateDeal) {
    // The backend keeps the id of a stored offer, so a new id is enough here.
    offers = [{
      id: v4(),
      createdAt: new Date().toUTCString(),
      updatedAt: new Date().toUTCString(),
      gameId: gameId!,
      vendorsGameId: id.toString(),
      vendor: eVendor.Steam,
      vendorsUrl: vendorsUrl,
      available: true,
      prices: currentPrices,
      activationPlatform: eActivationPlatform.Steam,
      devices: getSteamDevices(game.platforms),
      // A purchase in the Steam store is not a region-locked key.
      activationRegion: eRegion.Global,
      offerName: game.name
    }];
  }

  if (!gameExists || (gameExists && updateGame)) {
    const storeMetadata = await fetchGameStoreMetadata(id);

    return {
    id: gameId!,
    createdAt: new Date().toUTCString(),
    updatedAt: new Date().toUTCString(),
    name: game.name,
    steamUrl: vendorsUrl,
    steamID: id,
    inPackages: game.packages || null,
    isDLC: game.type === 'dlc',
    description: game.short_description || null,
    headerImage: game.header_image || null,
    initialPrices: initialPrices,
    offers: offers,
    isReleased: isReleased,
    storeMetadata: storeMetadata
    };
  }
  if (offers) return offers[0];
  throw new SkippedError();
}

// Free and unreleased games have no price overview, so they get no prices.
export function getSteamPrices(priceOverview: unknown, kind: 'initial' | 'final', observedAt: string): Price[] {
  if (typeof priceOverview !== 'object' || priceOverview === null) return [];
  const overview = priceOverview as Record<string, unknown>;

  const currency = typeof overview.currency === 'string' ? getECurrencyFromString(overview.currency) : null;
  const amountInCents = overview[kind];
  if (!currency || typeof amountInCents !== 'number') return [];

  return [{ currency, amount: Number((amountInCents / 100).toFixed(2)), updatedAt: observedAt }];
}

export function getSteamDevices(platforms: unknown): eDevice[] {
  if (typeof platforms !== 'object' || platforms === null) return [];
  const supported = platforms as Record<string, unknown>;

  const devices: eDevice[] = [];
  if (supported.windows === true) devices.push(eDevice.PC);
  if (supported.mac === true) devices.push(eDevice.Mac);
  if (supported.linux === true) devices.push(eDevice.Linux);
  return devices;
}
