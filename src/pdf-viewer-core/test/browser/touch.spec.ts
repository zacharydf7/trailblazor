import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer } from "./support.js";
import type { Viewer } from "./support.js";

// A touch screen, which also makes the pointer coarse.
test.use({ hasTouch: true });

type Point = { x: number; y: number };

/**
 * Sends a touch event with fingers at these client positions to what's under the first finger, or to the viewport when
 * none is left. WebKit can't construct a Touch, so in every browser this is a plain Event given the `touches` list the
 * viewer reads.
 */
function touch(page: Page, type: string, fingers: Point[]): Promise<boolean> {
  return page.evaluate(([type, fingers]) => {
    const target = fingers.length === 0 ? document.querySelector(".tb-pdf-viewport")!
      : document.elementFromPoint(fingers[0]!.x, fingers[0]!.y)!;
    const event = new Event(type, { bubbles: true, cancelable: true });
    const touches = fingers.map(({ x, y }) => ({ clientX: x, clientY: y, target }));
    Object.defineProperty(event, "touches", { value: touches });
    target.dispatchEvent(event);
    return event.defaultPrevented;
  }, [type, fingers] as const);
}

/** A pointer that isn't the primary one, such as a second finger, sending an event at a client position. */
function secondPointer(page: Page, type: string, { x, y }: Point): Promise<void> {
  return page.evaluate(([type, x, y]) => {
    document.elementFromPoint(x, y)!.dispatchEvent(new PointerEvent(type, {
      pointerId: 999, pointerType: "touch", isPrimary: false, clientX: x, clientY: y, button: 0, bubbles: true,
    }));
  }, [type, x, y] as const);
}

function zoomOf(viewer: Viewer): Promise<number> {
  return viewer.host.getAttribute("data-zoom").then(Number);
}

function touchAction(page: Page, selector: string): Promise<string> {
  return page.locator(selector).first().evaluate((element) => getComputedStyle(element).touchAction);
}

