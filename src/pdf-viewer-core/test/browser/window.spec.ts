import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { attachWithButton, type BridgeWindow, fixtureUrl, fullScreenCalls, openViewer, Viewer } from "./support.js";

// A dock panel can move a viewer into a browser window of its own, as the library's pop-out does.

/** Moves the viewer into a new window of the same origin, with the page's stylesheets, and returns that window. */
async function moveToWindow(page: Page): Promise<Page> {
  const [other] = await Promise.all([
    page.waitForEvent("popup"),
    page.evaluate(() => {
      const view = window.open("", "", "width=500,height=700")!;
      view.document.open();
      view.document.write("<!DOCTYPE html><html><head></head><body style=\"margin: 0; height: 100vh\"></body></html>");
      view.document.close();
      for (const sheet of document.querySelectorAll("link[rel=stylesheet], style")) {
        view.document.head.append(sheet.cloneNode(true));
      }
      view.document.body.append(document.querySelector("tb-pdf-viewer")!);
    }),
  ]);
  await other.waitForLoadState();
  return other;
}

/** The families of the fonts pdf.js has loaded into a window's document. */
function fontFamilies(target: Page): Promise<string[]> {
  return target.evaluate(() => [...document.fonts].map((face) => face.family.replace(/"/g, ""))
    .filter((family) => family.startsWith("g_")).sort());
}

/** What a window's `ink` function measures of the red ink in an image. */
interface Ink {
  /** The ink's width as a share of the image's. */
  share: number;
  /** How much of the ink's bounding box is red. */
  fill: number;
}

type InkWindow = { ink(image: HTMLImageElement): Ink };

/**
 * Gives the window an `ink` function. The embedded font's squares and triangles fill about 0.6 of their box, and the
 * letters or boxes of a font standing in for it fill far less.
 */
async function measureInk(target: Page): Promise<void> {
  await target.evaluate(() => {
    Object.assign(window, {
      ink(image: HTMLImageElement): Ink {
        const canvas = document.createElement("canvas");
        canvas.width = image.naturalWidth;
        canvas.height = image.naturalHeight;
        const context = canvas.getContext("2d")!;
        context.drawImage(image, 0, 0);
        const { data, width, height } = context.getImageData(0, 0, canvas.width, canvas.height);
        let [left, top, right, bottom, count] = [width, height, -1, -1, 0];
        for (let offset = 0; offset < width * height * 4; offset += 4) {
          if (data[offset]! > 200 && data[offset + 1]! < 60 && data[offset + 2]! < 60) {
            const x = (offset / 4) % width;
            const y = Math.floor(offset / 4 / width);
            [left, top, right, bottom] = [Math.min(left, x), Math.min(top, y), Math.max(right, x), Math.max(bottom, y)];
            count++;
          }
        }
        return { share: (right - left + 1) / width, fill: count / ((right - left + 1) * (bottom - top + 1)) };
      },
    });
  });
}

/** The red ink of the viewer's thumbnails of the embedded-font fixture's first three pages. */
async function thumbnailInks(target: Page): Promise<Ink[]> {
  await measureInk(target);
  return target.locator("tb-pdf-viewer").evaluate(async (element: PdfViewerElement) => {
    const inks: Ink[] = [];
    for (const pageNumber of [1, 2, 3]) {
      const image = new Image();
      image.src = await element.thumbnail(pageNumber, 306);
      await image.decode();
      inks.push((window as unknown as InkWindow).ink(image));
    }
    return inks;
  });
}

/**
 * Expects the embedded-font fixture's first three pages: its text, plain, blended, and masked down to the first two
 * glyphs, which are 70 of the page's 612 units wide where all four are 150.
 */
function expectTextInk(inks: Ink[]): void {
  [150, 150, 70].forEach((width, index) => {
    expect(inks[index]!.fill, `page ${index + 1}`).toBeGreaterThan(0.45);
    expect(inks[index]!.share, `page ${index + 1}`).toBeCloseTo(width / 612, 2);
  });
}

test("viewer_ShouldFitItsNewWindow_WhenMovedThereAndResized", async ({ page }) => {
  await openViewer(page, { initialZoom: "fit-width" });
  const other = await moveToWindow(page);
  const firstPage = other.locator(".tb-pdf-page").first();
  await expect(firstPage).toHaveAttribute("data-page-state", "rendered");

  await other.setViewportSize({ width: 500, height: 700 });
  await expect.poll(async () => (await firstPage.boundingBox())?.width ?? 0).toBeLessThanOrEqual(500);
  const narrow = (await firstPage.boundingBox())!.width;
  await other.setViewportSize({ width: 900, height: 700 });

  // Fit width follows the new window's size, which only an observer in that window hears of.
  await expect.poll(async () => (await firstPage.boundingBox())!.width).toBeGreaterThan(narrow + 200);
});

test("fullScreen_ShouldBeOff_WhenTheViewerLeavesTheWindowItFills", async ({ page, browserName }) => {
  test.skip(browserName !== "firefox", "Headless Chromium and WebKit refuse in a window that a page opened.");
  const viewer = await openViewer(page, { initialZoom: 1 });
  await attachWithButton(viewer);
  const other = await moveToWindow(page);
  // A browser allows full screen only for a click in the viewer's own window.
  await other.evaluate(() => {
    const button = document.createElement("button");
    button.textContent = "Fill here";
    button.style.cssText = "position: fixed; inset: 0 auto auto 0; z-index: 1000";
    button.onclick = () => (window.opener as BridgeWindow).bridge.setFullScreen(true);
    document.body.append(button);
  });
  await other.getByText("Fill here").click();
  await expect(other.locator("tb-pdf-viewer")).toHaveAttribute("data-full-screen", "true");

  // As a dock panel does when the user closes its window.
  await other.evaluate(() =>
    (window.opener as Window).document.body.append(document.querySelector("tb-pdf-viewer")!));

  await expect(viewer.host).toHaveAttribute("data-full-screen", "false");
  expect(await fullScreenCalls(viewer))
    .toEqual([["NotifyFullScreenChanged", { on: true }], ["NotifyFullScreenChanged", { on: false }]]);
});

test("viewer_ShouldMoveTheDocumentsFontsToItsNewWindow_WhenMovedThere", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "embedded-font");
  const loaded = await fontFamilies(page);
  // pdf.js names a document's embedded fonts g_<document>_f<n>.
  expect(loaded.some((family) => /^g_d\d+_f\d+$/.test(family))).toBe(true);

  const other = await moveToWindow(page);

  // Drawing more pages there may load more fonts there.
  expect(await fontFamilies(other)).toEqual(expect.arrayContaining(loaded));
  expect(await fontFamilies(page)).toEqual([]);
});

