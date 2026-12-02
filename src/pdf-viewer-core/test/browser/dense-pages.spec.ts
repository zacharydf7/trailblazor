import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { expectRectsClose, manifest, openViewer, Viewer } from "./support.js";

const outer = { x: 100, y: 100, width: 300, height: 300 };
const inner = { x: 200, y: 200, width: 100, height: 100 };

test.describe("border hit area", () => {
  test("press_ShouldReachInnerRegionThroughOuterRegion_WhenPressedOnInnerBorder", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "inner", page: 1, rect: inner });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });

    const box = (await viewer.region("inner").boundingBox())!;
    await page.mouse.click(box.x + 1, box.y + box.height / 2);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "inner");
  });

  test("press_ShouldClearSelection_WhenPressedInsideUnselectedRegion", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.addRegion({ id: "other", page: 1, rect: { x: 450, y: 450, width: 100, height: 100 } });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("other"));

    const center = await viewer.center(viewer.region("outer"));
    await page.mouse.click(center.x, center.y);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });

  test("press_ShouldSelectOuterRegion_WhenPressedOnItsBorder", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });

    const box = (await viewer.region("outer").boundingBox())!;
    await page.mouse.click(box.x + box.width / 2, box.y);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "outer");
  });

  test("selectedRegion_ShouldDragFromInterior_WhenBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("outer"));

    const from = await viewer.center(viewer.region("outer"));
    await viewer.drag(from, { x: from.x + 20, y: from.y + 10 });

    await expect(viewer.region("outer")).toHaveAttribute("data-page-rect", "120,110,300,300");
  });

  test("smallRegion_ShouldCatchPointerAnywhere_WhenBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "small", page: 1, rect: { x: 300, y: 300, width: 20, height: 20 } });

    const center = await viewer.center(viewer.region("small"));
    await page.mouse.click(center.x, center.y);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "small");
  });

  test("unselectableRegion_ShouldIgnorePointerOnBorder_WhenBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "hidden", page: 1, rect: outer, selectable: false });

    const box = (await viewer.region("hidden").boundingBox())!;
    await page.mouse.click(box.x + box.width / 2, box.y);

    await expect(viewer.region("hidden")).toHaveAttribute("aria-selected", "false");
  });

  test("drawTool_ShouldSelectRegionOnBorderAndDrawInsideIt_WhenBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.setTool("draw-rect");

    const box = (await viewer.region("outer").boundingBox())!;
    await viewer.drag({ x: box.x + 60, y: box.y + 60 }, { x: box.x + 120, y: box.y + 120 });
    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await page.mouse.click(box.x + 1, box.y + box.height / 2);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "outer");
    await expect(viewer.region("outer")).toHaveAttribute("data-page-rect", "100,100,300,300");
  });

  test("drawTool_ShouldDraw_WhenPressedJustOutsideRegionAndBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.setTool("draw-rect");

    const box = (await viewer.region("outer").boundingBox())!;
    await viewer.drag({ x: box.x + 60, y: box.y - 3 }, { x: box.x + 120, y: box.y - 60 });

    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });

  test("drawTool_ShouldDraw_WhenPressedSixPixelsInsideRegionAndBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.setTool("draw-rect");

    const box = (await viewer.region("outer").boundingBox())!;
    await viewer.drag({ x: box.x + 60, y: box.y + 6 }, { x: box.x + 120, y: box.y + 60 });

    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });

  test("drawTool_ShouldDrawInsideSelectedRegion_WhenBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.setTool("draw-rect");
    const box = (await viewer.region("outer").boundingBox())!;
    await page.mouse.click(box.x + 1, box.y + box.height / 2);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "outer");

    await viewer.drag({ x: box.x + 60, y: box.y + 60 }, { x: box.x + 120, y: box.y + 120 });

    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await expect(viewer.region("outer")).toHaveAttribute("data-page-rect", "100,100,300,300");
  });

  test("selectTool_ShouldSelectRegion_WhenPressedJustOutsideItAndBorderHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1 });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });

    const box = (await viewer.region("outer").boundingBox())!;
    await page.mouse.click(box.x + 60, box.y - 3);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "outer");
  });

  test("drawTool_ShouldDrawOverExistingBorder_WhenBorderHitAreaAndDrawOverRegionsAreOn", async ({ page }) => {
    const viewer = await openViewer(page, { regionHitArea: "border", initialZoom: 1, drawOverRegions: true });
    await viewer.addRegion({ id: "outer", page: 1, rect: outer });
    await viewer.setTool("draw-rect");

    const box = (await viewer.region("outer").boundingBox())!;
    await viewer.drag({ x: box.x, y: box.y }, { x: box.x + 60, y: box.y + 60 });

    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await expect(viewer.region("outer")).toHaveAttribute("data-page-rect", "100,100,300,300");
  });
});

