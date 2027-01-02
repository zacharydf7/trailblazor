import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { ViewerOptions } from "../../src/viewer-options.js";
import { openViewer, serveDamagedLetter, Viewer } from "./support.js";

const layouts = ["continuous", "single-page"] as const;
const letter = { width: 612, height: 792 };

/** Opens a document of two pages whose second can't be loaded. */
async function openDamaged(page: Page, options: ViewerOptions): Promise<Viewer> {
  await serveDamagedLetter(page);
  return openViewer(page, { initialZoom: 1, ...options });
}

const failureOf = (viewer: Viewer, pageNumber: number) =>
  viewer.pageElement(pageNumber).locator("[data-part=page-failed]");
const retryOf = (viewer: Viewer, pageNumber: number) =>
  viewer.pageElement(pageNumber).getByRole("button", { name: "Retry" });

for (const layout of layouts) {
  test.describe(layout, () => {
    test("goToPage_ShouldSayThatThePageCouldNotBeShown_WhenItIsDamaged", async ({ page }) => {
      const viewer = await openDamaged(page, { layout });
      const errors = await viewer.recordEvents("tb-pdf-error");
      const changes = await viewer.recordEvents("tb-pdf-page-change");

      await viewer.host.evaluate((element: PdfViewerElement) => element.turnPage(true));

      await expect(failureOf(viewer, 2)).toContainText("Page 2 couldn't be shown.");
      await expect(viewer.host).toHaveAttribute("data-current-page", "2");
      await expect(viewer.host).not.toHaveAttribute("data-busy");
      await expect(viewer.pageElement(2)).toHaveAttribute("data-page-state", "error");
      expect(await viewer.pageElement(2).boundingBox()).toMatchObject(letter);
      expect(await changes()).toEqual([{ page: 2 }]);
      await expect(page.locator(".tb-pdf-announcer")).toHaveText("Page 2 couldn't be shown.");
      // The continuous layout fetched page 2 before the test listened, while it was only near the view.
      if (layout === "single-page") {
        expect(await errors()).toMatchObject([{ code: "page", documentFailed: false }]);
      }

      // The keys work only while focus is in the viewer.
      await retryOf(viewer, 2).focus();
      await viewer.host.evaluate((element: PdfViewerElement) => element.turnPage(false));

      await viewer.waitForPage(1);
      await expect(viewer.host).toHaveAttribute("data-current-page", "1");
      expect(await viewer.host.evaluate((element) => element.contains(document.activeElement))).toBe(true);
    });

    test("retry_ShouldShowThePage_WhenTheConnectionIsBack", async ({ page }) => {
      const viewer = await openViewer(page, { layout, initialZoom: 1 }, "range-large");
      await expect(viewer.host).not.toHaveAttribute("data-busy");
      await page.route("**/range-large.pdf", (route) => route.abort("internetdisconnected"));
      void viewer.goToPage(20);
      const retry = retryOf(viewer, 20);
      await expect(retry).toBeVisible({ timeout: 15_000 });

      await retry.focus();
      await page.keyboard.press("Enter");

      await expect(retry).toBeHidden();
      await expect(page.locator(".tb-pdf-viewport")).toBeFocused();
      await expect(retry).toBeVisible({ timeout: 15_000 });
      await page.unroute("**/range-large.pdf");
      await retry.click();
      // Retry asks for the missing parts first. Otherwise this page would wait for one beside it to give up on them.
      await expect(viewer.pageElement(20)).toHaveAttribute("data-page-state", "rendered", { timeout: 3_000 });
      await expect(failureOf(viewer, 20)).toHaveCount(0);
      await expect(viewer.host).not.toHaveAttribute("data-busy");
      await expect(viewer.host).toHaveAttribute("data-current-page", "20");
    });
  });
}