test("viewer_ShouldLoadTheDocumentsLaterFontsInItsNewWindow_WhenMovedThere", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "embedded-font");
  const loaded = await fontFamilies(page);
  const other = await moveToWindow(page);

  // Only the last page uses Courier, which pdf.js loads from the device once the page is drawn.
  await other.locator("tb-pdf-viewer").evaluate((element: PdfViewerElement) => element.goToPage(4));
  await expect(new Viewer(other).pageElement(4)).toHaveAttribute("data-page-state", "rendered");

  expect((await fontFamilies(other)).length).toBeGreaterThan(loaded.length);
  expect(await fontFamilies(page)).toEqual([]);
});

test("viewer_ShouldLoadTheDocumentsFontsInItsNewWindow_WhenMovedWhileOpening", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 });
  // Holds the document's file back until the viewer has moved, so that pdf.js is loading it meanwhile.
  let release!: () => void;
  const moved = new Promise<void>((resolve) => { release = resolve; });
  const requested = new Promise<void>((resolve) => {
    void page.route("**/embedded-font.pdf", async (route) => {
      resolve();
      await moved;
      await route.continue();
    });
  });
  await page.evaluate((url) => {
    void document.querySelector<PdfViewerElement>("tb-pdf-viewer")!.open({ kind: "url", url });
  }, fixtureUrl("embedded-font"));
  await requested;

  const other = await moveToWindow(page);
  release();

  const viewer = new Viewer(other);
  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  await expect(viewer.pageElement(1)).toHaveAttribute("data-page-state", "rendered");
  expect((await fontFamilies(other)).some((family) => /_f\d+$/.test(family))).toBe(true);
  expect(await fontFamilies(page)).toEqual([]);
  expectTextInk(await thumbnailInks(other));
});

test("thumbnail_ShouldDrawWithTheDocumentsFontsAndMasks_WhenTheViewerMovedToAnotherWindow", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "embedded-font");
  const other = await moveToWindow(page);

  expectTextInk(await thumbnailInks(other));
});

test("print_ShouldDrawWithTheDocumentsFontsAndMasksInTheViewersWindow_WhenTheViewerMovedThere", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "embedded-font");
  const other = await moveToWindow(page);
  // Stands in for the print dialog, which tests can't drive, in each window.
  for (const target of [page, other]) {
    await measureInk(target);
    await target.evaluate(() => {
      const printed: Ink[][] = [];
      Object.assign(window, { printed });
      window.print = () => printed.push([...document.querySelectorAll<HTMLImageElement>(".tb-pdf-print__page img")]
        .slice(0, 3).map((image) => (window as unknown as InkWindow).ink(image)));
    });
  }
  const printed = (target: Page) => target.evaluate(() => (window as unknown as { printed: Ink[][] }).printed);

  await other.locator("tb-pdf-viewer").evaluate((element: PdfViewerElement) => element.print());

  expect(await printed(page)).toEqual([]);
  const [inks] = await printed(other);
  expectTextInk(inks!);
});

test("viewer_ShouldDrawWithTheDocumentsFonts_WhenMovedBackFromAnotherWindow", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "embedded-font");
  const other = await moveToWindow(page);
  const loaded = await fontFamilies(other);

  await other.evaluate(() => (window.opener as Window).document.body.append(document.querySelector("tb-pdf-viewer")!));

  expect(await fontFamilies(page)).toEqual(expect.arrayContaining(loaded));
  expect(await fontFamilies(other)).toEqual([]);
  expectTextInk(await thumbnailInks(page));
});

test("noteText_ShouldHide_WhenEscapeIsPressedAfterTheViewerMovedToAnotherWindow", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "notes");
  const other = await moveToWindow(page);
  const note = new Viewer(other).pageElement(1).locator(".tb-pdf-note").nth(2);
  const text = note.locator(".tb-pdf-note__text");
  await note.click();
  await expect(text).toBeVisible();

  await note.press("Escape");

  await expect(text).toBeHidden();
});

test("pageLink_ShouldKeepFocusInTheViewer_WhenEnterIsPressedAfterTheViewerMovedToAnotherWindow", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "links");
  const other = await moveToWindow(page);

  await other.getByRole("link", { name: "Go to page 2" }).first().press("Enter");

  await expect(other.locator("tb-pdf-viewer")).toHaveAttribute("data-current-page", "2");
  await expect(other.locator(".tb-pdf-viewport")).toBeFocused();
});