test.describe("pinch", () => {
  test("pinch_ShouldZoomAndKeepThePointBetweenTheFingers_WhenTheFingersSpread", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const middle = await viewer.pagePoint(0.5, 0.25);
    const box = (await viewer.pageElement().boundingBox())!;
    const fractionX = (middle.x - box.x) / box.width;
    const fractionY = (middle.y - box.y) / box.height;

    await touch(page, "touchstart", [{ x: middle.x - 50, y: middle.y }, { x: middle.x + 50, y: middle.y }]);
    const prevented = await touch(page, "touchmove",
      [{ x: middle.x - 100, y: middle.y }, { x: middle.x + 100, y: middle.y }]);

    // Zooming starts once the gap has grown by 20 pixels, so it's measured from 120.
    expect(prevented).toBe(true);
    await expect.poll(() => zoomOf(viewer)).toBeCloseTo(200 / 120, 1);
    await viewer.waitForPage();
    const after = (await viewer.pageElement().boundingBox())!;
    expect(Math.abs(after.x + after.width * fractionX - middle.x)).toBeLessThanOrEqual(2);
    expect(Math.abs(after.y + after.height * fractionY - middle.y)).toBeLessThanOrEqual(2);
  });

  test("pinch_ShouldScrollWithTheFingersAndReportNoZoom_WhenTheyMoveTogether", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const zooms = await viewer.recordEvents("tb-pdf-wheel-zoom");
    const middle = await viewer.pagePoint(0.5, 0.5);
    const scrollTop = () => page.locator(".tb-pdf-viewport").evaluate((viewport) => viewport.scrollTop);
    const before = await scrollTop();

    await touch(page, "touchstart", [{ x: middle.x - 50, y: middle.y }, { x: middle.x + 50, y: middle.y }]);
    // Real fingers drift a little apart as they move.
    await touch(page, "touchmove", [{ x: middle.x - 52, y: middle.y - 100 }, { x: middle.x + 53, y: middle.y - 100 }]);
    await touch(page, "touchend", []);

    // What the fingers touched moves up with them.
    expect(await zoomOf(viewer)).toBeCloseTo(1, 2);
    expect(Math.abs(await scrollTop() - before - 100)).toBeLessThanOrEqual(2);
    expect(await zooms()).toEqual([]);
  });

  test("pinch_ShouldReportOneZoom_WhenTheFingersLift", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const zooms = await viewer.recordEvents("tb-pdf-wheel-zoom");
    const middle = await viewer.pagePoint(0.5, 0.25);

    await touch(page, "touchstart", [{ x: middle.x - 50, y: middle.y }, { x: middle.x + 50, y: middle.y }]);
    for (const spread of [60, 70, 80]) {
      await touch(page, "touchmove", [{ x: middle.x - spread, y: middle.y }, { x: middle.x + spread, y: middle.y }]);
    }
    expect(await zooms()).toEqual([]);
    await touch(page, "touchend", []);

    expect(await zooms()).toHaveLength(1);
    expect((await zooms())[0]!.zoom).toBeCloseTo(await zoomOf(viewer), 2);
  });

  test("pinch_ShouldBeLeftToTheBrowser_WhenWheelZoomIsOff", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, wheelZoom: false });
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
    await viewer.setTool("draw-rect");
    const middle = await viewer.pagePoint(0.5, 0.25);
    // Chromium reports `pan-x pan-y pinch-zoom` by its shorthand, `manipulation`.
    expect(["pan-x pan-y pinch-zoom", "manipulation"]).toContain(await touchAction(page, ".tb-pdf-viewport"));
    expect(await touchAction(page, ".tb-pdf-region-layer")).toBe("pinch-zoom");
    expect(await touchAction(page, "[data-region-id=a]")).toBe("pinch-zoom");

    await touch(page, "touchstart", [{ x: middle.x - 50, y: middle.y }, { x: middle.x + 50, y: middle.y }]);
    const prevented = await touch(page, "touchmove",
      [{ x: middle.x - 100, y: middle.y }, { x: middle.x + 100, y: middle.y }]);

    expect(prevented).toBe(false);
    expect(await zoomOf(viewer)).toBeCloseTo(1, 2);
  });

  test("pinch_ShouldCancelTheRectangleAFingerStarted_WhenASecondFingerLands", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");
    const added = await viewer.recordAdded();
    const start = await viewer.pagePoint(0.2, 0.2);
    const end = await viewer.pagePoint(0.4, 0.3);
    await page.mouse.move(start.x, start.y);
    await page.mouse.down();
    await page.mouse.move(end.x, end.y, { steps: 3 });

    await touch(page, "touchstart", [end, { x: end.x + 100, y: end.y }]);
    await page.mouse.up();

    expect(await added()).toEqual([]);
    await expect(page.locator(".tb-pdf-draft")).toHaveCount(0);
  });
});

test("secondPointer_ShouldNeitherMoveNorEndTheRectangle_WhenItMovesAndLifts", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.setTool("draw-rect");
  const added = await viewer.recordAdded();
  const start = await viewer.pagePoint(0.2, 0.2);
  const end = await viewer.pagePoint(0.4, 0.3);
  const elsewhere = await viewer.pagePoint(0.8, 0.8);
  await page.mouse.move(start.x, start.y);
  await page.mouse.down();
  await page.mouse.move(end.x, end.y, { steps: 3 });

  await secondPointer(page, "pointerdown", elsewhere);
  await secondPointer(page, "pointermove", elsewhere);
  await secondPointer(page, "pointerup", elsewhere);
  expect(await added()).toEqual([]);
  await page.mouse.up();

  const [only] = await added();
  expect(only!.region.rect.x + only!.region.rect.width).toBeCloseTo(0.4 * 612, -1);
  expect(only!.region.rect.y + only!.region.rect.height).toBeCloseTo(0.3 * 792, -1);
});

