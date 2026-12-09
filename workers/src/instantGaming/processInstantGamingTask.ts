import logger from "../utils/logger.js";
import { HttpStatusError, isRetryableStatus, WrongDataError } from "../utils/fetch.js";
import { GameOffer } from "../utils/types/entities/gameOffer.js";
import { InstantGamingTask } from "../utils/types/entities/tasks.js";
import { eCurrency } from "../utils/types/enums/eCurrency.js";
import { FailedId } from "../utils/types/FailedId.js";
import { fetchInstantGamingOffer } from "./instantGamingFetcher.js";

// Ids that fail with a transient error are retried once at the end of the batch, without waiting; an id that fails
// again is given up, so a batch never blocks on a cooldown.
export default async function processInstantGamingTask(task: InstantGamingTask): Promise<GameOffer[]> {
  const { processed, retryable, failed } = await processInstantGamingTaskIds(task.vendorsIds, task.currency, task.proxy);

  if (retryable.length > 0) {
    logger.info(`🔁Retrying ${retryable.length} offers of task ${task.taskId} that failed with a transient error.`);
    const retry = await processInstantGamingTaskIds(retryable.map(item => item.id), task.currency, task.proxy);
    processed.push(...retry.processed);
    failed.push(...retry.failed, ...retry.retryable);
  }

  for (const failedItem of failed) {
    logger.warn(`⚠️Offer ${failedItem.id} could not be processed for task ${task.taskId}: ${failedItem.reason}`);
  }

  return processed;
}

export type ProcessInstantGamingTaskResult = {
  processed: GameOffer[];
  // Failed with a transient error (rate limit, timeout, 5xx), worth retrying once.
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
        retryable.push({ id: offerId, reason: describeHttpError(err) });
      } else if (err instanceof HttpStatusError) {
        // TODO: report ids that return 404 to the backend so they are marked unavailable and not scheduled again.
        failed.push({ id: offerId, reason: describeHttpError(err) });
      } else if (err instanceof WrongDataError) {
        logger.info(`⛔Offer ${offerId} skipped: ${err.message}`);
      } else {
        // The full error with its stack is logged here; only the message is kept until the end of the task.
        logger.error(`❌Unexpected error while processing offer ${offerId}`, err);
        failed.push({ id: offerId, reason: err instanceof Error ? err.message : String(err) });
      }
    }
  }

  return { processed, retryable, failed };
}

function describeHttpError(err: HttpStatusError): string {
  return `HTTP ${err.status}: ${err.message}`;
}
