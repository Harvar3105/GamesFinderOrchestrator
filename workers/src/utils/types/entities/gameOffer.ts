import { eActivationPlatform } from "../enums/eActivationPlatform.js";
import { eDevice } from "../enums/eDevice.js";
import { eRegion } from "../enums/eRegion.js";
import { eVendor } from "../enums/eVendor.js";
import { isEnumValue, isObject } from "../typeGuards.js";
import { Entity, isEntity } from "./entity.js";
import { isPriceArray, Price } from "./price.js";

// The backend identifies an offer by (vendor, vendorsGameId) and keeps the id of a stored offer,
// so a worker may send a freshly generated id.
export interface GameOffer extends Entity {
  gameId: string;
  vendorsGameId: string;
  vendor: eVendor;
  vendorsUrl: string;
  available: boolean;
  // Empty when the price could not be read.
  prices: Price[];
  activationPlatform: eActivationPlatform;
  // Empty when the devices are unknown.
  devices: eDevice[];
  activationRegion: eRegion;
  offerName: string;
}

export function isGameOffer(value: unknown): value is GameOffer {
  if (!isObject(value) || !isEntity(value)) return false;

  return (
    typeof value.gameId === "string" &&
    typeof value.vendorsGameId === "string" &&
    isEnumValue(eVendor, value.vendor) &&
    typeof value.vendorsUrl === "string" &&
    typeof value.available === "boolean" &&
    isPriceArray(value.prices) &&
    isEnumValue(eActivationPlatform, value.activationPlatform) &&
    Array.isArray(value.devices) && value.devices.every(device => isEnumValue(eDevice, device)) &&
    isEnumValue(eRegion, value.activationRegion) &&
    typeof value.offerName === "string"
  );
}
