import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { Viewer } from "./support.js";
import { expectRectsClose, openViewer } from "./support.js";

/** Opens letter.pdf at 100% with the draw tool chosen. */
async function openForDrawing(page: Page, layout: "continuous" | "single-page" = "continuous"): Promise<Viewer> {
  const viewer = await openViewer(page, { initialZoom: 1, layout });
  await viewer.waitForPage(1);
  await viewer.setTool("draw-rect");
  return viewer;
}

function startKeyboardDraw(viewer: Viewer): Promise<boolean> {
  return viewer.host.evaluate((element: PdfViewerElement) => element.startKeyboardDraw());
}

const announcer = (page: Page) => page.locator(".tb-pdf-announcer");

test("startKeyboardDraw_ShouldShowARectangleInTheMiddleOfThePagesVisiblePart_WhenTheDrawToolIsChosen",
  async ({ page }) => {
    for (const layout of ["continuous", "single-page"] as const) {
      const viewer = await openForDrawing(page, layout);

      expect(await startKeyboardDraw(viewer)).toBe(true);

      const draft = page.locator("[data-draft]");
      const box = (await draft.boundingBox())!;
      const pageBox = (await viewer.pageElement(1).boundingBox())!;
      const viewBox = (await page.locator(".tb-pdf-viewport").boundingBox())!;
      const top = Math.max(pageBox.y, viewBox.y);
      const bottom = Math.min(pageBox.y + pageBox.height, viewBox.y + viewBox.height);
      // A quarter of the page wide and an eighth of it tall, at the middle of what's in view.
      expect(box.width).toBeCloseTo(612 / 4, 0);
      expect(box.height).toBeCloseTo(792 / 8, 0);
      expect(box.x + box.width / 2).toBeCloseTo(pageBox.x + pageBox.width / 2, 0);
      expect(box.y + box.height / 2).toBeCloseTo((top + bottom) / 2, 0);
      await expect(page.locator(".tb-pdf-viewport")).toBeFocused();
      await expect(announcer(page)).toContainText("Drawing a region on page 1.");
    }
  });

test("keyboardDraw_ShouldMoveAndResizeTheRectangle_WhenArrowKeysArePressed", async ({ page }) => {
  const viewer = await openForDrawing(page);
  await startKeyboardDraw(viewer);
  const draft = page.locator("[data-draft]");
  const start = await viewer.boundsOnPage(draft);

  await page.keyboard.press("ArrowRight");
  await page.keyboard.press("Control+ArrowDown");
  await page.keyboard.press("Shift+ArrowRight");

  expectRectsClose(await viewer.boundsOnPage(draft),
    { x: start.x + 1, y: start.y + 10, width: start.width + 1, height: start.height }, 0.5);
  await expect(announcer(page)).toContainText("New region resized to");
});

test("keyboardDraw_ShouldDrawTheRegion_WhenEnterIsPressed", async ({ page }) => {
  const viewer = await openForDrawing(page);
  const drawn = await viewer.recordEvents("tb-pdf-region-drawn");
  const added = await viewer.recordAdded();
  await startKeyboardDraw(viewer);
  const rect = await viewer.boundsOnPage(page.locator("[data-draft]"));

  await page.keyboard.press("Enter");

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await expect.poll(async () => (await added()).length).toBe(1);
  const [entry] = await added();
  expect(entry!.origin).toBe("user");
  expect(entry!.region.page).toBe(1);
  expectRectsClose(entry!.region.rect, rect, 0.5);
  expect(await drawn()).toHaveLength(1);
  await expect(announcer(page)).toHaveText("Region drawn");
});

test("keyboardDraw_ShouldGoOn_WhenEnterIsStillHeldFromTheButtonThatStartedIt", async ({ page }) => {
  const viewer = await openForDrawing(page);
  await viewer.host.evaluate((element: PdfViewerElement) => {
    const button = document.createElement("button");
    button.addEventListener("click", () => element.startKeyboardDraw());
    element.before(button);
    button.focus();
  });

  await page.keyboard.down("Enter");
  await page.keyboard.down("Enter");
  await page.keyboard.up("Enter");

  await expect(page.locator("[data-draft]")).toHaveCount(1);
  await page.keyboard.press("Enter");
  await expect(page.locator("[data-region-id]")).toHaveCount(1);
});

test("keyboardDraw_ShouldDrawNothing_WhenEscapeIsPressed", async ({ page }) => {
  const viewer = await openForDrawing(page);
  const added = await viewer.recordAdded();
  await startKeyboardDraw(viewer);

  await page.keyboard.press("Escape");
  await page.keyboard.press("Enter");

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await expect(announcer(page)).toHaveText("Drawing canceled");
  expect(await added()).toHaveLength(0);
});

test("keyboardDraw_ShouldBeCanceled_WhenThePointerIsPressedOrFocusLeaves", async ({ page }) => {
  const viewer = await openForDrawing(page);
  const added = await viewer.recordAdded();

  await startKeyboardDraw(viewer);
  await page.mouse.click(2, 2);
  await expect(page.locator("[data-draft]")).toHaveCount(0);

  await startKeyboardDraw(viewer);
  await page.locator(".tb-pdf-viewport").evaluate((element) => element.blur());
  await expect(page.locator("[data-draft]")).toHaveCount(0);

  await page.keyboard.press("Enter");
  expect(await added()).toHaveLength(0);
});

test("keyboardDraw_ShouldBeCanceled_WhenItsPageLeavesOrTheDocumentCloses", async ({ page }) => {
  const viewer = await openForDrawing(page, "single-page");
  const added = await viewer.recordAdded();

  await startKeyboardDraw(viewer);
  await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
  await viewer.waitForPage(2);
  await page.keyboard.press("Enter");
  await expect(page.locator("[data-draft]")).toHaveCount(0);

  await startKeyboardDraw(viewer);
  await viewer.host.evaluate((element: PdfViewerElement) => element.close());
  await page.keyboard.press("Enter");

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  expect(await added()).toHaveLength(0);
});

test("startKeyboardDraw_ShouldDoNothing_WhenTheDrawToolIsntChosenOrTheViewerIsReadOnly", async ({ page }) => {
  const viewer = await openForDrawing(page);

  await viewer.setTool("select");
  expect(await startKeyboardDraw(viewer)).toBe(false);
  await viewer.setTool("draw-rect");
  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.readOnly = true;
  });
  expect(await startKeyboardDraw(viewer)).toBe(false);

  await expect(page.locator("[data-draft]")).toHaveCount(0);
});

test("keyboardDraw_ShouldStop_WhenTheToolChanges", async ({ page }) => {
  const viewer = await openForDrawing(page);
  const added = await viewer.recordAdded();
  await startKeyboardDraw(viewer);

  await viewer.setTool("select");
  await expect(announcer(page)).toHaveText("Drawing canceled");
  await page.locator(".tb-pdf-viewport").focus();
  await page.keyboard.press("Enter");

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  expect(await added()).toHaveLength(0);
});