test.describe("focus after a press", () => {
  test("arrowKey_ShouldMoveRegion_WhenRegionWasClicked", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: outer });

    const center = await viewer.center(viewer.region("a"));
    await page.mouse.click(center.x, center.y);
    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,300,300");
  });

  test("arrowKey_ShouldMoveRegion_WhenHandleWasDragged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: outer });
    await viewer.region("a").click();

    const from = await viewer.center(viewer.handle("se"));
    await viewer.drag(from, { x: from.x + 10, y: from.y });
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,310,300");
    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,310,300");
  });

  test("press_ShouldNotScrollPage_WhenFocusingPartlyVisibleRegion", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 3 });
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 0, y: 0, width: 600, height: 790 } });
    const viewport = page.locator(".tb-pdf-viewport");
    await viewport.evaluate((element) => { element.scrollTop = 500; });
    const before = await viewport.evaluate((element) => element.scrollTop);

    const box = (await viewport.boundingBox())!;
    await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
    expect(await viewport.evaluate((element) => element.scrollTop)).toBe(before);
  });
});

test.describe("Escape during a gesture", () => {
  test("escape_ShouldRestoreRegion_WhenPressedDuringMove", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: outer });
    const events = await viewer.recordUpdated();
    const before = await viewer.boundsOnPage(viewer.region("a"));

    const from = await viewer.center(viewer.region("a"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 50, from.y + 50);
    await page.keyboard.press("Escape");
    await page.mouse.up();

    expectRectsClose(await viewer.boundsOnPage(viewer.region("a")), before, 0.01);
    expect(await events()).toEqual([]);
  });

  test("escape_ShouldDiscardDraft_WhenPressedDuringDraw", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");

    const from = await viewer.pagePoint(0.2, 0.2);
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 80, from.y + 80);
    await expect(page.locator("[data-draft]")).toHaveCount(1);
    await page.keyboard.press("Escape");
    await page.mouse.up();

    await expect(page.locator("[data-draft]")).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
  });
});

test.describe("display coordinates", () => {
  test("region_ShouldUseScreenPosition_WhenPageHasItsOwnRotation", async ({ page }) => {
    const viewer = await openViewer(page, { coordinates: "display", initialZoom: 1 }, "rotate-90");
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 10, y: 20, width: 30, height: 40 } });

    await expect(viewer.pageElement()).toHaveAttribute("data-page-width", "792");
    await expect(viewer.pageElement()).toHaveAttribute("data-page-height", "612");
    expectRectsClose(await viewer.boundsOnPage(viewer.region("a")), { x: 10, y: 20, width: 30, height: 40 }, 0.5);
  });

  test("region_ShouldKeepItsNumbers_WhenPageRotates", async ({ page }) => {
    const viewer = await openViewer(page, { coordinates: "display", initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 10, y: 20, width: 30, height: 40 } });

    await viewer.host.evaluate((element: PdfViewerElement) => element.setPageRotation(1, 90));
    await viewer.waitForPage();

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "10,20,30,40");
    expectRectsClose(await viewer.boundsOnPage(viewer.region("a")), { x: 10, y: 20, width: 30, height: 40 }, 0.5);
  });

  test("region_ShouldIncludeUserUnit_WhenPageHasOne", async ({ page }) => {
    const viewer = await openViewer(page, { coordinates: "display", initialZoom: 1 }, "user-unit");

    await expect(viewer.pageElement()).toHaveAttribute("data-page-width", "800");
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 50, height: 50 } });

    expectRectsClose(await viewer.boundsOnPage(viewer.region("a")), { x: 100, y: 100, width: 50, height: 50 }, 0.5);
  });

  test("drawRect_ShouldReportScreenPosition_WhenPageIsRotated", async ({ page }) => {
    const options = { coordinates: "display", initialZoom: 1, roundCoordinates: true } as const;
    const viewer = await openViewer(page, options, "rotate-90");
    await viewer.setTool("draw-rect");
    const box = (await viewer.pageElement().boundingBox())!;

    await viewer.drag({ x: box.x + 100, y: box.y + 50 }, { x: box.x + 300, y: box.y + 150 });

    const [region] = await viewer.getRegions();
    expectRectsClose(region!.rect, { x: 100, y: 50, width: 200, height: 100 }, 1);
  });

  test("drag_ShouldFollowPointer_WhenPageIsRotated", async ({ page }) => {
    const viewer = await openViewer(page, { coordinates: "display", initialZoom: 1 }, "rotate-180");
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 100 } });

    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 30, y: from.y + 20 });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "130,120,100,100");
  });
});

