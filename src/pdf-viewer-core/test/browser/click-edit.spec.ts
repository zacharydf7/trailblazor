import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { Viewer } from "./support.js";
import { expectRectsClose, openViewer } from "./support.js";

// For users who can't drag, a click picks something up and the next click puts it down (WCAG 2.5.7).

const announcer = (page: Page) => page.locator(".tb-pdf-announcer");

/** Clicks a point with no movement between pressing and releasing. */
async function click(page: Page, point: { x: number; y: number }): Promise<void> {
  await page.mouse.move(point.x, point.y);
  await page.mouse.down();
  await page.mouse.up();
}

async function withRegion(page: Page): Promise<Viewer> {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.waitForPage(1);
  await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
  return viewer;
}

test("drawTool_ShouldDrawARectangle_WhenItsCornersAreClicked", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.waitForPage(1);
  await viewer.setTool("draw-rect");
  const added = await viewer.recordAdded();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  await click(page, { x: pageBox.x + 100, y: pageBox.y + 200 });
  await expect(announcer(page)).toHaveText("Click where it goes, or press Escape to cancel.");
  // The rectangle follows the pointer, with no button held.
  await page.mouse.move(pageBox.x + 300, pageBox.y + 260, { steps: 5 });
  expectRectsClose(await viewer.boundsOnPage(page.locator("[data-draft]")), { x: 100, y: 200, width: 200, height: 60 }, 1);
  await click(page, { x: pageBox.x + 300, y: pageBox.y + 260 });

  await expect.poll(async () => (await added()).length).toBe(1);
  expectRectsClose((await added())[0]!.region.rect, { x: 100, y: 200, width: 200, height: 60 }, 1);
  await expect(page.locator("[data-draft]")).toHaveCount(0);
});

test("region_ShouldMoveWhereClicked_WhenClickedAgainOnceSelected", async ({ page }) => {
  const viewer = await withRegion(page);
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  const updated = await viewer.recordUpdated();

  // The first click selects; the second picks it up by its center, away from its handles.
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 350, y: pageBox.y + 425 });

  await expect.poll(async () => (await updated()).length).toBe(1);
  const [update] = await updated();
  expect(update!.gesture).toBe("move");
  expectRectsClose(update!.region.rect, { x: 300, y: 400, width: 100, height: 50 }, 1);
});

test("handle_ShouldPutItsCornerWhereClicked_WhenClickedOnce", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  await viewer.region("a").click();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  await viewer.handle("se").click();
  await click(page, { x: pageBox.x + 260, y: pageBox.y + 220 });

  await expect.poll(async () => (await updated()).length).toBe(1);
  const [update] = await updated();
  expect(update!.gesture).toBe("resize");
  expectRectsClose(update!.region.rect, { x: 100, y: 100, width: 160, height: 120 }, 1);
});

test("carried_ShouldBeLetGo_WhenEscapeIsPressedOrTheToolChanges", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });

  await page.keyboard.press("Escape");
  await click(page, { x: pageBox.x + 310, y: pageBox.y + 410 });

  await viewer.setTool("draw-rect");
  await click(page, { x: pageBox.x + 300, y: pageBox.y + 500 });
  await viewer.setTool("select");
  await click(page, { x: pageBox.x + 400, y: pageBox.y + 600 });

  expect(await updated()).toHaveLength(0);
  expect((await viewer.getRegions()).map(({ id }) => id)).toEqual(["a"]);
  await expect(page.locator("[data-draft]")).toHaveCount(0);
});

test("region_ShouldStillMoveByDragging_WhenItWasSelectedFirst", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });

  await viewer.drag({ x: pageBox.x + 150, y: pageBox.y + 125 }, { x: pageBox.x + 200, y: pageBox.y + 125 });

  await expect.poll(async () => (await updated()).length).toBe(1);
  expectRectsClose((await updated())[0]!.region.rect, { x: 150, y: 100, width: 100, height: 50 }, 1);
  // A drag leaves nothing carried, so the next click doesn't move it.
  await click(page, { x: pageBox.x + 400, y: pageBox.y + 600 });
  expect(await updated()).toHaveLength(1);
});

test("carried_ShouldBeLetGo_WhenThePressIsOnAnotherPageOrOutsideTheViewer", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  const first = (await viewer.pageElement(1).boundingBox())!;

  await click(page, { x: first.x + 150, y: first.y + 125 });
  await click(page, { x: first.x + 150, y: first.y + 125 });
  await viewer.pageElement(2).scrollIntoViewIfNeeded();
  const second = (await viewer.pageElement(2).boundingBox())!;
  await click(page, { x: second.x + 300, y: second.y + 100 });

  await viewer.pageElement(1).scrollIntoViewIfNeeded();
  const again = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: again.x + 150, y: again.y + 125 });
  await click(page, { x: again.x + 150, y: again.y + 125 });
  await page.mouse.click(2, 2);
  await click(page, { x: again.x + 400, y: again.y + 600 });

  expect(await updated()).toHaveLength(0);
});

test("region_ShouldMoveWhereClicked_WhenTheLayoutIsSinglePage", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" });
  await viewer.waitForPage(1);
  await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 100, height: 50 } });
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 350, y: pageBox.y + 425 });

  await expect.poll(async () => (await updated()).length).toBe(1);
  expectRectsClose((await updated())[0]!.region.rect, { x: 300, y: 400, width: 100, height: 50 }, 1);
});

