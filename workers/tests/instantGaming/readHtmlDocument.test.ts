import { describe, expect, it, vi, type MockInstance } from "vitest";
import { readHtmlDocument } from "../../src/utils/fetch.js";

const PAGE = `<!DOCTYPE html>
<html>
  <head>
    <style>.total { color: red; }</style>
    <script type="text/javascript">var page = "</div>";</script>
    <script src="/app.js"></script>
  </head>
  <body><h1 class="game-title">Elden Ring</h1><div class="total">19.99€</div></body>
</html>`;

describe("readHtmlDocument", () => {
  it("returns the values read from the document", () => {
    const title = readHtmlDocument(PAGE, doc => doc.querySelector(".game-title")?.textContent);

    expect(title).toBe("Elden Ring");
  });

  it("drops style and script elements before parsing", () => {
    const counts = readHtmlDocument(PAGE, doc => ({
      styles: doc.querySelectorAll("style").length,
      scripts: doc.querySelectorAll("script").length,
      styleSheets: doc.styleSheets.length,
      price: doc.querySelector(".total")?.textContent,
    }));

    expect(counts).toEqual({ styles: 0, scripts: 0, styleSheets: 0, price: "19.99€" });
  });

  it("closes the window after reading", () => {
    let close: MockInstance | null = null;
    readHtmlDocument(PAGE, doc => { close = vi.spyOn(doc.defaultView!, "close"); });

    expect(close!).toHaveBeenCalledTimes(1);
  });

  it("closes the window when reading throws", () => {
    let close: MockInstance | null = null;

    expect(() => readHtmlDocument(PAGE, doc => {
      close = vi.spyOn(doc.defaultView!, "close");
      throw new Error("read failed");
    })).toThrow("read failed");
    expect(close!).toHaveBeenCalledTimes(1);
  });
});
