import type { Locator } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { manifest, openViewer } from "./support.js";

// The goldens are made on CI's Ubuntu 24.04 runner, and other machines' fonts and rasterizers draw pages differently.
test.skip(!process.env.CI || !process.env.PDF_GOLDENS,
  "Render goldens run only on CI, in jobs that set PDF_GOLDENS; see docs/pdf-viewer/pdfjs-updates.md.");

// One device pixel per CSS pixel, and room for the largest fixture page at 100%.
test.use({ viewport: { width: 1000, height: 1100 }, deviceScaleFactor: 1 });

/**
 * Every page of every fixture has a golden, with these exceptions: the pages of range-large (40) and thousand-pages
 * (1,000) are alike, so only their first has one; encrypted-user needs a password, tagged-pages is only for structure
 * tests, the pages of details, long-outline and right-to-left look like letter's, and the layers specs check the colors
 * of layers, so none of those has one.
 */
const pagesWithGoldens: Record<string, number> = { "range-large": 1, "thousand-pages": 1, "encrypted-user": 0,
  "tagged-pages": 0, details: 0, "long-outline": 0, "right-to-left": 0, layers: 0 };

/**
 * How far a page may drift from its golden: a pixel counts as changed once its color differs by more than the
 * threshold, and the page fails once more than maxDiffPixels have changed.
 */
const tolerance = { threshold: 0.01, maxDiffPixels: 0 };

for (const [fixture, pages] of Object.entries(manifest)) {
  const pageCount = pagesWithGoldens[fixture] ?? pages.length;
  if (pageCount === 0) {
    continue;
  }
  const name = fixture.split("-").map((word) => word[0]!.toUpperCase() + word.slice(1)).join("");

  for (let pageNumber = 1; pageNumber <= pageCount; pageNumber++) {
    test(`page_ShouldMatchItsGolden_WhenGiven${name}Page${pageNumber}`, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1 }, fixture);
      await viewer.host.evaluate((element: PdfViewerElement, value) => element.goToPage(value), pageNumber);
      await viewer.waitForPage(pageNumber);
      await alignToPixelGrid(viewer.host, viewer.pageElement(pageNumber));

      // A busy machine can take longer than the default five seconds to see the page hold still across the two
      // screenshots a comparison takes.
      await expect(viewer.pageElement(pageNumber)).toHaveScreenshot(`${fixture}-${pageNumber}.png`,
        { ...tolerance, animations: "disabled", caret: "hide", scale: "css", timeout: 20_000 });
    });
  }
}

/**
 * Centering can put a page half a pixel off the pixel grid, and its golden would then hold a column of the viewer's
 * background. Nudging the viewer by that fraction keeps each golden to the page alone, wherever the layout puts it.
 */
async function alignToPixelGrid(host: Locator, page: Locator): Promise<void> {
  // An offset rather than a transform, which could give the viewer a layer of its own that the browser resamples.
  await host.evaluate((element: HTMLElement) => element.style.inset = "");
  const box = (await page.boundingBox())!;
  await host.evaluate((element: HTMLElement, [x, y]) => element.style.inset = `${y}px auto auto ${x}px`,
    [Math.floor(box.x) - box.x, Math.floor(box.y) - box.y]);
}