test("touchAction_ShouldLeaveScrollingToFingersOnlyWhereNothingIsDrawnOrDragged_WhenChecked", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.addRegion({ id: "free", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
  await viewer.addRegion({ id: "locked", page: 1, rect: { x: 300, y: 100, width: 100, height: 50 }, locked: true });
  await viewer.setTool("select");
  await viewer.region("free").click();

  expect(await touchAction(page, ".tb-pdf-viewport")).toBe("pan-x pan-y");
  expect(await touchAction(page, ".tb-pdf-region-layer")).toBe("auto");
  expect(await touchAction(page, "[data-region-id=free]")).toBe("none");
  expect(await touchAction(page, "[data-region-id=locked]")).toBe("auto");
  expect(await touchAction(page, ".tb-pdf-handle")).toBe("none");
  await viewer.setTool("draw-rect");
  expect(await touchAction(page, ".tb-pdf-region-layer")).toBe("none");
});

test("smallRegion_ShouldStillBeGrabbedInTheMiddle_WhenSelectedWithACoarsePointer", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.addRegion({ id: "small", page: 1, rect: { x: 100, y: 100, width: 40, height: 30 } });
  await viewer.setTool("select");
  await viewer.region("small").click();
  const middle = await viewer.center(viewer.region("small"));

  // Each handle reaches at most 12 pixels into the region, so its middle stays the region's own.
  const under = await page.evaluate(({ x, y }) =>
    document.elementFromPoint(x, y)!.closest("[data-region-id], .tb-pdf-handle")!.className, middle);

  expect(under).toContain("tb-pdf-region");
});

test("handle_ShouldBeAFingertipTargetOnTheRegionsEdge_WhenThePointerIsCoarse", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 200, height: 100 } });
  await viewer.setTool("select");
  await viewer.region("a").click();

  const box = (await viewer.handle("se").boundingBox())!;
  const painted = (await viewer.handle("se").evaluate((handle) => {
    const { left, top, width, height } = handle.getBoundingClientRect();
    const style = getComputedStyle(handle, "::after");
    return { x: left + parseFloat(style.left) + 5, y: top + parseFloat(style.top) + 5, width, height };
  }));
  const region = (await viewer.region("a").boundingBox())!;

  expect(box.width).toBeCloseTo(44, 0);
  expect(box.height).toBeCloseTo(44, 0);
  expect(painted.x).toBeCloseTo(region.x + region.width, 0);
  expect(painted.y).toBeCloseTo(region.y + region.height, 0);
});

test("tap_ShouldDrawARegion_WhenTheDrawToolIsChosenAndTwoCornersAreTapped", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.setTool("draw-rect");
  const added = await viewer.recordAdded();
  const start = await viewer.pagePoint(0.2, 0.2);
  const end = await viewer.pagePoint(0.4, 0.3);

  await page.touchscreen.tap(start.x, start.y);
  await page.touchscreen.tap(end.x, end.y);

  await expect.poll(async () => (await added()).length).toBe(1);
  const { rect } = (await added())[0]!.region;
  expect(rect.x).toBeCloseTo(0.2 * 612, -1);
  expect(rect.x + rect.width).toBeCloseTo(0.4 * 612, -1);
});

test("tap_ShouldMoveARegion_WhenTheRegionIsTappedTwiceAndThenThePage", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
  await viewer.setTool("select");
  const updated = await viewer.recordUpdated();
  const middle = await viewer.center(viewer.region("a"));
  const target = await viewer.pagePoint(0.5, 0.5);

  // The first tap selects the region, the second picks it up, and the third puts it down.
  await page.touchscreen.tap(middle.x, middle.y);
  await page.touchscreen.tap(middle.x, middle.y);
  await page.touchscreen.tap(target.x, target.y);

  await expect.poll(async () => (await updated()).length).toBe(1);
  const { rect } = (await updated())[0]!.region;
  expect(rect.x + rect.width / 2).toBeCloseTo(306, -1);
  expect(rect.y + rect.height / 2).toBeCloseTo(396, -1);
});

