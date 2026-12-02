import { eCurrency } from "../enums/eCurrency.js";
import { isEnumValue, isObject } from "../typeGuards.js";

// A price in one currency. `updatedAt` is the time of the scrape that observed it (ISO 8601);
// the backend uses it to keep the price history idempotent.
export interface Price {
  currency: eCurrency;
  amount: number;
  updatedAt: string;
}

export function isPrice(value: unknown): value is Price {
  if (!isObject(value)) return false;

  return (
    isEnumValue(eCurrency, value.currency) &&
    typeof value.amount === "number" &&
    typeof value.updatedAt === "string"
  );
}

export function isPriceArray(value: unknown): value is Price[] {
  return Array.isArray(value) && value.every(isPrice);
}
