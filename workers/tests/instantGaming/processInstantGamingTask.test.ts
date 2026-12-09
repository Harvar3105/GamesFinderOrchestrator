import { beforeEach, describe, expect, it, vi } from "vitest";
import processInstantGamingTask, { processInstantGamingTaskIds } from "../../src/instantGaming/processInstantGamingTask.js";
import { fetchInstantGamingOffer } from "../../src/instantGaming/instantGamingFetcher.js";
import { HttpStatusError, WrongDataError } from "../../src/utils/fetch.js";
import logger from "../../src/utils/logger.js";
import { GameOffer } from "../../src/utils/types/entities/gameOffer.js";
import { InstantGamingTask } from "../../src/utils/types/entities/tasks.js";
import { eCurrency } from "../../src/utils/types/enums/eCurrency.js";
import { eActivationPlatform } from "../../src/utils/types/enums/eActivationPlatform.js";
import { eDevice } from "../../src/utils/types/enums/eDevice.js";
import { eRegion } from "../../src/utils/types/enums/eRegion.js";
import { eVendor } from "../../src/utils/types/enums/eVendor.js";

vi.mock("../../src/instantGaming/instantGamingFetcher.js", () => ({
  fetchInstantGamingOffer: vi.fn(),
}));

const fetchOfferMock = vi.mocked(fetchInstantGamingOffer);

function offerFor(vendorId: number): GameOffer {
  return {
    id: `offer-${vendorId}`,
    createdAt: "Mon, 26 Oct 2026 00:00:00 GMT",
    updatedAt: "Mon, 26 Oct 2026 00:00:00 GMT",
    gameId: `game-${vendorId}`,
    vendorsGameId: vendorId.toString(),
    vendor: eVendor.InstatnGaming,
    vendorsUrl: `https://www.instant-gaming.com/${vendorId}-/`,
    available: true,
    prices: [{ currency: eCurrency.EUR, amount: 9.99, updatedAt: "2026-10-26T00:00:00.000Z" }],
    activationPlatform: eActivationPlatform.Steam,
    devices: [eDevice.PC],
    activationRegion: eRegion.Global,
    offerName: `Game ${vendorId} - PC`,
  };
}

function buildTask(vendorsIds: number[]): InstantGamingTask {
  return {
    taskId: "task-1",
    createdAt: "2026-10-26T00:00:00Z",
    updateExistingDeals: true,
    redisResultKey: "ig:task-1",
    currency: eCurrency.USD,
    proxy: "http://proxy.test:8080",
    vendorsIds,
  };
}

/** Each id maps to the outcomes of consecutive fetches; ids without an entry always succeed. */
function scriptFetchOutcomes(outcomes: Record<number, Array<Error | "ok">>) {
  const attempts = new Map<number, number>();
  fetchOfferMock.mockImplementation(async id => {
    const attempt = attempts.get(id) ?? 0;
    attempts.set(id, attempt + 1);
    const outcome = outcomes[id]?.[attempt] ?? "ok";
    if (outcome instanceof Error) throw outcome;
    return offerFor(id);
  });
}

describe("processInstantGamingTaskIds", () => {
  beforeEach(() => {
    fetchOfferMock.mockReset();
  });

  it("fetches every id in order with the task currency and proxy", async () => {
    scriptFetchOutcomes({});

    const result = await processInstantGamingTaskIds([1, 2, 3], eCurrency.USD, "http://proxy.test:8080");

    expect(result.processed.map(o => o.vendorsGameId)).toEqual(["1", "2", "3"]);
    expect(result.retryable).toEqual([]);
    expect(result.failed).toEqual([]);
    expect(fetchOfferMock.mock.calls).toEqual([
      [1, eCurrency.USD, "http://proxy.test:8080"],
      [2, eCurrency.USD, "http://proxy.test:8080"],
      [3, eCurrency.USD, "http://proxy.test:8080"],
    ]);
  });

  it.each([429, 500, 503, 504])("collects HTTP %i as retryable with its description and continues", async status => {
    scriptFetchOutcomes({ 2: [new HttpStatusError(status, "Transient failure")] });

    const result = await processInstantGamingTaskIds([1, 2, 3]);

    expect(result.processed.map(o => o.vendorsGameId)).toEqual(["1", "3"]);
    expect(result.retryable).toEqual([{ id: 2, reason: `HTTP ${status}: Transient failure` }]);
    expect(result.failed).toEqual([]);
  });

  it("collects non-retryable HTTP failures such as 404 as failed", async () => {
    scriptFetchOutcomes({ 2: [new HttpStatusError(404, "Not found")] });

    const result = await processInstantGamingTaskIds([1, 2]);

    expect(result.processed.map(o => o.vendorsGameId)).toEqual(["1"]);
    expect(result.retryable).toEqual([]);
    expect(result.failed).toEqual([{ id: 2, reason: "HTTP 404: Not found" }]);
  });

  it("keeps only a string description of a failure, not the error object", async () => {
    scriptFetchOutcomes({ 1: [new HttpStatusError(503, "Network error")], 2: [new HttpStatusError(404, "Not found")] });

    const result = await processInstantGamingTaskIds([1, 2]);

    for (const item of [...result.retryable, ...result.failed]) {
      expect(typeof item.reason).toBe("string");
    }
  });

  it("drops offers with wrong data without retrying them", async () => {
    scriptFetchOutcomes({ 2: [new WrongDataError("Wrong platform recieved.")] });

    const result = await processInstantGamingTaskIds([1, 2]);

    expect(result.processed.map(o => o.vendorsGameId)).toEqual(["1"]);
    expect(result.retryable).toEqual([]);
    expect(result.failed).toEqual([]);
  });

  it("logs unexpected errors and reports them as failed without retrying", async () => {
    const error = new TypeError("Cannot read properties of undefined");
    scriptFetchOutcomes({ 1: [error] });

    const result = await processInstantGamingTaskIds([1]);

    expect(result).toEqual({ processed: [], retryable: [], failed: [{ id: 1, reason: error.message }] });
    expect(logger.error).toHaveBeenCalledWith(expect.stringContaining("Unexpected error while processing offer 1"), error);
  });

  it("returns empty results for an empty id list", async () => {
    expect(await processInstantGamingTaskIds([])).toEqual({ processed: [], retryable: [], failed: [] });
    expect(fetchOfferMock).not.toHaveBeenCalled();
  });
});

