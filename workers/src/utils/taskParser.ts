import { Channel, ConsumeMessage } from "amqplib";
import { normalizeInstantGamingTask } from "./types/entities/tasks.js";
import logger from './logger.js';

export enum TaskKind {
  InstantGaming
}

export function parseTask(msg: ConsumeMessage, type: TaskKind, channel: Channel) {
  let result = null;
  try{
    const obj = JSON.parse(msg.content.toString());
    switch (type) {
      case TaskKind.InstantGaming: {
        result = normalizeInstantGamingTask(obj);
        break;
      }
    }
  } catch (e) {
    logger.error('❌Invalid JSON from queue:', msg.content.toString());
    channel.nack(msg, false, false);
  }

  return result;
}