test("clicks_ShouldPickNothingUp_WhenTheViewerIsReadOnly", async ({ page }) => {
  const viewer = await withRegion(page);
  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.readOnly = true;
  });
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 350, y: pageBox.y + 425 });

  expect(await updated()).toHaveLength(0);
});

test("clicks_ShouldOnlySelect_WhenClickEditingIsOff", async ({ page }) => {
  const viewer = await withRegion(page);
  await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ clickEditing: false }));
  const changes = await viewer.recordEvents("tb-pdf-regions-changed");
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
  await click(page, { x: pageBox.x + 350, y: pageBox.y + 425 });
  await expect(viewer.region("a")).toHaveAttribute("aria-selected", "false");
  await viewer.setTool("draw-rect");
  await click(page, { x: pageBox.x + 100, y: pageBox.y + 200 });
  await page.mouse.move(pageBox.x + 300, pageBox.y + 260, { steps: 5 });
  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await click(page, { x: pageBox.x + 300, y: pageBox.y + 260 });
  expect(await changes()).toHaveLength(0);

  // A drag still draws, and commits where it's released.
  await viewer.drag({ x: pageBox.x + 100, y: pageBox.y + 300 }, { x: pageBox.x + 200, y: pageBox.y + 340 });
  await expect.poll(async () => (await changes()).length).toBe(1);
  expectRectsClose((await changes())[0]!.added[0]!.rect, { x: 100, y: 300, width: 100, height: 40 }, 1);
});

test("carried_ShouldBeLetGo_WhenClickEditingIsTurnedOff", async ({ page }) => {
  const viewer = await withRegion(page);
  await viewer.setTool("draw-rect");
  const added = await viewer.recordAdded();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 100, y: pageBox.y + 200 });
  await page.mouse.move(pageBox.x + 200, pageBox.y + 260, { steps: 5 });
  await expect(page.locator("[data-draft]")).toHaveCount(1);

  await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ clickEditing: false }));

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  await click(page, { x: pageBox.x + 300, y: pageBox.y + 260 });
  expect(await added()).toHaveLength(0);
});

test("drawTool_ShouldLeaveNothingBehind_WhenAThinDragIsTooSmallToDraw", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.waitForPage(1);
  await viewer.setTool("draw-rect");
  const added = await viewer.recordAdded();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  await viewer.drag({ x: pageBox.x + 100, y: pageBox.y + 200 }, { x: pageBox.x + 300, y: pageBox.y + 200 });
  await page.mouse.move(pageBox.x + 350, pageBox.y + 260, { steps: 5 });

  await expect(page.locator("[data-draft]")).toHaveCount(0);
  expect(await added()).toHaveLength(0);
});

test("keys_ShouldActOnTheRegion_WhenPressedAfterAClickPickedItUp", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });

  // The key lets go, then nudges as it would have.
  await page.keyboard.press("Alt+ArrowRight");
  await page.keyboard.up("Alt");
  await click(page, { x: pageBox.x + 350, y: pageBox.y + 425 });

  await expect.poll(async () => (await updated()).length).toBe(1);
  const [update] = await updated();
  expect(update!.gesture).toBe("nudge");
  expectRectsClose(update!.region.rect, { x: 101, y: 100, width: 100, height: 50 }, 0.5);
});

test("carried_ShouldStayCarried_WhenTheBrowserTakesThePressThatWouldPutItDown", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });

  // As when a touch press turns into a scroll. The cancel is for the mouse's own pointer, whose ID differs by browser.
  await page.evaluate(() => addEventListener("pointerdown", (event) => {
    Object.assign(window, { pressId: event.pointerId });
  }, { once: true, capture: true }));
  await page.mouse.move(pageBox.x + 300, pageBox.y + 300);
  await page.mouse.down();
  const pointerId = await page.evaluate(() => (window as unknown as { pressId: number }).pressId);
  await viewer.pageElement(1).dispatchEvent("pointercancel", { pointerId, isPrimary: true });
  await page.mouse.up();
  expect(await updated()).toHaveLength(0);
  await click(page, { x: pageBox.x + 350, y: pageBox.y + 425 });

  await expect.poll(async () => (await updated()).length).toBe(1);
  expectRectsClose((await updated())[0]!.region.rect, { x: 300, y: 400, width: 100, height: 50 }, 1);
});

test("carried_ShouldBeLetGo_WhenAnotherRegionIsPressed", async ({ page }) => {
  const viewer = await withRegion(page);
  await viewer.addRegion({ id: "b", page: 1, rect: { x: 300, y: 300, width: 100, height: 50 } });
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });

  await click(page, { x: pageBox.x + 350, y: pageBox.y + 325 });

  await expect(viewer.region("b")).toHaveAttribute("aria-selected", "true");
  await click(page, { x: pageBox.x + 450, y: pageBox.y + 600 });
  expect(await updated()).toHaveLength(0);
});

test("carried_ShouldBeLetGo_WhenThePagesTurn", async ({ page }) => {
  const viewer = await withRegion(page);
  const updated = await viewer.recordUpdated();
  const pageBox = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });
  await click(page, { x: pageBox.x + 150, y: pageBox.y + 125 });

  await viewer.setRotation(90);
  const turned = (await viewer.pageElement(1).boundingBox())!;
  await click(page, { x: turned.x + 300, y: turned.y + 300 });

  expect(await updated()).toHaveLength(0);
});