test.describe("trusted input", () => {
  test.skip(({ browserName }) => browserName !== "chromium",
    "Only Chromium's debugging protocol sends trusted touch and pen.");

  test("touchDrag_ShouldDrawARegion_WhenTheDrawToolIsChosen", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");
    const added = await viewer.recordAdded();
    const start = await viewer.pagePoint(0.2, 0.2);
    const end = await viewer.pagePoint(0.4, 0.3);
    const cdp = await page.context().newCDPSession(page);

    await cdp.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [start] });
    for (let step = 1; step <= 5; step++) {
      const x = start.x + (end.x - start.x) * step / 5;
      const y = start.y + (end.y - start.y) * step / 5;
      await cdp.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [{ x, y }] });
    }
    await cdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });

    // Had the browser taken the finger to scroll, the rectangle would have been canceled.
    await expect.poll(async () => (await added()).length).toBe(1);
    const { rect } = (await added())[0]!.region;
    expect(rect.x + rect.width).toBeCloseTo(0.4 * 612, -1);
  });

  /** Drags one finger from a point to another in five steps, through the debugging protocol. */
  async function fingerDrag(page: Page, from: Point, to: Point): Promise<void> {
    const cdp = await page.context().newCDPSession(page);
    await cdp.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [from] });
    for (let step = 1; step <= 5; step++) {
      const point = { x: from.x + (to.x - from.x) * step / 5, y: from.y + (to.y - from.y) * step / 5 };
      await cdp.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [point] });
    }
    await cdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
  }

  test("touchDrag_ShouldMoveARegion_WhenTheRegionIsDragged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
    await viewer.setTool("select");
    const updated = await viewer.recordUpdated();
    const middle = await viewer.center(viewer.region("a"));

    await fingerDrag(page, middle, { x: middle.x + 100, y: middle.y + 100 });

    await expect.poll(async () => (await updated()).length).toBe(1);
    const { rect } = (await updated())[0]!.region;
    expect(rect.x).toBeCloseTo(200, -1);
    expect(rect.y).toBeCloseTo(200, -1);
  });

  test("touchDrag_ShouldResizeARegion_WhenAHandleIsDragged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
    await viewer.setTool("select");
    await viewer.region("a").click();
    const updated = await viewer.recordUpdated();
    const corner = (await viewer.region("a").boundingBox())!;
    const from = { x: corner.x + corner.width, y: corner.y + corner.height };

    await fingerDrag(page, from, { x: from.x + 100, y: from.y + 100 });

    await expect.poll(async () => (await updated()).length).toBe(1);
    const { rect } = (await updated())[0]!.region;
    expect(rect.width).toBeCloseTo(200, -1);
    expect(rect.height).toBeCloseTo(150, -1);
  });

  test("touchPinch_ShouldZoomThePagesAndNotThePage_WhenTwoFingersSpread", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const middle = await viewer.pagePoint(0.5, 0.25);
    const cdp = await page.context().newCDPSession(page);
    const fingers = (spread: number) =>
      [{ x: middle.x - spread, y: middle.y, id: 1 }, { x: middle.x + spread, y: middle.y, id: 2 }];

    await cdp.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: fingers(50) });
    await cdp.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: fingers(75) });
    await cdp.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: fingers(100) });
    await cdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });

    await expect.poll(() => zoomOf(viewer)).toBeCloseTo(200 / 120, 1);
    expect(await page.evaluate(() => visualViewport!.scale)).toBe(1);
  });

  test("penDrag_ShouldDrawARegion_WhenTheDrawToolIsChosen", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");
    const added = await viewer.recordAdded();
    const start = await viewer.pagePoint(0.2, 0.2);
    const end = await viewer.pagePoint(0.4, 0.3);
    const cdp = await page.context().newCDPSession(page);
    const pen = { button: "left", pointerType: "pen" } as const;

    await cdp.send("Input.dispatchMouseEvent", { type: "mousePressed", ...start, ...pen, buttons: 1, clickCount: 1 });
    await cdp.send("Input.dispatchMouseEvent", { type: "mouseMoved", ...end, ...pen, buttons: 1 });
    await cdp.send("Input.dispatchMouseEvent", { type: "mouseReleased", ...end, ...pen, buttons: 0, clickCount: 1 });

    await expect.poll(async () => (await added()).length).toBe(1);
    const { rect } = (await added())[0]!.region;
    expect(rect.x + rect.width).toBeCloseTo(0.4 * 612, -1);
  });
});
