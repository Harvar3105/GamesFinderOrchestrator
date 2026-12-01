import { beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import type { ConsumeMessage } from "amqplib";
import { clearRedisSteamKeys, createOrchestratorListener } from "../../src/utils/orchestratorListener.js";
import processSteamWorkerTask from "../../src/steam/processSteamWorkerTask.js";
import { config, redis, testChannel } from "../mocks/config.js";
import logger from "../../src/utils/logger.js";
import { Game } from "../../src/utils/types/entities/game.js";
import { GameOffer } from "../../src/utils/types/entities/gameOffer.js";

vi.mock("../../src/utils/orchestratorListener.js", () => ({
  createOrchestratorListener: vi.fn(async () => undefined),
  clearRedisSteamKeys: vi.fn(async () => undefined),
}));

vi.mock("../../src/steam/processSteamWorkerTask.js", () => ({
  default: vi.fn(),
}));

type MessageHandler = (msg: ConsumeMessage | null) => Promise<void>;

const listenerMock = vi.mocked(createOrchestratorListener);
const clearRedisKeysMock = vi.mocked(clearRedisSteamKeys);
const processTaskMock = vi.mocked(processSteamWorkerTask);

let handleMessage: MessageHandler;

const GAME = { id: "game-1", name: "Portal 2", steamId: 620 } as unknown as Game;
const OFFER = { id: "offer-1", gameId: "game-1" } as unknown as GameOffer;

// Shape of a task published by the .NET backend (PascalCase).
const BACKEND_TASK = {
  TaskId: "task-1",
  CreatedAt: "2026-10-26T00:00:00Z",
  UpdateExistingGames: true,
  UpdateExistingDeals: true,
  RedisResultKey: "steam:task-1",
  GameIds: [620, 400],
};

function messageWith(content: string, redelivered = false): ConsumeMessage {
  return { content: Buffer.from(content), fields: { redelivered }, properties: {} } as unknown as ConsumeMessage;
}

describe("steamWorker", () => {
  beforeAll(async () => {
    await import("../../src/steam/steamWorker.js");
    await vi.waitFor(() => expect(listenerMock).toHaveBeenCalled());
    handleMessage = listenerMock.mock.calls[0][3];
  });

  beforeEach(() => {
    processTaskMock.mockReset().mockResolvedValue({ games: [GAME], offers: [OFFER] });
    redis.rpush.mockReset().mockResolvedValue(1);
  });

  it("stores the results in Redis, notifies the backend and acks the message", async () => {
    const msg = messageWith(JSON.stringify(BACKEND_TASK));

    await handleMessage(msg);

    expect(processTaskMock).toHaveBeenCalledWith([620, 400], "task-1", true, true);
    expect(redis.rpush).toHaveBeenCalledWith("steam:task-1:games", JSON.stringify(GAME));
    expect(redis.rpush).toHaveBeenCalledWith("steam:task-1:offers", JSON.stringify(OFFER));
    expect(testChannel.sendToQueue).toHaveBeenCalledWith(config.steamResults, expect.any(Buffer), { persistent: true });
    expect(testChannel.ack).toHaveBeenCalledWith(msg);
    expect(testChannel.nack).not.toHaveBeenCalled();
  });

  it("clears Redis keys left by a failed attempt before processing", async () => {
    await handleMessage(messageWith(JSON.stringify(BACKEND_TASK), true));

    expect(clearRedisKeysMock).toHaveBeenCalledWith("steam:task-1");
    expect(clearRedisKeysMock.mock.invocationCallOrder[0]).toBeLessThan(processTaskMock.mock.invocationCallOrder[0]);
  });

  it("requeues the message instead of throwing when processing fails", async () => {
    const error = new Error("Steam API down");
    processTaskMock.mockRejectedValue(error);
    const msg = messageWith(JSON.stringify(BACKEND_TASK));

    await expect(handleMessage(msg)).resolves.toBeUndefined();

    expect(testChannel.ack).not.toHaveBeenCalled();
    expect(testChannel.sendToQueue).not.toHaveBeenCalled();
    expect(testChannel.nack).toHaveBeenCalledWith(msg, false, true);
    expect(logger.error).toHaveBeenCalledWith(expect.stringContaining("Steam task task-1 failed, requeueing it"), error);
  });

  it("requeues the message when the Redis write fails", async () => {
    const error = new Error("Redis down");
    redis.rpush.mockRejectedValueOnce(error);
    const msg = messageWith(JSON.stringify(BACKEND_TASK));

    await handleMessage(msg);

    expect(testChannel.sendToQueue).not.toHaveBeenCalled();
    expect(testChannel.nack).toHaveBeenCalledWith(msg, false, true);
  });

  it("drops a redelivered message that fails again so it does not loop forever", async () => {
    const error = new Error("Steam API down");
    processTaskMock.mockRejectedValue(error);
    const msg = messageWith(JSON.stringify(BACKEND_TASK), true);

    await handleMessage(msg);

    expect(testChannel.ack).not.toHaveBeenCalled();
    expect(testChannel.nack).toHaveBeenCalledWith(msg, false, false);
    expect(logger.error).toHaveBeenCalledWith(expect.stringContaining("Steam task task-1 failed again after redelivery"), error);
  });

  it("rejects invalid JSON without requeueing it", async () => {
    const msg = messageWith("{not json");

    await handleMessage(msg);

    expect(testChannel.nack).toHaveBeenCalledWith(msg, false, false);
    expect(processTaskMock).not.toHaveBeenCalled();
  });
});
