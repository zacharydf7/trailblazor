import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { Viewer } from "./support.js";

// JavaScript features missing from at least one of the oldest browsers Trailblazor supports: Chrome 133, Firefox 134
// and Safari 17.5.
const withoutNewerMethods = `
  for (const [owner, ...names] of [
    [Map.prototype, "getOrInsert", "getOrInsertComputed"],
    [WeakMap.prototype, "getOrInsert", "getOrInsertComputed"],
    [Math, "sumPrecise", "f16round"],
    [Promise, "try"],
    [Uint8Array, "fromBase64", "fromHex"],
    [Uint8Array.prototype, "toBase64", "toHex", "setFromBase64", "setFromHex"],
    [DataView.prototype, "getFloat16", "setFloat16"],
    [RegExp, "escape"],
    [Error, "isError"],
    [URL, "parse"],
    [Response.prototype, "bytes"],
    [Blob.prototype, "bytes"],
    [ReadableStream.prototype, "values", Symbol.asyncIterator],
    [globalThis.Iterator?.prototype ?? {}, "map", "filter", "take", "drop", "flatMap", "reduce", "toArray", "forEach",
      "some", "every", "find"],
    [globalThis, "Iterator", "Float16Array"],
  ]) {
    for (const name of names) delete owner[name];
  }
`;

test("open_ShouldDrawAndSearchEveryDocument_WhenTheBrowserLacksNewerMethods", async ({ page }) => {
  await page.addInitScript(withoutNewerMethods);
  let workers = 0;
  await page.route("**/pdf.worker.min.mjs", async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, body: withoutNewerMethods + await response.text() });
    workers++;
  });
  const warnings: string[] = [];
  page.on("console", (message) => {
    // pdf.js logs what it couldn't read as a warning. In any browser, cjk-cmap logs one if the device lacks its font.
    if (message.text().startsWith("Warning: ") && !message.text().includes("Cannot load system font")) {
      warnings.push(message.text());
    }
  });
  const viewer = new Viewer(page);
  await viewer.goto();

  for (const fixture of ["embedded-font", "images", "cjk-cmap", "encrypted-owner", "links", "layers", "search"]) {
    await viewer.open(fixture);
  }
  const found = await viewer.host.evaluate((element: PdfViewerElement) => element.search("gamma"));

  expect(workers).toBeGreaterThan(0);
  expect(found.total).toBeGreaterThan(0);
  expect(warnings).toEqual([]);
});