test("open_ShouldSayThatThePageCouldNotBeShown_WhenItCannotBePainted", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await page.evaluate(() => {
    const width = Object.getOwnPropertyDescriptor(HTMLCanvasElement.prototype, "width")!;
    const shared = window as unknown as { allowCanvases: () => void };
    shared.allowCanvases = () => Object.defineProperty(HTMLCanvasElement.prototype, "width", width);
    Object.defineProperty(HTMLCanvasElement.prototype, "width", {
      ...width,
      set() {
        throw new Error("Canvas refused.");
      },
    });
  });
  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.configure({ layout: "single-page", initialZoom: 1 });
    void element.open({ kind: "url", url: "/tests/PdfViewerFixtures/letter.pdf" });
  });
  await expect(failureOf(viewer, 1)).toContainText("Page 1 couldn't be shown.");
  await expect(page.locator(".tb-pdf-announcer")).toHaveText("Page 1 couldn't be shown.");
  await viewer.keepDrawnRegionsAsDrafts();
  await viewer.setTool("draw-rect");
  await page.evaluate(() => (window as unknown as { allowCanvases: () => void }).allowCanvases());

  // The draw tool takes every other press on the page.
  await retryOf(viewer, 1).click();

  await viewer.waitForPage(1);
  await expect(failureOf(viewer, 1)).toHaveCount(0);
  await expect(viewer.drafts).toHaveCount(0);
});

test("spread_ShouldKeepTheFailedPageBesideTheOther_WhenOneCannotLoad", async ({ page }) => {
  const viewer = await openDamaged(page, { layout: "single-page", spread: "pairs", initialZoom: 0.5 });

  await expect(failureOf(viewer, 2)).toBeVisible();
  const [first, second] = [await viewer.pageElement(1).boundingBox(), await viewer.pageElement(2).boundingBox()];
  expect(second).toMatchObject({ y: first!.y, width: first!.width, height: first!.height });
  expect(second!.x).toBeCloseTo(first!.x + first!.width + 8, 0);

  await viewer.host.evaluate((element: PdfViewerElement) => element.turnPage(true));

  await expect(viewer.host).toHaveAttribute("data-current-page", "2");
  await viewer.waitForPage(1);
  await expect(failureOf(viewer, 2)).toBeVisible();
});

test("open_ShouldFailTheDocument_WhenThePageItOpensOnCannotLoad", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await serveDamagedLetter(page);

  await viewer.host.evaluate((element: PdfViewerElement) => {
    void element.open({ kind: "url", url: "/tests/PdfViewerFixtures/letter.pdf" }, 2);
  });

  await expect(viewer.host).toHaveAttribute("data-document-state", "error");
});

test("open_ShouldKeepTheDocumentOpen_WhenThePageItOpensOnCannotLoadButTheOneBesideItCan", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  // A document opened before this one, on a page this one doesn't have.
  await viewer.open("range-large", 7);
  await serveDamagedLetter(page);

  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.configure({ layout: "single-page", spread: "pairs" });
    void element.open({ kind: "url", url: "/tests/PdfViewerFixtures/letter.pdf" }, 2);
  });

  await expect(failureOf(viewer, 2)).toBeVisible();
  await viewer.waitForPage(1);
  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
});

test("setLayout_ShouldKeepTheDocumentOpen_WhenTheCurrentPageCannotLoad", async ({ page }) => {
  const viewer = await openDamaged(page, { layout: "single-page" });
  await viewer.goToPage(2);

  await viewer.host.evaluate((element: PdfViewerElement) => element.setZoom(0.5));
  expect(await viewer.pageElement(2).boundingBox()).toMatchObject({ width: 306, height: 396 });
  await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ layout: "continuous" }));

  await expect(failureOf(viewer, 2)).toBeVisible();
  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  await expect(viewer.host).toHaveAttribute("data-current-page", "2");
  await viewer.waitForPage(1);
  await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ layout: "single-page" }));
  await expect(viewer.pageElement(1)).toHaveCount(0);
  await expect(failureOf(viewer, 2)).toBeVisible();
});

for (const layout of layouts) {
  test(`labels_ShouldWordTheFailedPageAgain_WhenTheyChangeInThe_${layout}_Layout`, async ({ page }) => {
    const viewer = await openDamaged(page, { layout });
    await viewer.goToPage(2);
    await expect(failureOf(viewer, 2)).toBeVisible();

    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.labels = { page: "Seite {0} von {1}", pageFailed: "Seite {0} fehlt.", retry: "Erneut versuchen" };
    });

    await expect(failureOf(viewer, 2)).toHaveText("Seite 2 fehlt.Erneut versuchen");
    await expect(page.getByRole("group", { name: "Seite 2 von 2" })).toBeVisible();
  });
}
