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

test("thumbnail_ShouldTurnWithTheRotationSetForThePage_WhenOneIsSetOrCleared", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const sizes = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const size = async () => {
      const image = new Image();
      image.src = await element.thumbnail(1, 120);
      await image.decode();
      return { width: image.naturalWidth / devicePixelRatio, height: image.naturalHeight / devicePixelRatio };
    };
    const before = await size();
    await element.setPageRotation(1, 90);
    const turned = await size();
    await element.setPageRotation(1, null);
    return { before, turned, after: await size() };
  });

  expect(sizes.turned.width).toBeCloseTo(120, 0);
  // The canvas's pixel size is a whole number, so the height can be up to a pixel short.
  expect(Math.abs(sizes.turned.height - 120 * 612 / 792)).toBeLessThan(1);
  expect(sizes.after).toEqual(sizes.before);
});

test("thumbnail_ShouldMatchTheRotationSetForThePage_WhenOneWasSetWhileItWasDrawn", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const wrong = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const portrait = async (url: Promise<string>) => {
      const image = new Image();
      image.src = await url;
      await image.decode();
      return image.naturalWidth < image.naturalHeight;
    };
    const failures: string[] = [];
    // Each width is drawn afresh, and the rotation lands a few more microtasks into the drawing each time.
    for (let delay = 0; delay < 12; delay++) {
      const width = 100 + delay;
      const drawing = element.thumbnail(1, width);
      for (let tick = 0; tick < delay; tick++) {
        await Promise.resolve();
      }
      await element.setPageRotation(1, 90);
      await drawing;
      if (await portrait(element.thumbnail(1, width))) {
        failures.push(`${delay}: upright with the rotation set`);
      }
      await element.setPageRotation(1, null);
      if (!(await portrait(element.thumbnail(1, width)))) {
        failures.push(`${delay}: turned with the rotation cleared`);
      }
    }
    return failures;
  });

  expect(wrong).toEqual([]);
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
