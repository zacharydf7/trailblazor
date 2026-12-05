import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { Viewer } from "./support.js";

const thousand = "thousand-pages";

type Painted = HTMLCanvasElement & { paintedAt?: number };

/** Opens the single-page layout with each canvas stamped with the time it was first drawn on. */
async function openSinglePage(viewer: Viewer, initialPage: number, canvasBudget?: number): Promise<void> {
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement, budget) => {
    const getContext = HTMLCanvasElement.prototype.getContext;
    HTMLCanvasElement.prototype.getContext = function (this: Painted, ...args: unknown[]) {
      this.paintedAt ??= performance.now();
      return (getContext as (...values: unknown[]) => RenderingContext | null).apply(this, args);
    } as typeof getContext;
    element.configure({ initialZoom: 1, layout: "single-page", ...(budget === undefined ? {} : { canvasBudget: budget }) });
  }, canvasBudget);
  await viewer.open(thousand, initialPage);
}

test("goToPage_ShouldShowTheNextPageFromItsPaintingAhead_WhenTheLayoutIsSinglePage", async ({ page }) => {
  const viewer = new Viewer(page);
  await openSinglePage(viewer, 1);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "2");

  const turnedAt = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const now = performance.now();
    await element.goToPage(2);
    return now;
  });

  const paintedAt = await viewer.pageElement(2).locator("canvas").evaluate((canvas: Painted) => canvas.paintedAt!);
  expect(paintedAt).toBeLessThan(turnedAt);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "1 3");
});

test("pagesAhead_ShouldStayWithinTheCanvasBudget_WhenItHoldsOnlyOneMorePage", async ({ page }) => {
  const viewer = new Viewer(page);
  await openSinglePage(viewer, 5);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "4 6");
  const perPage = Number(await viewer.host.getAttribute("data-canvas-bytes")) / 3;
  const budget = Math.floor(perPage * 2.5);

  await viewer.host.evaluate(async (element: PdfViewerElement, value) => {
    element.configure({ canvasBudget: value });
    await element.goToPage(50);
  }, budget);

  await expect(viewer.host).toHaveAttribute("data-pages-ahead", /^(49|51)$/);
  expect(Number(await viewer.host.getAttribute("data-canvas-bytes"))).toBeLessThanOrEqual(budget);
});

test("configure_ShouldLetGoOfAPageAhead_WhenTheCanvasBudgetIsLowered", async ({ page }) => {
  const viewer = new Viewer(page);
  await openSinglePage(viewer, 5);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "4 6");
  const perPage = Number(await viewer.host.getAttribute("data-canvas-bytes")) / 3;
  const budget = Math.floor(perPage * 2.5);

  await viewer.host.evaluate((element: PdfViewerElement, value) => element.configure({ canvasBudget: value }), budget);

  await expect(viewer.host).toHaveAttribute("data-pages-ahead", /^(4|6)$/);
  expect(Number(await viewer.host.getAttribute("data-canvas-bytes"))).toBeLessThanOrEqual(budget);
});

test("pagesAhead_ShouldBeLetGo_WhenTheLayoutBecomesContinuous", async ({ page }) => {
  const viewer = new Viewer(page);
  await openSinglePage(viewer, 1);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "2");

  await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ layout: "continuous" }));

  await expect(viewer.host).toHaveAttribute("data-layout", "continuous");
  await viewer.waitForPage(1);
  await expect(viewer.host).not.toHaveAttribute("data-pages-ahead");
});

test("goToPage_ShouldRepaintAPageAhead_WhenTheZoomChangedSinceItWasPainted", async ({ page }) => {
  const viewer = new Viewer(page);
  await openSinglePage(viewer, 1);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "2");
  const width = await viewer.pageElement(1).locator("canvas").evaluate((canvas: HTMLCanvasElement) => canvas.width);

  // The turn comes before the zoom has painted ahead again, so the page painted ahead is still at the old zoom.
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    void element.setZoom(2);
    await element.goToPage(2);
  });

  await viewer.waitForPage(2);
  await expect(viewer.pageElement(2)).toHaveAttribute("data-render-scale", "2");
  const turnedWidth = await viewer.pageElement(2).locator("canvas")
    .evaluate((canvas: HTMLCanvasElement) => canvas.width);
  expect(Math.abs(turnedWidth - 2 * width)).toBeLessThanOrEqual(2);
});