describe("processInstantGamingTask", () => {
  beforeEach(() => {
    fetchOfferMock.mockReset();
  });

  it("returns all offers when nothing fails", async () => {
    scriptFetchOutcomes({});

    const result = await processInstantGamingTask(buildTask([1, 2]));

    expect(result.map(o => o.vendorsGameId)).toEqual(["1", "2"]);
    expect(fetchOfferMock).toHaveBeenCalledTimes(2);
  });

  it("retries transient failures at the end of the batch without waiting", async () => {
    vi.useFakeTimers();
    try {
      scriptFetchOutcomes({ 2: [new HttpStatusError(429, "Too many requests"), "ok"] });

      const result = await processInstantGamingTask(buildTask([1, 2, 3]));

      expect(vi.getTimerCount()).toBe(0);
      expect(fetchOfferMock.mock.calls.map(call => call[0])).toEqual([1, 2, 3, 2]);
      expect(fetchOfferMock).toHaveBeenLastCalledWith(2, eCurrency.USD, "http://proxy.test:8080");
      expect(result.map(o => o.vendorsGameId)).toEqual(["1", "3", "2"]);
    } finally {
      vi.useRealTimers();
    }
  });

  it("gives up an id that fails again on the retry and logs its description", async () => {
    scriptFetchOutcomes({ 2: [new HttpStatusError(503, "Network error"), new HttpStatusError(503, "Network error")] });

    const result = await processInstantGamingTask(buildTask([1, 2]));

    expect(result.map(o => o.vendorsGameId)).toEqual(["1"]);
    expect(fetchOfferMock).toHaveBeenCalledTimes(3);
    expect(logger.warn).toHaveBeenCalledWith(expect.stringContaining("Offer 2 could not be processed for task task-1: HTTP 503: Network error"));
  });

  it("logs an id that fails permanently on the retry", async () => {
    scriptFetchOutcomes({ 2: [new HttpStatusError(503, "Network error"), new HttpStatusError(404, "Not found")] });

    const result = await processInstantGamingTask(buildTask([1, 2]));

    expect(result.map(o => o.vendorsGameId)).toEqual(["1"]);
    expect(logger.warn).toHaveBeenCalledWith(expect.stringContaining("Offer 2 could not be processed for task task-1: HTTP 404: Not found"));
  });

  it("does not retry offers with wrong data", async () => {
    scriptFetchOutcomes({ 1: [new WrongDataError("Wrong platform recieved.")] });

    const result = await processInstantGamingTask(buildTask([1, 2]));

    expect(result.map(o => o.vendorsGameId)).toEqual(["2"]);
    expect(fetchOfferMock).toHaveBeenCalledTimes(2);
  });

  it("does not retry a 404 and logs it as failed", async () => {
    scriptFetchOutcomes({ 1: [new HttpStatusError(404, "Not found")] });

    const result = await processInstantGamingTask(buildTask([1, 2]));

    expect(result.map(o => o.vendorsGameId)).toEqual(["2"]);
    expect(fetchOfferMock).toHaveBeenCalledTimes(2);
    expect(logger.warn).toHaveBeenCalledWith(expect.stringContaining("Offer 1 could not be processed for task task-1: HTTP 404: Not found"));
  });
});
