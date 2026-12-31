import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { ViewerOptions } from "../../src/viewer-options.js";
import type { Viewer } from "./support.js";
import { openViewer } from "./support.js";

const rect = { x: 100, y: 100, width: 200, height: 100 };

/** Opens letter.pdf with the draw tool on and the regions "a" and "b", one above the other. */
async function openForDrawing(page: Page, options: ViewerOptions = {}): Promise<Viewer> {
  const viewer = await openViewer(page, { initialZoom: 1, ...options });
  await viewer.addRegion({ id: "a", page: 1, rect });
  await viewer.addRegion({ id: "b", page: 1, rect: { ...rect, y: 250 } });
  await viewer.setTool("draw-rect");
  return viewer;
}

/** Records the keys that reach the page around the viewer. */
async function recordPageKeys(page: Page): Promise<() => Promise<string[]>> {
  await page.evaluate(() => {
    const keys = (window as unknown as { pageKeys: string[] }).pageKeys = [];
    document.addEventListener("keydown", ({ key }) => (keys as string[]).push(key));
  });
  return () => page.evaluate(() => (window as unknown as { pageKeys: string[] }).pageKeys);
}

for (const drawOverRegions of [false, true]) {
  const when = drawOverRegions ? "DrawToolDrawsOverRegions" : "DrawToolIsActive";

  for (const key of ["Space", "Enter"]) {
    test(`${key.toLowerCase()}Key_ShouldSelectFocusedRegionAndKeepTheTool_When${when}`, async ({ page }) => {
      const viewer = await openForDrawing(page, { drawOverRegions });
      const pageKeys = await recordPageKeys(page);
      await viewer.region("a").focus();
      await page.keyboard.press("ArrowDown");

      await page.keyboard.press(key);

      await expect(viewer.host).toHaveAttribute("data-selected-region", "b");
      await expect(viewer.host).toHaveAttribute("data-tool", "draw-rect");
      await expect(page.locator("[data-handle]")).toHaveCount(0);
      expect(await pageKeys()).toEqual([]);
    });
  }

  test(`escapeKey_ShouldClearSelectionAndThenReachThePage_When${when}`, async ({ page }) => {
    const viewer = await openForDrawing(page, { drawOverRegions });
    const pageKeys = await recordPageKeys(page);
    await viewer.region("a").focus();
    await page.keyboard.press("Enter");

    await page.keyboard.press("Escape");

    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    expect(await pageKeys()).toEqual([]);
    await page.keyboard.press("Escape");
    expect(await pageKeys()).toEqual(["Escape"]);
  });

  test(`deleteKey_ShouldAskAndRemoveFocusedRegion_When${when}`, async ({ page }) => {
    const viewer = await openForDrawing(page, { drawOverRegions });
    const pageKeys = await recordPageKeys(page);
    const requests = await viewer.recordEvents("tb-pdf-delete-requested");
    await viewer.region("a").focus();

    await page.keyboard.press("Delete");

    await expect(viewer.region("a")).toHaveCount(0);
    await expect(viewer.region("b")).toBeFocused();
    expect((await requests()).map(({ region }) => region.id)).toEqual(["a"]);
    expect(await pageKeys()).toEqual([]);
  });

  test(`arrowKey_ShouldSelectNextRegion_WhenSelectOnFocusIsOnAnd${when}`, async ({ page }) => {
    const viewer = await openForDrawing(page, { drawOverRegions, selectOnFocus: true });
    await viewer.region("a").focus();

    await page.keyboard.press("ArrowDown");

    await expect(viewer.host).toHaveAttribute("data-selected-region", "b");
  });
}

test("heldEscape_ShouldCancelTheDrawingAndKeepTheSelection_WhenPointerIsDrawing", async ({ page }) => {
  const viewer = await openForDrawing(page);
  await viewer.region("a").focus();
  await page.keyboard.press("Enter");
  const from = await viewer.pagePoint(0.6, 0.6);
  await page.mouse.move(from.x, from.y);
  await page.mouse.down();
  await page.mouse.move(from.x + 60, from.y + 60, { steps: 3 });
  await expect(page.locator("[data-draft]")).toHaveCount(1);

  await page.keyboard.down("Escape");
  await page.keyboard.down("Escape");
  await page.keyboard.up("Escape");
  await page.mouse.up();

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await expect(page.locator("[data-region-id]")).toHaveCount(2);
  await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
});

test("keys_ShouldLeaveTheRegionsAndTheDrawingAlone_WhenAClickSetTheFirstCorner", async ({ page }) => {
  const viewer = await openForDrawing(page, { selectOnFocus: true });
  const a = await viewer.region("a").boundingBox();
  await page.mouse.click(a!.x + a!.width / 2, a!.y + a!.height / 2);
  const corner = await viewer.pagePoint(0.6, 0.6);
  await page.mouse.click(corner.x, corner.y);
  await page.mouse.move(corner.x + 60, corner.y + 60);
  await expect(viewer.region("a")).toBeFocused();

  for (const key of ["Delete", "Enter", "Alt+ArrowRight", "ArrowDown"]) {
    await page.keyboard.press(key);
  }

  await expect(viewer.region("b")).toBeFocused();
  await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  await page.mouse.click(corner.x + 60, corner.y + 60);
  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await expect(page.locator("[data-region-id]")).toHaveCount(3);
});

test("keys_ShouldActOnlyOnTheDrawing_WhenARegionHasFocusDuringKeyboardDrawing", async ({ page }) => {
  const viewer = await openForDrawing(page, { selectOnFocus: true });
  await viewer.host.evaluate((element: PdfViewerElement) => element.startKeyboardDraw());
  await viewer.region("a").focus();

  await page.keyboard.press("Space");
  await page.keyboard.press("Delete");
  await expect(page.locator("[data-draft]")).toHaveCount(1);
  await page.keyboard.down("Enter");
  await page.keyboard.down("Enter");
  await page.keyboard.up("Enter");

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await expect(page.locator("[data-region-id]")).toHaveCount(3);
  await expect(viewer.host).toHaveAttribute("data-selected-region", "");
});
