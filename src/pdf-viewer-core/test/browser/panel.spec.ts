import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer } from "./support.js";

test("getOutline_ShouldGiveTheTreeWithEachEntrysPage_WhenTheDocumentHasOne", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "outline");

  const outline = await viewer.host.evaluate((element: PdfViewerElement) => element.getOutline());

  expect(outline).toEqual([
    { title: "Chapter 1", page: 1, items: [{ title: "Section 1.1", page: 2, items: [] }] },
    { title: "Chapter 2", page: 3, items: [] },
    { title: "Trail map", page: null, items: [] },
  ]);
});

test("getOutline_ShouldBeEmpty_WhenTheDocumentHasNone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  expect(await viewer.host.evaluate((element: PdfViewerElement) => element.getOutline())).toEqual([]);
});

test("thumbnail_ShouldBeAnImageOfThePageAtTheWidth_WhenAsked", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const size = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const url = await element.thumbnail(1, 120);
    const image = new Image();
    image.src = url;
    await image.decode();
    return { width: image.naturalWidth / devicePixelRatio, height: image.naturalHeight / devicePixelRatio };
  });

  expect(size.width).toBeCloseTo(120, 0);
  expect(size.height).toBeCloseTo(120 * 792 / 612, 0);
});

test("thumbnail_ShouldBeDrawnOnce_WhenAskedAgainForTheSamePageAndWidth", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const [first, again, other] = await viewer.host.evaluate((element: PdfViewerElement) =>
    Promise.all([element.thumbnail(2, 120), element.thumbnail(2, 120), element.thumbnail(2, 80)]));

  expect(again).toBe(first);
  expect(other).not.toBe(first);
});

test("thumbnail_ShouldShowThePageAsTheDocumentHasIt_WhenTheViewIsRotated", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.setRotation(90);

  const landscape = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const image = new Image();
    image.src = await element.thumbnail(1, 120);
    await image.decode();
    return image.naturalWidth > image.naturalHeight;
  });

  expect(landscape).toBe(false);
});

test("thumbnail_ShouldIgnoreARotationSetForThePage_WhenDrawn", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const landscape = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    await element.setPageRotation(1, 90);
    const image = new Image();
    image.src = await element.thumbnail(1, 120);
    await image.decode();
    return image.naturalWidth > image.naturalHeight;
  });

  expect(landscape).toBe(false);
});

test("thumbnail_ShouldReject_WhenThePageIsntThere", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const message = await viewer.host.evaluate((element: PdfViewerElement) =>
    element.thumbnail(4, 120).then(() => "resolved", (error: Error) => error.message));

  expect(message).toBe("There's no page 4: pages run from 1 to 3.");
});

test("thumbnail_ShouldBeReleased_WhenTheDocumentCloses", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  const url = await viewer.host.evaluate((element: PdfViewerElement) => element.thumbnail(1, 120));

  await viewer.host.evaluate((element: PdfViewerElement) => element.close());

  const fetched = await page.evaluate((address) => fetch(address).then(() => true, () => false), url);
  expect(fetched).toBe(false);
});
