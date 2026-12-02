import logger from "./logger.js";
import { eActivationPlatform } from "./types/enums/eActivationPlatform.js";
import { eDevice } from "./types/enums/eDevice.js";
import { eRegion } from "./types/enums/eRegion.js";
import { eCurrency, getECurrencyBySymbol, getECurrencyFromString } from "./types/enums/eCurrency.js";

export function splitIntoBatches<T>(array: T[], batchSize: number): T[][] {
  const batches: T[][] = [];
  for (let i = 0; i < array.length; i += batchSize) {
    batches.push(array.slice(i, i + batchSize));
  }
  return batches;
}

export function getSteamIdsFromMediaSourcesIG(html: string): number[] | null {
  const regex = /apps\/(\d+)\/extras/gi;
  const matches = [...html.matchAll(regex)];
  return matches.map(m => Number(m[1]));
}

export function getFirstSteamIdFromMediaSourceIG(html: string): number | null {
  const match = html.match(/apps\/(\d+)\/extras/i);
  return match ? Number(match[1]) : null;
}

export function findNoStockElementIG(root: Document | Element | null | undefined): Element | null {
  if (!root) return null;
  try {
    return (root as Document | Element).querySelector('.noStock');
  } catch (e) {
    return null;
  }
}

export function findPriceElementIG(root: Document | Element | null | undefined): { currency: eCurrency; price: number } | null {
  if (!root) return null;
  try {
    const element = (root as Document | Element).querySelector('.total');
    if (!element) return null;
    const priceText = element.textContent || '';

    const currency = getECurrencyBySymbol(priceText);
    if (!currency) return null;

    const priceMatch = priceText.match(/\d+(?:\.\d+)?/);
    const value = priceMatch ? Number(priceMatch[0]) : null;
    if (!value) return null;
    
    return { currency: currency, price: value };
  } catch (e) {
    return null;
  }
}

export function getCanonicalIGurl(root: Document | Element | null | undefined): string | null {
  if (!root) return null;
  try {
    const element = (root as Document | Element).querySelector('link[rel="canonical"]');
    if (!element) return null;
    return element.getAttribute('href');
  } catch (e) {
    return null;
  }
}

// Slugs of the platform link classes and of the region suffixes of product URLs.
// TODO: Only steam, ubisoft-connect, microsoft-store and europe are confirmed on real pages; verify the rest.
const ACTIVATION_PLATFORM_BY_SLUG_IG: Record<string, eActivationPlatform> = {
  'steam': eActivationPlatform.Steam,
  'epic-games': eActivationPlatform.EpicGames,
  'gog': eActivationPlatform.GOG,
  'ubisoft-connect': eActivationPlatform.UbisoftConnect,
  'ea-app': eActivationPlatform.EAApp,
  'battle-net': eActivationPlatform.BattleNet,
  'rockstar': eActivationPlatform.Rockstar,
  'microsoft-store': eActivationPlatform.MicrosoftStore,
  'xbox-live': eActivationPlatform.Xbox,
  'playstation-network': eActivationPlatform.PlayStation,
  'nintendo-eshop': eActivationPlatform.Nintendo,
};

const REGION_BY_SLUG_IG: Record<string, eRegion> = {
  'europe': eRegion.Europe,
  'north-america': eRegion.NorthAmerica,
  'latin-america': eRegion.LatinAmerica,
  'asia': eRegion.Asia,
};

// Device categories of the platform link URL (`/en/pc/steam/`, `/en/xbox/`).
const DEVICE_BY_CATEGORY_IG: Record<string, eDevice> = {
  'pc': eDevice.PC,
  'xbox': eDevice.Xbox,
  'playstation': eDevice.PlayStation,
  'nintendo': eDevice.NintendoSwitch,
};

const DEVICE_PATTERNS_IG: [RegExp, eDevice][] = [
  [/\bpc\b/i, eDevice.PC],
  [/\bmac\b/i, eDevice.Mac],
  [/\blinux\b/i, eDevice.Linux],
  [/\bxbox\b/i, eDevice.Xbox],
  [/\bplaystation\b|\bps[345]\b/i, eDevice.PlayStation],
  [/\bswitch\b|\bnintendo\b/i, eDevice.NintendoSwitch],
];

// The link in the product info, e.g. <a class="platform-container steam" href="https://www.instant-gaming.com/en/pc/steam/">.
function findPlatformLinkIG(root: Document | Element): Element | null {
  return root.querySelector('.subinfos a.platform-container');
}

export function getActivationPlatformSlugIG(root: Document | Element): string | null {
  const link = findPlatformLinkIG(root);
  if (!link) return null;
  return [...link.classList].find(className => className !== 'platform-container') ?? null;
}

export function getActivationPlatformIG(root: Document | Element): eActivationPlatform {
  const slug = getActivationPlatformSlugIG(root);
  if (!slug) return eActivationPlatform.Unknown;

  const platform = ACTIVATION_PLATFORM_BY_SLUG_IG[slug];
  if (platform) return platform;

  logger.warn(`⚠️Unknown InstantGaming activation platform "${slug}"`);
  return eActivationPlatform.Other;
}

// Devices come from the title segments after the name ("Watch Dogs 2 - PC (Ubisoft Connect)",
// "Battlefield 2042 - XBOX One & XBOX Series X|S") and from the category of the platform link.
export function getDevicesIG(root: Document | Element): eDevice[] {
  const devices = new Set<eDevice>();

  const titleSegments = (root.querySelector('.game-title')?.textContent ?? '').split(' - ').slice(1);
  for (const segment of titleSegments) {
    for (const [pattern, device] of DEVICE_PATTERNS_IG) {
      if (pattern.test(segment)) devices.add(device);
    }
  }

  const href = findPlatformLinkIG(root)?.getAttribute('href');
  if (href) {
    // The path is /<language>/<category>/...
    const category = new URL(href, 'https://www.instant-gaming.com').pathname.split('/').filter(Boolean)[1];
    const device = category ? DEVICE_BY_CATEGORY_IG[category] : undefined;
    if (device) devices.add(device);
  }

  return [...devices];
}

// A region-locked product lists its compatible countries in the region modal; a global one has no list.
// The region itself is the suffix of the product URL after the platform slug: ".../7044-buy-...-pc-game-steam-europe/".
// FIXME: The URL suffix is the only named source of the region; a localized canonical URL may break the mapping.
export function getActivationRegionIG(root: Document | Element, productUrl: string): eRegion {
  const regionModal = root.querySelector('#product-about-modal');
  if (!regionModal) return eRegion.Unknown;
  if (!regionModal.querySelector('.countries-list')) return eRegion.Global;

  const platformSlug = getActivationPlatformSlugIG(root);
  const productSlug = new URL(productUrl, 'https://www.instant-gaming.com').pathname.split('/').filter(Boolean).pop();
  if (!platformSlug || !productSlug) return eRegion.Unknown;

  const platformIndex = productSlug.lastIndexOf(`-${platformSlug}`);
  if (platformIndex < 0) return eRegion.Unknown;

  const regionSlug = productSlug.slice(platformIndex + platformSlug.length + 1).replace(/^-/, '');
  if (!regionSlug) return eRegion.Unknown;

  const region = REGION_BY_SLUG_IG[regionSlug];
  if (region) return region;

  // Combined regions, e.g. "europe-and-us-and-canada", do not fit a single region.
  if (!regionSlug.includes('-and-')) logger.warn(`⚠️Unknown InstantGaming region "${regionSlug}"`);
  return eRegion.Other;
}
