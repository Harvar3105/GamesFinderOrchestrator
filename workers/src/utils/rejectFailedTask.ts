import { Channel, ConsumeMessage } from "amqplib";
import logger from "./logger.js";

// Every task that throws must end in nack: amqplib does not await the message handler, so an escaping error would
// leave the message unacked and, with prefetch 1, stop the worker from receiving tasks.
// A failed task is requeued once. If it fails again after redelivery it is dropped with an error log, so a task that
// always fails (e.g. because of a bug) does not loop through the queue forever.
// TODO: route dropped tasks to a dead-letter queue instead of discarding them.
export function rejectFailedTask(channel: Channel, msg: ConsumeMessage, taskLabel: string, err: unknown) {
  if (msg.fields.redelivered) {
    logger.error(`❌${taskLabel} failed again after redelivery, dropping it.`, err);
    channel.nack(msg, false, false);
    return;
  }

  logger.error(`❌${taskLabel} failed, requeueing it.`, err);
  channel.nack(msg, false, true);
}
