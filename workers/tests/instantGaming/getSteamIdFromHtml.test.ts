import { beforeEach, describe, expect, it, vi } from "vitest";
import getSteamAndGameIdsFromHtml from "../../src/utils/getSteamIdFromHtml.js";
import { fetchJson, HttpStatusError } from "../../src/utils/fetch.js";
import { config } from "../../src/utils/config.js";
import { buildInstantGamingPage } from "../fixtures/instantGamingHtml.js";

vi.mock("../../src/utils/fetch.js", async importOriginal => ({
  ...(await importOriginal<typeof import("../../src/utils/fetch.js")>()),
  fetchJson: vi.fn(),
}));

const fetchJsonMock = vi.mocked(fetchJson);
const GAME_ID = "5f0c5f4e-3c1a-4d8e-9a59-2f6a8a0c1b11";
const TITLE = "Cyberpunk 2077 - PC (Steam)";

describe("getSteamAndGameIdsFromHtml", () => {
  beforeEach(() => {
    fetchJsonMock.mockReset();
  });

  describe("when the page contains a Steam id", () => {
    it("resolves the game id by Steam id", async () => {
      fetchJsonMock.mockResolvedValue({ id: GAME_ID, steamId: 1091500 });

      const result = await getSteamAndGameIdsFromHtml(buildInstantGamingPage({ steamMediaIds: [1091500] }), TITLE);

      expect(result).toEqual({ steamId: 1091500, gameId: GAME_ID });
      expect(fetchJsonMock).toHaveBeenCalledTimes(1);
      expect(fetchJsonMock).toHaveBeenCalledWith({
        url: `${config.backendUrl}${config.backendGetGameIds}?steamId=1091500`,
        method: "GET",
        timeoutMS: config.backendTimeoutMs,
      });
    });

    it("does not fall back to the title lookup when the backend does not know the game", async () => {
      fetchJsonMock.mockRejectedValue(new HttpStatusError(404, "Not Found"));

      const result = await getSteamAndGameIdsFromHtml(buildInstantGamingPage({ steamMediaIds: [1091500] }), TITLE);

      expect(result).toBeNull();
      expect(fetchJsonMock).toHaveBeenCalledTimes(1);
    });

    it("propagates backend errors so the offer can be retried", async () => {
      fetchJsonMock.mockRejectedValue(new HttpStatusError(503, "Backend unavailable"));

      await expect(getSteamAndGameIdsFromHtml(buildInstantGamingPage({ steamMediaIds: [1091500] }), TITLE)).rejects.toBeInstanceOf(HttpStatusError);
    });
  });

  describe("when the page has no Steam id", () => {
    it("looks the game up by the title part before the first '-'", async () => {
      fetchJsonMock.mockResolvedValue({ id: GAME_ID, steamId: 1245620 });

      const result = await getSteamAndGameIdsFromHtml(
        buildInstantGamingPage({ title: "Elden Ring - PC - Steam", steamMediaIds: [] }),
        "Elden Ring - PC - Steam",
      );

      expect(result).toEqual({ steamId: 1245620, gameId: GAME_ID });
      expect(fetchJsonMock).toHaveBeenCalledWith({
        url: `${config.backendUrl}${config.backendGetGameIds}?name=Elden+Ring`,
        method: "GET",
        timeoutMS: config.backendTimeoutMs,
      });
    });

    it("returns null when the backend does not find the game", async () => {
      fetchJsonMock.mockRejectedValue(new HttpStatusError(404, "Not Found"));

      const result = await getSteamAndGameIdsFromHtml(buildInstantGamingPage({ steamMediaIds: [] }), TITLE);

      expect(result).toBeNull();
    });

    it("returns null without calling the backend when there is no title", async () => {
      const result = await getSteamAndGameIdsFromHtml(buildInstantGamingPage({ title: null, steamMediaIds: [] }), null);

      expect(result).toBeNull();
      expect(fetchJsonMock).not.toHaveBeenCalled();
    });

    it("propagates backend errors so the offer can be retried", async () => {
      fetchJsonMock.mockRejectedValue(new HttpStatusError(503, "Backend unavailable"));

      await expect(getSteamAndGameIdsFromHtml(buildInstantGamingPage({ steamMediaIds: [] }), TITLE)).rejects.toBeInstanceOf(HttpStatusError);
    });

    // FIXME: titles that contain '-' are cut at the first hyphen (see the TODO in getSteamIdFromHtml.ts).
    it("cuts hyphenated titles at the first '-' (current behavior)", async () => {
      fetchJsonMock.mockRejectedValue(new HttpStatusError(404, "Not Found"));

      await getSteamAndGameIdsFromHtml(buildInstantGamingPage({ title: "Spider-Man Remastered - PC - Steam", steamMediaIds: [] }), "Spider-Man Remastered - PC - Steam");

      expect(fetchJsonMock.mock.calls[0][0].url).toMatch(/[?&]name=Spider$/);
    });
  });
});
