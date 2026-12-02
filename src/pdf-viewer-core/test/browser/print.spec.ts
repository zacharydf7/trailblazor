import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer, Viewer } from "./support.js";

/** What the page held at the moment the print dialog would have opened. */
interface Printed {
  images: [number, number][];
  printing: boolean;
  pageRule: string | undefined;
  viewerDisplay: string;
  printDisplay: string;
}

/**
 * Stands in for the print dialog, which tests can't drive: each call records what print would show.
 */
async function stubPrint(page: Page): Promise<() => Promise<Printed[]>> {
  await page.evaluate(() => {
    const printed: unknown[] = [];
    Object.assign(window, { printed });
    window.print = () => {
      const container = document.querySelector(".tb-pdf-print");
      printed.push({
        images: [...document.querySelectorAll<HTMLImageElement>(".tb-pdf-print__page img")]
          .map((image) => [image.naturalWidth, image.naturalHeight]),
        printing: document.documentElement.hasAttribute("data-tb-pdf-printing"),
        pageRule: document.adoptedStyleSheets.flatMap((sheet) => [...sheet.cssRules])
          .map((rule) => rule.cssText).find((text) => text.startsWith("@page")),
        viewerDisplay: getComputedStyle(document.querySelector("tb-pdf-viewer")!).display,
        printDisplay: container === null ? "absent" : getComputedStyle(container).display,
      });
    };
  });
  return () => page.evaluate(() => (window as unknown as { printed: Printed[] }).printed);
}

/** The one print a test expects. */
async function printedOnce(printed: () => Promise<Printed[]>): Promise<Printed> {
  const all = await printed();
  expect(all).toHaveLength(1);
  return all[0]!;
}

function print(viewer: Viewer): Promise<void> {
  return viewer.host.evaluate((element: PdfViewerElement) => element.print());
}

test("print_ShouldDrawEveryPageAsDisplayed_WhenTheDialogOpens", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.setRotation(90);
  const printed = await stubPrint(page);

  await print(viewer);

  const only = await printedOnce(printed);
  expect(only.images).toEqual([[1650, 1275], [1650, 1275], [1650, 1275]]);
  expect(only.printing).toBe(true);
  expect(only.pageRule).toContain("size: 792pt 612pt");
});

test("print_ShouldShowOnlyThePageImages_WhenPrintMediaApplies", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  const printed = await stubPrint(page);
  await page.emulateMedia({ media: "print" });

  await print(viewer);

  const only = await printedOnce(printed);
  expect([only.viewerDisplay, only.printDisplay]).toEqual(["none", "block"]);
});

test("print_ShouldFetchAndPrintEveryPage_WhenTheDocumentLoadedInRanges", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "range-large");
  const printed = await stubPrint(page);

  await print(viewer);

  const only = await printedOnce(printed);
  expect(only.images).toHaveLength(40);
});

test("print_ShouldLeaveNothingBehind_WhenTheDialogCloses", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await stubPrint(page);

  await print(viewer);

  expect(await page.evaluate(() => ({
    container: document.querySelector(".tb-pdf-print") !== null,
    printing: document.documentElement.hasAttribute("data-tb-pdf-printing"),
    sheets: document.adoptedStyleSheets.length,
  }))).toEqual({ container: false, printing: false, sheets: 0 });
  await expect(page.locator(".tb-pdf-print")).toHaveCount(0);
});

test("print_ShouldPrintOnce_WhenCalledAgainWhilePreparing", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  const printed = await stubPrint(page);

  await viewer.host.evaluate((element: PdfViewerElement) => Promise.all([element.print(), element.print()]));

  expect(await printed()).toHaveLength(1);
});

test("print_ShouldStopWithoutPrinting_WhenTheDocumentClosesWhilePreparing", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  const printed = await stubPrint(page);

  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const printing = element.print();
    await element.close();
    await printing;
  });

  expect(await printed()).toHaveLength(0);
  await expect(page.locator(".tb-pdf-print")).toHaveCount(0);
});

test("print_ShouldWaitForTheDialog_WhenPrintReturnsBeforeItCloses", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  // As on iOS: print returns at once, and the dialog closes later.
  await page.evaluate(() => {
    window.print = () => {
      window.dispatchEvent(new Event("beforeprint"));
      setTimeout(() => {
        Object.assign(window, { imagesAtClose: document.querySelectorAll(".tb-pdf-print__page img").length });
        window.dispatchEvent(new Event("afterprint"));
      }, 200);
    };
  });

  await print(viewer);

  expect(await page.evaluate(() => (window as unknown as { imagesAtClose: number }).imagesAtClose)).toBe(3);
  await expect(page.locator(".tb-pdf-print")).toHaveCount(0);
});

test("print_ShouldReject_WhenNoDocumentIsOpen", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  const message = await viewer.host.evaluate((element: PdfViewerElement) =>
    element.print().then(() => "resolved", (error: Error) => error.message));

  expect(message).toBe("No document is open.");
});