test.describe("text layer", () => {
  const firstSpanOffset = (viewer: Viewer) => viewer.pageElement().evaluate((page) => {
    const span = page.querySelector(".textLayer span")!.getBoundingClientRect();
    const bounds = page.getBoundingClientRect();
    return { x: span.left - bounds.left, y: span.top - bounds.top };
  });

  test("zoom_ShouldKeepTextLayerAndItsReadyState_WhenLayerIsFinished", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const textLayer = viewer.pageElement(1).locator(".textLayer");
    await textLayer.evaluate((element) => { element.setAttribute("data-marker", "same"); });
    const states: (string | undefined)[] = [];
    await page.exposeFunction("recordTextState", (state: string) => { states.push(state); });
    await viewer.pageElement().evaluate((element) => {
      new MutationObserver(() => {
        void (window as unknown as { recordTextState(state?: string): void }).recordTextState(element.dataset.textState);
      }).observe(element, { attributes: true, attributeFilter: ["data-text-state"] });
    });

    await viewer.setZoom(2);

    await expect(textLayer).toHaveAttribute("data-marker", "same");
    expect(states).toEqual([]);
  });

  test("textLayer_ShouldStayOverInk_WhenZoomed", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await viewer.setZoom(2);

    const ink = await viewer.inkBounds();
    const span = await firstSpanOffset(viewer);
    expect(Math.abs(span.x - ink.x)).toBeLessThanOrEqual(3);
    expect(span.y).toBeGreaterThan(ink.y + ink.height);
  });

  test("textLayer_ShouldFollowRotation_WhenPageIsRotatedAfterItFinished", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await viewer.setRotation(90);

    // Rotated clockwise, text that started at the ink's left edge now starts at its top edge, to the left of the ink.
    const ink = await viewer.inkBounds();
    const span = await firstSpanOffset(viewer);
    expect(Math.abs(span.y - ink.y)).toBeLessThanOrEqual(3);
    expect(span.x).toBeLessThan(ink.x);
  });

  test("textLayer_ShouldBeSelectable_WhenZoomedAfterItFinished", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setZoom(1.5);

    const box = (await page.locator(".textLayer span").first().boundingBox())!;
    const middle = box.y + box.height / 2;
    await viewer.drag({ x: box.x + 2, y: middle }, { x: box.x + box.width - 2, y: middle });

    expect(await page.evaluate(() => window.getSelection()?.toString())).toContain("sample");
  });

  test("pageChange_ShouldBeReportedBeforeRenderFinishes_WhenNavigating", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" });
    const order = await page.evaluate(async () => {
      const host = document.querySelector("tb-pdf-viewer") as PdfViewerElement;
      const events: string[] = [];
      host.addEventListener("tb-pdf-page-change", () => events.push("change"));
      host.addEventListener("tb-pdf-page-rendered", () => events.push("rendered"));
      await host.goToPage(2);
      return events;
    });

    expect(order).toEqual(["change", "rendered"]);
    await viewer.waitForPage(2);
  });
});

test.describe("many regions", () => {
  const count = 300;

  async function addMany(viewer: Viewer): Promise<void> {
    await viewer.host.evaluate((element: PdfViewerElement, total) => {
      element.setRegions(Array.from({ length: total }, (_, index) => ({
        id: `region-${index}`,
        page: 1,
        rect: { x: index % 500, y: index % 700, width: 40, height: 40 },
      })));
    }, count);
  }

  async function countChangedRegions(page: Page, action: () => Promise<unknown>): Promise<number> {
    await page.evaluate(() => {
      const state = window as unknown as { changed: Set<Node>; observer: MutationObserver };
      state.changed = new Set();
      state.observer = new MutationObserver((records) => records.forEach((record) => state.changed.add(record.target)));
      state.observer.observe(document.querySelector(".tb-pdf-regions")!, { attributes: true, subtree: true });
    });
    await action();
    return page.evaluate(() => {
      const state = window as unknown as { changed: Set<Node>; observer: MutationObserver };
      state.observer.takeRecords().forEach((record) => state.changed.add(record.target));
      return state.changed.size;
    });
  }

  test("selection_ShouldTouchOnlyAffectedRegions_WhenSelectionChanges", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await addMany(viewer);
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("region-1"));

    const changed = await countChangedRegions(page, () =>
      viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("region-2")));

    expect(changed).toBeLessThanOrEqual(2);
  });

  test("update_ShouldTouchOnlyThatRegion_WhenOneRegionChanges", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await addMany(viewer);

    const changed = await countChangedRegions(page, () => viewer.host.evaluate((element: PdfViewerElement) => {
      element.updateRegion("region-5", { rect: { x: 1, y: 2, width: 3, height: 4 } });
    }));

    expect(changed).toBe(1);
  });

  test("setRegions_ShouldTouchNothing_WhenRegionsAreUnchanged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await addMany(viewer);

    const changed = await countChangedRegions(page, () => addMany(viewer));

    expect(changed).toBe(0);
  });

  test("regions_ShouldStayOnInk_WhenManyAreOnPage", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1.37 });
    await addMany(viewer);
    await viewer.addRegion({ id: "ink", page: 1, rect: manifest.letter![0]! });

    expectRectsClose(await viewer.boundsOnPage(viewer.region("ink")), await viewer.inkBounds(), 1);
  });
});
