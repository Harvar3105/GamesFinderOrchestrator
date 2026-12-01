import { config } from "../utils/config.js";
import logger from "../utils/logger.js";
import { HttpStatusError, isRetryableStatus, WrongDataError } from "../utils/fetch.js";
import { GameOffer } from "../utils/types/entities/gameOffer.js";
import { InstantGamingTask } from "../utils/types/entities/tasks.js";
import { eCurrency } from "../utils/types/enums/eCurrency.js";
import { FailedId } from "../utils/types/FailedId.js";
import { fetchInstantGamingOffer } from "./instantGamingFetcher.js";

export default async function processInstantGamingTask(task: InstantGamingTask, msg: any): Promise<GameOffer[]> {
  const firstAttempt = await processInstantGamingTaskIds(task.vendorsIds, task.currency, task.proxy);
  let totalProcessed = firstAttempt.processed;
  let totalFailed = firstAttempt.failed;
  let pendingRetry = firstAttempt.retryable;

  if (pendingRetry.length > 0) {
    // TODO: honor the Retry-After header on 429/503 responses (store it in HttpStatusError) instead of always waiting
    // the full cooldownMs, and use a shorter delay for 5xx and timeouts.
    await new Promise(res => setTimeout(res, config.cooldownMs));
    const secondAttempt = await processInstantGamingTaskIds(pendingRetry.map(item => item.id), task.currency, task.proxy);
    totalProcessed = [...totalProcessed, ...secondAttempt.processed];
    totalFailed = [...totalFailed, ...secondAttempt.failed];
    pendingRetry = secondAttempt.retryable;
  }

  for (const failedItem of [...totalFailed, ...pendingRetry]) {
    logger.warn(`⚠️Offer ${failedItem.id} could not be processed for task ${task.taskId}:`, failedItem.reason);
  }

  return totalProcessed;
}

export type ProcessInstantGamingTaskResult = {
  processed: GameOffer[];
  // Failed with a transient error (rate limit, timeout, 5xx), worth retrying after a cooldown.
  retryable: FailedId[];
  // Failed permanently (e.g. 404 for an id missing from the catalog), retrying will not help.
  failed: FailedId[];
};

export async function processInstantGamingTaskIds(ids: number[], currency?: eCurrency, proxy?: string): Promise<ProcessInstantGamingTaskResult> {
  const processed: GameOffer[] = [];
  const retryable: FailedId[] = [];
  const failed: FailedId[] = [];

  for (const offerId of ids) {
    try {
      processed.push(await fetchInstantGamingOffer(offerId, currency, proxy));
    } catch (err) {
      if (err instanceof HttpStatusError && isRetryableStatus(err.status)) {
        retryable.push({ id: offerId, reason: err });
      } else if (err instanceof HttpStatusError) {
        // TODO: report ids that return 404 to the backend so they are marked unavailable and not scheduled again.
        failed.push({ id: offerId, reason: err });
      } else if (err instanceof WrongDataError) {
        logger.info(`⛔Offer ${offerId} skipped: ${err.message}`);
      } else {
        logger.error(`❌Unexpected error while processing offer ${offerId}`, err);
        failed.push({ id: offerId, reason: err instanceof Error ? err.message : String(err) });
      }
    }
  }

  return { processed, retryable, failed };
}
