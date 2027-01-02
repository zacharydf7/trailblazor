import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer } from "./support.js";

test("page_ShouldBeDrawnAgainWithItsThumbnails_WhenTheScreensPixelRatioChanges", async ({ page, browserName }) => {
  test.skip(browserName !== "chromium", "Only Chromium's debugging protocol changes the ratio of an open page.");
  const viewer = await openViewer(page, { initialZoom: 1 });
  const canvas = viewer.pageElement().locator("canvas.tb-pdf-canvas");
  const thumbnail = () => viewer.host.evaluate((element: PdfViewerElement) => element.thumbnail(1, 120));
  const width = await canvas.evaluate((element: HTMLCanvasElement) => element.width);
  const before = await thumbnail();
  const changes = await viewer.recordEvents("tb-pdf-pixel-ratio-change");
  const protocol = await page.context().newCDPSession(page);

  // Twice, since each change needs a new media query. Chromium tells a page about an emulated ratio only when the
  // window's size changes too, so the width changes each time. At a fixed zoom, the new width alone redraws nothing.
  for (const ratio of [2, 3]) {
    await protocol.send("Emulation.setDeviceMetricsOverride",
      { width: 1000 + ratio, height: 800, deviceScaleFactor: ratio, mobile: false });

    await expect.poll(() => canvas.evaluate((element: HTMLCanvasElement) => element.width)).toBe(width * ratio);
  }

  expect(await thumbnail()).not.toBe(before);
  expect(await changes()).toHaveLength(2);
});
