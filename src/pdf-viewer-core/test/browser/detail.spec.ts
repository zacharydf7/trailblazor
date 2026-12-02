import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer } from "./support.js";

// At 1000%, a letter page is 6120 by 7920 CSS pixels, more than one canvas may hold, so its canvas is drawn at less
// than the screen's pixel ratio and the part in view gets a sharper canvas of its own.

/** Scrolls the viewport so that a point on page 1, in CSS pixels of the page, is at its top-left corner. */
async function scrollPageTo(page: Page, x: number, y: number): Promise<void> {
  await page.locator(".tb-pdf-viewport").evaluate((viewport, [x, y]) => {
    const pageBox = viewport.querySelector(".tb-pdf-page")!.getBoundingClientRect();
    const box = viewport.getBoundingClientRect();
    viewport.scrollLeft += pageBox.left - box.left + x;
    viewport.scrollTop += pageBox.top - box.top + y;
  }, [x, y] as const);
}

/** Each of the first page's canvases: its size in pixels, its CSS box on the page and its count of red pixels. */
function canvases(page: Page) {
  return page.locator(".tb-pdf-page").first().evaluate((element) =>
    [...element.querySelectorAll("canvas")].map((canvas) => {
      const { data } = canvas.getContext("2d")!.getImageData(0, 0, canvas.width, canvas.height);
      let red = 0;
      for (let offset = 0; offset < data.length; offset += 4) {
        if (data[offset]! > 200 && data[offset + 1]! < 60 && data[offset + 2]! < 60) {
          red++;
        }
      }
      return { className: canvas.className, width: canvas.width, height: canvas.height, x: canvas.offsetLeft,
        y: canvas.offsetTop, cssWidth: canvas.offsetWidth, cssHeight: canvas.offsetHeight, red };
    }));
}

/**
 * Scrolls as scrollPageTo does, then waits for a detail covering the 500 by 400 pixels from that point, and for the
 * viewer to go idle. The detail drawn when the page was painted covers where the view was then.
 */
async function scrollToDetail(page: Page, x: number, y: number): Promise<void> {
  await scrollPageTo(page, x, y);
  await expect.poll(async () => {
    const detail = (await canvases(page))[1];
    return detail !== undefined && detail.x <= x && detail.y <= y && detail.x + detail.cssWidth >= x + 500
      && detail.y + detail.cssHeight >= y + 400;
  }).toBe(true);
  await expect(page.locator("tb-pdf-viewer")).not.toHaveAttribute("data-busy");
}

test("detail_ShouldDrawThePartInViewAtThePixelRatio_WhenThePageIsTooBigForOneSharpCanvas", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 10 });
  const ratio = await page.evaluate(() => devicePixelRatio);
  // The red ink is 200 by 100 units at 100, 150, so at 1000% it starts 1000 pixels in and 1500 down.
  await scrollToDetail(page, 900, 1400);

  await expect(viewer.pageElement().locator(".tb-pdf-detail")).toHaveCount(1);
  const [base, detail] = await canvases(page);

  // The page's canvas stays within the limit, so it isn't blank, and is drawn less sharply.
  expect(base!.className).toBe("tb-pdf-canvas");
  expect(base!.width * base!.height).toBeLessThanOrEqual(2 ** 25);
  expect(base!.width).toBeLessThan(6120 * ratio);
  expect(base!.red).toBeGreaterThan(0);
  // The detail covers the view at the pixel ratio, with the ink in it.
  expect(detail!.className).toBe("tb-pdf-detail");
  expect(detail!.width).toBeCloseTo(detail!.cssWidth * ratio, -1);
  expect(detail!.height).toBeCloseTo(detail!.cssHeight * ratio, -1);
  // It reaches past the view on the left, top and right.
  expect(detail!.x).toBeLessThan(900);
  expect(detail!.y).toBeLessThan(1400);
  expect(detail!.x + detail!.cssWidth).toBeGreaterThan(900 + 900);
  expect(detail!.red).toBeGreaterThan(0);
});

test("detail_ShouldBeDrawnAgainWhereTheViewIs_WhenScrolledPastIt", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 10 });
  await scrollToDetail(page, 900, 1400);
  const [, before] = await canvases(page);

  await scrollPageTo(page, 4000, 5000);

  await expect.poll(async () => (await canvases(page))[1]?.x).toBeGreaterThan(before!.x + before!.cssWidth);
  await expect(viewer.pageElement().locator(".tb-pdf-detail")).toHaveCount(1);
});

test("detail_ShouldStay_WhenScrolledWithinItsMargin", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 10 });
  await scrollToDetail(page, 900, 1400);
  await viewer.pageElement().locator(".tb-pdf-detail").evaluate((canvas) => { canvas.dataset.first = ""; });

  await scrollPageTo(page, 950, 1450);
  // Longer than scrolling has to rest before a detail would be drawn again.
  await page.waitForTimeout(400);

  await expect(viewer.pageElement().locator(".tb-pdf-detail[data-first]")).toHaveCount(1);
});

test("detail_ShouldStay_WhenScrolledWithinItsMarginAtThePagesFractionalEdge", async ({ page }) => {
  // At 999%, the page is 7912.08 pixels tall, so its bottom edge falls between two pixels.
  const viewer = await openViewer(page, { initialZoom: 9.99 });
  const bottom = 7912 - 600;
  await scrollToDetail(page, 900, bottom);
  await viewer.pageElement().locator(".tb-pdf-detail").evaluate((canvas) => { canvas.dataset.first = ""; });

  await scrollPageTo(page, 950, bottom);
  await page.waitForTimeout(400);

  await expect(viewer.pageElement().locator(".tb-pdf-detail[data-first]")).toHaveCount(1);
});

test("viewer_ShouldStayBusyUntilThePartInViewIsSharp_WhenAPageTooBigForOneSharpCanvasIsPainted", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  await viewer.setZoom(10);
  await expect(viewer.pageElement()).toHaveAttribute("data-render-scale", /^1[0-9]/);
  await expect(viewer.host).not.toHaveAttribute("data-busy");

  expect(await viewer.pageElement().locator(".tb-pdf-detail").count()).toBe(1);
});

test("detail_ShouldCountInTheCanvasBytes_WhenDrawn", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 10 });
  await scrollToDetail(page, 900, 1400);

  const held = (await canvases(page)).reduce((total, { width, height }) => total + width * height * 4, 0);

  expect(Number(await viewer.host.getAttribute("data-canvas-bytes"))).toBeGreaterThanOrEqual(held);
});

test("detail_ShouldNotBeDrawn_WhenThePageFitsOneSharpCanvas", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 2 });
  await scrollPageTo(page, 100, 100);
  // Longer than scrolling has to rest before a detail would start.
  await page.waitForTimeout(400);

  await expect(viewer.host).not.toHaveAttribute("data-busy");
  await expect(viewer.pageElement().locator(".tb-pdf-detail")).toHaveCount(0);
});

test("detail_ShouldGoAwayAtOnce_WhenTheZoomChanges", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 10 });
  await scrollToDetail(page, 900, 1400);

  // Checked as the page takes its new size, before it's painted again, when a detail left in place would be misplaced.
  const left = await viewer.host.evaluate((element: PdfViewerElement) => {
    void element.setZoom(1);
    return element.querySelectorAll(".tb-pdf-detail").length;
  });

  expect(left).toBe(0);
});
