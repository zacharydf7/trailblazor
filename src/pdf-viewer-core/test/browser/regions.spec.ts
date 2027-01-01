import type { Locator, Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { Point } from "../../src/geometry.js";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { PageLayout } from "../../src/viewer-options.js";
import { expectRectsClose, fixtureUrl, parseRect, Viewer } from "./support.js";

const start = { x: 100, y: 100, width: 200, height: 100 };

async function openViewer(page: import("@playwright/test").Page, fixture = "letter", zoom = 1,
  layout: PageLayout = "continuous"): Promise<Viewer> {
  const viewer = new Viewer(page);
  viewer.failOnFakeWorker();
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement, value) => element.configure({ layout: value }), layout);
  await viewer.open(fixture);
  await viewer.setZoom(zoom);
  return viewer;
}

test.describe("drawing", () => {
  for (const rotation of [0, 90, 180, 270]) {
    test(`drawRect_ShouldCreateRegionWhereDragged_WhenRotatedBy${rotation}`, async ({ page }) => {
      const viewer = await openViewer(page);
      await viewer.setRotation(rotation);
      await viewer.setTool("draw-rect");
      const from = await viewer.pagePoint(0.2, 0.2);
      const to = await viewer.pagePoint(0.6, 0.5);

      await viewer.drag(from, to);

      const region = page.locator("[data-region-id]");
      await expect(region).toHaveCount(1);
      const pageBox = (await viewer.pageElement().boundingBox())!;
      expectRectsClose(await viewer.boundsOnPage(region), {
        x: from.x - pageBox.x, y: from.y - pageBox.y, width: to.x - from.x, height: to.y - from.y,
      }, 1);
    });
  }

  test("drawRect_ShouldWork_WhenBrowserDeliversOnlyOneIntermediateMove", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.setTool("draw-rect");
    const events = await viewer.recordAdded();

    await viewer.drag(await viewer.pagePoint(0.1, 0.1), await viewer.pagePoint(0.3, 0.3), 1);

    await expect(page.locator("[data-region-id]")).toHaveCount(1);
    expect((await events()).map(({ origin }) => origin)).toEqual(["user"]);
  });

  test("drawRect_ShouldDrawNothing_WhenPointerDoesNotMoveFarEnough", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.setTool("draw-rect");
    const point = await viewer.pagePoint(0.5, 0.5);

    await viewer.drag(point, point);

    // The click's point is the first corner of a rectangle drawn with clicks, which Escape lets go.
    await expect(page.locator("[data-region-id], [data-draft-id]")).toHaveCount(0);
    await page.keyboard.press("Escape");
    await expect(page.locator("[data-draft]")).toHaveCount(0);
  });

  test("drawRect_ShouldGiveRegionUniqueUuid_WhenFinished", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.setTool("draw-rect");

    await viewer.drag(await viewer.pagePoint(0.1, 0.1), await viewer.pagePoint(0.2, 0.2));
    await viewer.drag(await viewer.pagePoint(0.3, 0.3), await viewer.pagePoint(0.4, 0.4));

    const ids = (await viewer.getRegions()).map(({ id }) => id);
    expect(new Set(ids).size).toBe(2);
    for (const id of ids) {
      expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    }
  });

  test("drawRect_ShouldSelectNewRegion_WhenSelectOnCreateIsOn", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ selectOnCreate: true }));
    await viewer.setTool("draw-rect");

    await viewer.drag(await viewer.pagePoint(0.1, 0.1), await viewer.pagePoint(0.3, 0.3));

    await expect(page.getByRole("option", { selected: true })).toHaveCount(1);
  });

  test("drawRect_ShouldLeaveNewRegionUnselected_WhenSelectOnCreateIsLeftOff", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.setTool("draw-rect");

    await viewer.drag(await viewer.pagePoint(0.1, 0.1), await viewer.pagePoint(0.3, 0.3));

    await expect(page.locator("[data-region-id]")).toHaveCount(1);
    await expect(page.getByRole("option", { selected: true })).toHaveCount(0);
  });
});

test.describe("drafts", () => {
  test("regionDrawn_ShouldReportDraftBeforeItBecomesRegion_WhenDrawFinishes", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.setTool("draw-rect", { kind: "heading" });
      element.addEventListener("tb-pdf-region-drawn", ({ detail: { region } }) => {
        const shown = element.querySelectorAll(`[data-draft-id="${region.id}"]`).length;
        (window as unknown as { drawn: unknown }).drawn = { region, shown, stored: element.getRegion(region.id) };
      });
    });

    await viewer.drag(await viewer.pagePoint(0.2, 0.2), await viewer.pagePoint(0.4, 0.3));

    const [added] = await viewer.getRegions();
    const drawn = await page.evaluate(() => (window as unknown as { drawn: Record<string, unknown> }).drawn);
    expect(drawn).toEqual({ region: added, shown: 1, stored: undefined });
    expect(added).toMatchObject({ page: 1, kind: "heading" });
    await expect(viewer.drafts).toHaveCount(0);
  });

  test("regionDrawn_ShouldLeaveVisibleDraftAndNoRegion_WhenListenerCancelsEvent", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    const changes = await viewer.recordEvents("tb-pdf-regions-changed");
    const from = await viewer.pagePoint(0.2, 0.2);
    const to = await viewer.pagePoint(0.4, 0.3);
    await viewer.setTool("draw-rect");

    await viewer.drag(from, to);

    await expect(viewer.drafts).toBeVisible();
    const pageBox = (await viewer.pageElement().boundingBox())!;
    expectRectsClose(await viewer.boundsOnPage(viewer.drafts), {
      x: from.x - pageBox.x, y: from.y - pageBox.y, width: to.x - from.x, height: to.y - from.y,
    }, 1);
    const rect = parseRect(await viewer.drafts.getAttribute("data-page-rect"));
    expect(rect.width).toBeCloseTo(612 * 0.2, 0);
    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "0");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    expect(await viewer.getRegions()).toEqual([]);
    expect(await changes()).toEqual([]);
  });

  test("commitDraft_ShouldAddDrawnRegionAsUserChangeAndSelectIt_WhenSelectOnCreateIsOn", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ selectOnCreate: true }));
    await viewer.keepDrawnRegionsAsDrafts();
    const added = await viewer.recordAdded();
    const id = await viewer.drawDraft();

    const committed = await viewer.host.evaluate((element: PdfViewerElement, value) => element.commitDraft(value), id);

    expect(committed).toBe(true);
    await expect(viewer.region(id)).toBeVisible();
    await expect(viewer.drafts).toHaveCount(0);
    await expect(viewer.host).toHaveAttribute("data-selected-region", id);
    expect((await added()).map(({ origin, region }) => [origin, region.id])).toEqual([["user", id]]);
  });

  test("discardDraft_ShouldLeaveNothingBehind_WhenListenerKeptDraft", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    const changes = await viewer.recordEvents("tb-pdf-regions-changed");
    const id = await viewer.drawDraft();

    const discarded = await viewer.host.evaluate((element: PdfViewerElement, value) => element.discardDraft(value), id);

    expect(discarded).toBe(true);
    await expect(viewer.drafts).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
    expect(await changes()).toEqual([]);
  });

  test("addRegion_ShouldCommitDraftUnderGivenValues_WhenRegionHasDraftId", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ selectOnCreate: true }));
    await viewer.keepDrawnRegionsAsDrafts();
    const added = await viewer.recordAdded();
    const id = await viewer.drawDraft();

    await viewer.addRegion({ id, page: 1, rect: start, label: "Kept region" });

    await expect(page.locator("[data-region-id]")).toHaveCount(1);
    await expect(viewer.region(id)).toHaveAttribute("aria-label", "Kept region");
    await expect(viewer.region(id)).toHaveAttribute("aria-selected", "true");
    await expect(viewer.drafts).toHaveCount(0);
    expect((await added()).map(({ origin }) => origin)).toEqual(["api"]);
  });

  for (const [state, values] of [["Unselectable", { selectable: false }], ["Hidden", { hidden: true }],
    ["Decorative", { decorative: true }]] as const) {
    test(`addRegion_ShouldNotSelectCommittedDraft_WhenRegionIs${state}`, async ({ page }) => {
      const viewer = await openViewer(page);
      await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ selectOnCreate: true }));
      await viewer.keepDrawnRegionsAsDrafts();
      const id = await viewer.drawDraft();

      await viewer.addRegion({ id, page: 1, rect: start, ...values });

      await expect(viewer.drafts).toHaveCount(0);
      await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    });
  }

  test("draft_ShouldTakeToolsKindClassColorAndWidth_WhenToolHasDefaults", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    await viewer.host.evaluate((element: PdfViewerElement) => element.setTool("draw-rect",
      { kind: "heading", cssClass: "emphasized", style: { color: "rgb(255, 0, 0)", borderWidth: "5px" } }));
    const from = await viewer.pagePoint(0.2, 0.2);
    const border = (element: Element) => {
      const { borderTopColor, borderTopWidth, borderTopStyle } = getComputedStyle(element);
      return [borderTopColor, borderTopWidth, borderTopStyle];
    };

    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 120, from.y + 80);
    const whileDrawing = await page.locator("[data-draft]").evaluate(border);
    await page.mouse.up();

    expect(whileDrawing).toEqual(["rgb(255, 0, 0)", "5px", "dashed"]);
    expect(await viewer.drafts.evaluate(border)).toEqual(["rgb(255, 0, 0)", "5px", "dashed"]);
    await expect(viewer.drafts).toHaveAttribute("data-region-kind", "heading");
    await expect(viewer.drafts).toHaveClass("tb-pdf-draft emphasized");
  });

  test("draft_ShouldBeGoneFromPage_WhenRegionsChangedReportsItsCommit", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    const id = await viewer.drawDraft();

    const shownDuringEvent = await viewer.host.evaluate((element: PdfViewerElement, value) => {
      let shown = -1;
      element.addEventListener("tb-pdf-regions-changed", () => {
        shown = element.querySelectorAll("[data-draft-id]").length;
      });
      element.commitDraft(value);
      return shown;
    }, id);

    expect(shownDuringEvent).toBe(0);
  });

  test("draft_ShouldLetPressReachRegionUnderIt_WhenSelectToolIsActive", async ({ page }) => {
    const viewer = await openViewer(page);
    // The draft is drawn over the region, which takes the press itself unless the draw tool draws over regions.
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ drawOverRegions: true }));
    await viewer.addRegion({ id: "under", page: 1, rect: { x: 0, y: 0, width: 612, height: 792 } });
    await viewer.keepDrawnRegionsAsDrafts();
    await viewer.drawDraft();
    await viewer.setTool("select");

    const center = await viewer.center(viewer.drafts);
    await page.mouse.click(center.x, center.y);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "under");
    await expect(viewer.drafts).toHaveCount(1);
  });

  test("draft_ShouldLetPressReachRegionUnderIt_WhenDrawToolIsActive", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "under", page: 1, rect: { x: 150, y: 180, width: 200, height: 100 } });
    await viewer.keepDrawnRegionsAsDrafts();
    await viewer.drawDraft();

    const overlap = await viewer.pagePoint(0.33, 0.265);
    await page.mouse.click(overlap.x, overlap.y);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "under");
    await expect(viewer.drafts).toHaveCount(1);
  });

  test("drawRect_ShouldKeepEarlierDraft_WhenUserDrawsAgainWhileItIsPending", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    const first = await viewer.drawDraft();

    await viewer.drag(await viewer.pagePoint(0.25, 0.22), await viewer.pagePoint(0.6, 0.6));

    await expect(viewer.drafts).toHaveCount(2);
    const ids = await viewer.drafts.evaluateAll((elements) => elements.map((element) => element.dataset.draftId));
    expect(ids[0]).toBe(first);
    expect(ids[1]).not.toBe(first);
  });

  test("draft_ShouldShowOnlyOnItsPage_WhenPageTurnsAwayAndBack", async ({ page }) => {
    const viewer = await openViewer(page, "letter", 1, "single-page");
    await viewer.keepDrawnRegionsAsDrafts();
    const id = await viewer.drawDraft();
    const rect = await viewer.drafts.getAttribute("data-page-rect");

    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
    const onSecondPage = await viewer.drafts.count();
    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(1));

    expect(onSecondPage).toBe(0);
    await expect(viewer.drafts).toHaveAttribute("data-draft-id", id);
    await expect(viewer.drafts).toHaveAttribute("data-page-rect", rect!);
  });

  test("draft_ShouldShowWhereItsRegionWillBe_WhenPageIsRotatedBeforeCommit", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    const id = await viewer.drawDraft();

    await viewer.setRotation(90);
    const draftBounds = await viewer.boundsOnPage(viewer.drafts);
    await viewer.host.evaluate((element: PdfViewerElement, value) => element.commitDraft(value), id);

    expect(draftBounds.height).toBeGreaterThan(draftBounds.width);
    expectRectsClose(await viewer.boundsOnPage(viewer.region(id)), draftBounds, 0.01);
  });

  test("close_ShouldDiscardDrafts_WhenDocumentCloses", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.keepDrawnRegionsAsDrafts();
    const id = await viewer.drawDraft();

    await viewer.host.evaluate((element: PdfViewerElement) => element.close());
    await viewer.open("letter");

    await expect(viewer.drafts).toHaveCount(0);
    expect(await viewer.host.evaluate((element: PdfViewerElement, value) => element.commitDraft(value), id))
      .toBe(false);
  });
});

test.describe("selecting", () => {
  test("region_ShouldBecomeSelected_WhenClicked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, label: "First region" });

    await page.getByRole("option", { name: "First region" }).click();

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  test("selection_ShouldClear_WhenClickingEmptyPageArea", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.region("a").click();

    const empty = await viewer.pagePoint(0.9, 0.9);
    await page.mouse.click(empty.x, empty.y);

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "false");
  });

  test("region_ShouldIgnoreClicks_WhenNotSelectable", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, selectable: false });

    const center = await viewer.center(viewer.region("a"));
    await page.mouse.click(center.x, center.y);

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "false");
  });
});

test.describe("moving and resizing", () => {
  test("region_ShouldMoveByDraggedDistance_WhenDraggedAtZoom", async ({ page }) => {
    const viewer = await openViewer(page, "letter", 2);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();

    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 100, y: from.y + 60 });

    // Zoom is 2, so 100 by 60 CSS pixels is 50 by 30 page units.
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "150,130,200,100");
    expect(await events()).toMatchObject([{ origin: "user", gesture: "move", previous: { rect: start } }]);
  });

  async function expectMovedByItsMiddle(page: import("@playwright/test").Page, width: number, height: number) {
    const viewer = await openViewer(page, "letter", 1);
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width, height } });
    await viewer.region("a").click();
    await expect(viewer.handle("se")).toBeVisible();
    const events = await viewer.recordUpdated();

    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 40, y: from.y + 20 });

    // Zoom is 1, so the region is as many CSS pixels wide as page units, narrower than a handle.
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", `140,120,${width},${height}`);
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["move"]);
  }

  test("selectedRegion_ShouldMove_WhenDraggedFromTheMiddleOfA11By40Region", ({ page }) =>
    expectMovedByItsMiddle(page, 11, 40));

  test("selectedRegion_ShouldMove_WhenDraggedFromTheMiddleOfA11By11Region", ({ page }) =>
    expectMovedByItsMiddle(page, 11, 11));

  test("handle_ShouldStayATargetThatResizes_WhenItsRegionIsNarrowerThanAHandle", async ({ page }) => {
    const viewer = await openViewer(page, "letter", 1);
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 11, height: 40 } });
    await viewer.region("a").click();
    const events = await viewer.recordUpdated();

    const box = (await viewer.handle("e").boundingBox())!;
    const from = await viewer.center(viewer.handle("e"));
    await viewer.drag(from, { x: from.x + 30, y: from.y });

    expect([box.width, box.height]).toEqual([24, 24]);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,41,40");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["resize"]);
  });

  test("region_ShouldNotReportChange_WhenClickedWithoutMoving", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();

    await viewer.region("a").click();

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
    expect(await events()).toEqual([]);
  });

  test("region_ShouldStayOnPage_WhenDraggedPastEdge", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    // The page is narrower than the window, so the pointer crosses the page's edge without leaving the window.
    const from = await viewer.center(viewer.region("a"));
    const box = (await viewer.pageElement().boundingBox())!;
    await viewer.drag(from, { x: box.x - 50, y: from.y });
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "0,100,200,100");

    const again = await viewer.center(viewer.region("a"));
    await viewer.drag(again, { x: box.x + box.width + 50, y: again.y });
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "412,100,200,100");
  });

  test("region_ShouldNotMove_WhenLocked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, locked: true });

    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 50, y: from.y + 50 });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("[data-handle]")).toHaveCount(0);
  });

  test("press_ShouldLeaveFocusWhereTheAppPutIt_WhenLockedRegionIsChosen", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, locked: true });
    // An app in WebAssembly hears of a selection in a microtask, before the browser's own focus change at mousedown.
    await viewer.host.evaluate((element) => {
      const field = document.createElement("input");
      field.setAttribute("aria-label", "Total");
      element.after(field);
      element.addEventListener("tb-pdf-selection-change", () => queueMicrotask(() => field.focus()));
    });

    await viewer.region("a").click();

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
    await expect(page.getByRole("textbox", { name: "Total" })).toBeFocused();
  });

  test("handle_ShouldResizeFromThatCorner_WhenDragged", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.region("a").click();
    const events = await viewer.recordUpdated();

    const from = await viewer.center(viewer.handle("se"));
    await viewer.drag(from, { x: from.x + 40, y: from.y + 20 });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,240,120");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["resize"]);
  });

  test("handle_ShouldNotJump_WhenGrabbedOffCenter", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.region("a").click();

    const center = await viewer.center(viewer.handle("se"));
    const from = { x: center.x + 8, y: center.y + 8 };
    await viewer.drag(from, { x: from.x + 40, y: from.y + 20 });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,240,120");
  });

  for (const rotation of [90, 180, 270]) {
    test(`region_ShouldNotReportChange_WhenClickedWithoutMovingAtRotation${rotation}`, async ({ page }) => {
      const viewer = await openViewer(page);
      await viewer.setRotation(rotation);
      await viewer.addRegion({ id: "a", page: 1, rect: { x: 100.1, y: 200.7, width: 33.3, height: 77.7 } });
      const events = await viewer.recordUpdated();

      await viewer.region("a").click();

      await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
      expect(await events()).toEqual([]);
    });

    test(`handle_ShouldFollowPointerOnScreen_WhenRotatedBy${rotation}`, async ({ page }) => {
      const viewer = await openViewer(page);
      await viewer.setRotation(rotation);
      await viewer.addRegion({ id: "a", page: 1, rect: start });
      await viewer.region("a").click();
      const before = await viewer.boundsOnPage(viewer.region("a"));

      const from = await viewer.center(viewer.handle("se"));
      await viewer.drag(from, { x: from.x + 40, y: from.y + 20 });

      const expected = { ...before, width: before.width + 40, height: before.height + 20 };
      expectRectsClose(await viewer.boundsOnPage(viewer.region("a")), expected, 1);
    });
  }

  test("regions_ShouldNotBlockTextSelection_WhenPointerIsOutsideThem", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: { x: 400, y: 600, width: 100, height: 100 } });
    const text = viewer.pageElement().locator(".textLayer span").first();
    const box = (await text.boundingBox())!;

    const middle = box.y + box.height / 2;
    await viewer.drag({ x: box.x + 2, y: middle }, { x: box.x + box.width - 2, y: middle });

    expect(await page.evaluate(() => window.getSelection()?.toString())).toContain("sample");
  });
});

test.describe("keyboard", () => {
  /** Three regions on page 1, given out of reading order: "c" is below, and "b" is to the right of "a". */
  async function addThree(viewer: Viewer): Promise<void> {
    await viewer.addRegion({ id: "c", page: 1, rect: { ...start, y: 400 } });
    await viewer.addRegion({ id: "b", page: 1, rect: { ...start, x: 350 } });
    await viewer.addRegion({ id: "a", page: 1, rect: start });
  }

  /** The same three, with a focus order that differs from reading order: "b", then "c", then "a". */
  async function addThreeInFocusOrder(viewer: Viewer): Promise<void> {
    await viewer.addRegion({ id: "c", page: 1, rect: { ...start, y: 400 }, focusOrder: 1 });
    await viewer.addRegion({ id: "b", page: 1, rect: { ...start, x: 350 }, focusOrder: 0 });
    await viewer.addRegion({ id: "a", page: 1, rect: start, focusOrder: 2 });
  }

  async function focusedId(viewer: Viewer): Promise<string | undefined> {
    return viewer.page.evaluate(() => (document.activeElement as HTMLElement | null)?.dataset.regionId);
  }

  test("regionList_ShouldBeOneTabStopAtFirstRegionInReadingOrder_WhenNothingIsSelected", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);

    await expect(page.locator('[data-region-id][tabindex="0"]')).toHaveCount(1);
    await expect(viewer.region("a")).toHaveAttribute("tabindex", "0");
  });

  test("regionList_ShouldPutTabStopOnSelectedRegion_WhenFocusIsOutsideIt", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);

    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("c"));

    await expect(viewer.region("c")).toHaveAttribute("tabindex", "0");
    await expect(page.locator('[data-region-id][tabindex="0"]')).toHaveCount(1);
  });

  test("arrowKeys_ShouldMoveFocusInReadingOrderWithoutSelecting_WhenPressed", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);
    await viewer.region("a").focus();

    const visited: (string | undefined)[] = [];
    for (const key of ["ArrowRight", "ArrowDown", "ArrowDown", "ArrowUp", "Home", "End"]) {
      await page.keyboard.press(key);
      visited.push(await focusedId(viewer));
    }

    expect(visited).toEqual(["b", "c", "c", "b", "a", "c"]);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    await expect(viewer.region("c")).toHaveAttribute("tabindex", "0");
  });

  test("arrowKeys_ShouldMoveFocusInFocusOrder_WhenRegionsHaveOne", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThreeInFocusOrder(viewer);
    await viewer.region("b").focus();

    const visited: (string | undefined)[] = [];
    for (const key of ["ArrowDown", "ArrowDown", "ArrowDown", "Home", "End"]) {
      await page.keyboard.press(key);
      visited.push(await focusedId(viewer));
    }

    expect(visited).toEqual(["c", "a", "a", "b", "a"]);
  });

  test("regionList_ShouldBeOneTabStopAtFirstRegionInFocusOrder_WhenRegionsHaveOne", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThreeInFocusOrder(viewer);

    await expect(page.locator('[data-region-id][tabindex="0"]')).toHaveCount(1);
    await expect(viewer.region("b")).toHaveAttribute("tabindex", "0");
    await expect(viewer.region("a")).toHaveAttribute("data-focus-order", "2");
  });

  // This is how an application keeps the arrow keys in step with its own list, such as a tree of the same regions.
  test("arrowKeys_ShouldSelectNextRegionInFocusOrder_WhenSelectOnFocusIsOn", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ selectOnFocus: true }));
    await addThreeInFocusOrder(viewer);
    await viewer.region("c").click();

    await page.keyboard.press("ArrowDown");

    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  test("tabStop_ShouldStayOnRegionFocusedLast_WhenFocusLeavesAndAnotherRegionChanges", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);
    await viewer.region("a").focus();
    await page.keyboard.press("ArrowDown");
    await page.keyboard.press("ArrowDown");
    await viewer.host.evaluate((element: PdfViewerElement) => {
      (document.activeElement as HTMLElement).blur();
      element.updateRegion("b", { rect: { x: 360, y: 100, width: 200, height: 100 } });
    });

    await expect(viewer.region("c")).toHaveAttribute("tabindex", "0");
    await expect(page.locator('[data-region-id][tabindex="0"]')).toHaveCount(1);
  });

  // In browsers that have the shortcut, Alt with the left arrow key goes back in history. Playwright's keys don't
  // trigger browser shortcuts, so the test checks that the viewer canceled the key's default action.
  test("altArrowKey_ShouldCancelBrowserAction_WhenFocusedRegionIsLocked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, locked: true });
    await page.evaluate(() => document.addEventListener("keydown", (event) => {
      (window as unknown as { canceled: boolean }).canceled = event.defaultPrevented;
    }));
    await viewer.region("a").focus();

    await page.keyboard.press("Alt+ArrowLeft");

    expect(await page.evaluate(() => (window as unknown as { canceled: boolean }).canceled)).toBe(true);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("arrowKeys_ShouldSkipRegionsUserCannotReach_WhenMovingFocus", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);
    await viewer.host.evaluate((element: PdfViewerElement) => element.updateRegion("b", { selectable: false }));
    await viewer.region("a").focus();

    await page.keyboard.press("ArrowRight");

    expect(await focusedId(viewer)).toBe("c");
  });

  for (const key of ["Space", "Enter"]) {
    test(`${key.toLowerCase()}Key_ShouldSelectFocusedRegion_WhenPressed`, async ({ page }) => {
      const viewer = await openViewer(page);
      await addThree(viewer);
      await viewer.region("b").focus();

      await page.keyboard.press(key);

      await expect(viewer.host).toHaveAttribute("data-selected-region", "b");
    });
  }

  test("focus_ShouldSelectRegion_WhenSelectOnFocusIsOn", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ selectOnFocus: true }));
    await addThree(viewer);
    await viewer.region("a").focus();

    await page.keyboard.press("ArrowRight");

    await expect(viewer.host).toHaveAttribute("data-selected-region", "b");
  });

  test("announce_ShouldPutMessageInLiveRegion_WhenApplicationAnnounces", async ({ page }) => {
    const viewer = await openViewer(page);

    await viewer.host.evaluate((element: PdfViewerElement) => element.announce("Heading moved back to 100, 100"));

    await expect(page.locator(".tb-pdf-announcer")).toHaveText("Heading moved back to 100, 100");
  });

  test("announce_ShouldClearRegionFirst_WhenMessageRepeats", async ({ page }) => {
    const viewer = await openViewer(page);
    const texts = await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const announcer = element.querySelector(".tb-pdf-announcer")!;
      const seen: string[] = [];
      // Each change of the text is one record, whose added node holds the new text, or none when it was cleared.
      new MutationObserver((records) => {
        seen.push(...records.map((record) => [...record.addedNodes].map((node) => node.textContent).join("")));
      }).observe(announcer, { childList: true });
      element.announce("Undone.");
      element.announce("Undone.");
      await new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)));
      return seen;
    });

    expect(texts).toEqual(["Undone.", "", "Undone."]);
  });

  test("announce_ShouldEndOnNewestMessage_WhenItFollowsRepeatInSameFrame", async ({ page }) => {
    const viewer = await openViewer(page);

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      element.announce("Undone.");
      element.announce("Undone.");
      element.announce("Heading moved to 101, 100");
      await new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    });

    await expect(page.locator(".tb-pdf-announcer")).toHaveText("Heading moved to 101, 100");
  });

  test("altArrowKey_ShouldSelectAndMoveFocusedRegion_WhenPressed", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    const events = await viewer.recordUpdated();

    await viewer.region("a").focus();
    await page.keyboard.press("Alt+ArrowRight");
    await page.keyboard.press("Alt+Control+ArrowDown");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,110,200,100");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge", "nudge"]);
  });

  test("altShiftArrowKey_ShouldResizeFocusedRegion_WhenPressed", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    const events = await viewer.recordUpdated();

    await viewer.region("a").focus();
    await page.keyboard.press("Alt+Shift+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,201,100");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["resize"]);
  });

  test("altArrowKeys_ShouldReportOneNudge_WhenPressedWhileAltIsHeld", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();
    await viewer.region("a").focus();

    await page.keyboard.down("Alt");
    for (const key of ["ArrowRight", "ArrowRight", "ArrowDown"]) {
      await page.keyboard.press(key);
    }
    // Shown and announced where the keys took it, but not changed until Alt is released.
    await expect(page.locator(".tb-pdf-announcer")).toHaveText(/moved to 102, 101$/);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
    expect(await events()).toEqual([]);
    await page.keyboard.up("Alt");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "102,101,200,100");
    expect(await events()).toMatchObject([{ gesture: "nudge", previous: { rect: start } }]);
  });

  test("altArrowKey_ShouldMoveFocusedRegion_WhenDrawToolIsActive", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();
    await viewer.setTool("draw-rect");
    await viewer.region("a").focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge"]);
  });

  test("altArrowKeys_ShouldReportRun_WhenWindowLosesFocusWhileAltIsHeld", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();
    await viewer.region("a").focus();

    await page.keyboard.down("Alt");
    await page.keyboard.press("ArrowRight");
    await page.evaluate(() => window.dispatchEvent(new Event("blur")));

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
    await page.keyboard.up("Alt");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge"]);
  });

  test("altArrowKeys_ShouldReportRunFirst_WhenAnotherKeyIsPressedWhileAltIsHeld", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();
    await viewer.region("a").focus();

    await page.keyboard.down("Alt");
    await page.keyboard.press("ArrowRight");
    await page.keyboard.press("a");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
    await page.keyboard.up("Alt");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge"]);
  });

  test("altArrowKeys_ShouldReportRun_WhenViewerTurnsReadOnlyWhileAltIsHeld", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();
    await viewer.region("a").focus();

    await page.keyboard.down("Alt");
    await page.keyboard.press("ArrowRight");
    await viewer.host.evaluate((element: PdfViewerElement) => { element.readOnly = true; });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
    await page.keyboard.up("Alt");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge"]);
  });

  test("altArrowKeys_ShouldReportRunFirst_WhenPointerIsPressedWhileAltIsHeld", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();
    await viewer.region("a").focus();

    await page.keyboard.down("Alt");
    await page.keyboard.press("ArrowRight");
    await viewer.pageElement().click({ position: { x: 5, y: 5 } });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    await page.keyboard.up("Alt");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge"]);
  });

  test("altArrowKey_ShouldMoveRegionAsDisplayed_WhenPageIsRotated", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.setRotation(90);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const before = (await viewer.region("a").boundingBox())!;

    await viewer.region("a").focus();
    await page.keyboard.press("Alt+Control+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,90,200,100");
    const after = (await viewer.region("a").boundingBox())!;
    expect(after.x - before.x).toBeCloseTo(10, 0);
    expect(after.y - before.y).toBeCloseTo(0, 0);
  });

  test("altArrowKey_ShouldAnnounceNewPosition_WhenRegionIsMovedOrResized", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, label: "Heading" });
    const announcer = page.locator(".tb-pdf-announcer");
    await viewer.region("a").focus();

    await page.keyboard.press("Alt+ArrowRight");
    await expect(announcer).toHaveText("Heading moved to 101, 100");
    await page.keyboard.press("Alt+Shift+ArrowDown");

    await expect(announcer).toHaveText("Heading resized to 200 by 101");
    await expect(announcer).toHaveAttribute("aria-live", "polite");
  });

  test("escapeKey_ShouldClearSelection_WhenRegionIsFocused", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await viewer.region("a").click();
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
    await page.keyboard.press("Escape");

    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });

  test("deleteKey_ShouldRemoveFocusedRegion_WhenNotLocked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    await expect(viewer.region("a")).toHaveCount(0);
  });

  test("deleteKey_ShouldMoveFocusToNextRegion_WhenFocusedRegionIsRemoved", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);
    await viewer.region("b").focus();

    await page.keyboard.press("Delete");

    await expect(viewer.region("b")).toHaveCount(0);
    expect(await focusedId(viewer)).toBe("c");
  });

  // Reverse reading order, so the region after "b" in focus order comes before it in reading order.
  test("deleteKey_ShouldMoveFocusToNextRegionInFocusOrder_WhenRegionsHaveOne", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "c", page: 1, rect: { ...start, y: 400 }, focusOrder: 0 });
    await viewer.addRegion({ id: "b", page: 1, rect: { ...start, x: 350 }, focusOrder: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect: start, focusOrder: 2 });
    await viewer.region("b").focus();

    await page.keyboard.press("Delete");

    await expect(viewer.region("b")).toHaveCount(0);
    expect(await focusedId(viewer)).toBe("a");
  });

  test("deleteKey_ShouldMoveFocusToPreviousRegion_WhenLastRegionIsRemoved", async ({ page }) => {
    const viewer = await openViewer(page);
    await addThree(viewer);
    await viewer.region("c").focus();

    await page.keyboard.press("Delete");

    expect(await focusedId(viewer)).toBe("b");
  });

  test("deleteKey_ShouldMoveFocusToPage_WhenOnlyRegionIsRemoved", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.region("a").focus();

    await page.keyboard.press("Delete");

    const pageGroup = page.getByRole("group", { name: "Page 1" });
    await expect(pageGroup).toBeFocused();
    await expect(viewer.pageElement(1).locator(".tb-pdf-regions")).not.toHaveAttribute("role");
    await expect(viewer.pageElement(1).locator(".tb-pdf-regions")).not.toHaveAttribute("aria-label");
    const ring = await pageGroup.evaluate((element) => {
      const computed = getComputedStyle(element, "::after");
      return { style: computed.outlineStyle, offset: parseFloat(computed.outlineOffset) };
    });
    expect(ring.style).toBe("solid");
    expect(ring.offset).toBeLessThan(0);
  });

  test("deleteKey_ShouldDoNothing_WhenLocked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, locked: true });

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    await expect(viewer.region("a")).toHaveCount(1);
  });

  test("altArrowKey_ShouldMoveByConfiguredSteps_WhenStepsAndModifiersAreSet", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ keyboardStep: 5,
      keyboardLargeStep: 50, keyboardMoveModifier: "ctrl", keyboardLargeStepModifier: "alt" }));
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();

    await viewer.region("a").focus();
    await page.keyboard.press("Control+ArrowRight");
    await page.keyboard.press("Control+Alt+ArrowDown");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "105,150,200,100");
    expect((await events()).map(({ origin, gesture }) => [origin, gesture]))
      .toEqual([["user", "nudge"], ["user", "nudge"]]);
  });

  test("altArrowKey_ShouldStopAtPageEdge_WhenLargeStepWouldPassIt", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ keyboardLargeStep: 300 }));
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await viewer.region("a").focus();
    await page.keyboard.press("Alt+Control+ArrowRight");
    await page.keyboard.press("Alt+Control+ArrowRight");

    // The page is 612 units wide, so a region 200 wide can go no further than 412.
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "412,100,200,100");
  });

  test("arrowKey_ShouldReachHostAndMoveNothing_WhenHeldWithModifierOtherThanMoveModifier", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await page.evaluate(() => {
      document.addEventListener("keydown", (event) => {
        (window as unknown as { lastKey: string }).lastKey = event.key;
        event.preventDefault();
      });
    });

    await viewer.region("a").focus();
    await page.keyboard.press("Control+ArrowUp");

    expect(await page.evaluate(() => (window as unknown as { lastKey: string }).lastKey)).toBe("ArrowUp");
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("deleteKey_ShouldAskBeforeRemovingRegion_WhenPressed", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.addEventListener("tb-pdf-delete-requested", ({ detail: { region } }) => {
        (window as unknown as { asked: unknown }).asked = { id: region.id, stillThere: element.getRegion(region.id) };
      });
    });
    const removed = await viewer.recordRemoved();

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    const asked = await page.evaluate(() => (window as unknown as { asked: Record<string, unknown> }).asked);
    expect([asked.id, asked.stillThere !== undefined]).toEqual(["a", true]);
    expect((await removed()).map(({ origin, region }) => [origin, region.id])).toEqual([["user", "a"]]);
  });

  test("deleteKey_ShouldRemoveNothing_WhenListenerCancelsDeleteRequest", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.host.evaluate((element) =>
      element.addEventListener("tb-pdf-delete-requested", (event) => event.preventDefault()));
    const requests = await viewer.recordEvents("tb-pdf-delete-requested");

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    expect((await requests()).map(({ region }) => region.id)).toEqual(["a"]);
    await expect(viewer.region("a")).toHaveCount(1);
    await expect(viewer.region("a")).toBeFocused();
  });

  test("deleteKey_ShouldAskNothing_WhenRegionIsLocked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, locked: true });
    const requests = await viewer.recordEvents("tb-pdf-delete-requested");

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    expect(await requests()).toEqual([]);
  });

  test("otherKeys_ShouldReachHost_WhenRegionIsFocused", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await page.evaluate(() => {
      document.addEventListener("keydown", (event) => {
        (window as unknown as { lastKey: string }).lastKey = event.key;
      });
    });

    await viewer.region("a").focus();
    await page.keyboard.press("q");

    expect(await page.evaluate(() => (window as unknown as { lastKey: string }).lastKey)).toBe("q");
  });
});

test.describe("keyboard scope", () => {
  /** Puts a button and a text field in a panel beside the viewer, and makes the panel the viewer's keyboard scope. */
  async function addPanel(viewer: Viewer): Promise<void> {
    await viewer.host.evaluate((element: PdfViewerElement) => {
      const panel = document.createElement("div");
      panel.id = "panel";
      panel.innerHTML = '<button id="in-panel">Item</button><input id="field"><input type="checkbox" id="check">';
      const outside = document.createElement("button");
      outside.id = "outside";
      document.body.append(panel, outside);
      element.keyboardScope = panel;
      // Alt with an arrow key can be a browser shortcut, such as going back or forward.
      document.addEventListener("keydown", (event) => event.preventDefault());
    });
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("a"));
  }

  test("altArrowKey_ShouldMoveSelectedRegion_WhenPressedWithFocusInScope", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    const events = await viewer.recordUpdated();
    await page.locator("#in-panel").focus();

    await page.keyboard.press("Alt+ArrowRight");
    await page.keyboard.press("Alt+Shift+ArrowDown");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,101");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge", "resize"]);
    await expect(page.locator("#in-panel")).toBeFocused();
  });

  test("altArrowKeys_ShouldReportOneNudge_WhenPressedInScopeWhileAltIsHeld", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    const events = await viewer.recordUpdated();
    await page.locator("#in-panel").focus();

    await page.keyboard.down("Alt");
    await page.keyboard.press("ArrowRight");
    await page.keyboard.press("ArrowRight");
    await page.keyboard.up("Alt");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "102,100,200,100");
    expect((await events()).map(({ gesture }) => gesture)).toEqual(["nudge"]);
  });

  test("altArrowKey_ShouldMoveSelectedRegion_WhenSomethingInScopeCanceledTheKey", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    const button = page.locator("#in-panel");
    await button.evaluate((element) => element.addEventListener("keydown", (event) => event.preventDefault()));
    await button.focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
  });

  test("altArrowKey_ShouldMoveSelectedRegion_WhenNothingHasFocus", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
  });

  test("altArrowKey_ShouldMoveSelectedRegion_WhenDrawToolIsActive", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await viewer.setTool("draw-rect");
    await page.locator("#in-panel").focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
  });

  test("altArrowKey_ShouldMoveNothing_WhenFocusIsOnComboboxInScope", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    const button = page.locator("#in-panel");
    await button.evaluate((element) => element.setAttribute("role", "combobox"));
    await button.focus();

    await page.keyboard.press("Alt+ArrowDown");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("altArrowKey_ShouldMoveNothing_WhenElementInScopeStopsIt", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    const button = page.locator("#in-panel");
    await button.evaluate((element) => element.addEventListener("keydown", (event) => event.stopPropagation()));
    await button.focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("altArrowKey_ShouldMoveNothing_WhenFocusIsInTextFieldInScope", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await page.locator("#field").focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("altArrowKey_ShouldMoveSelectedRegion_WhenFocusIsOnCheckboxInScope", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await page.locator("#check").focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "101,100,200,100");
  });

  test("altArrowKey_ShouldCancelBrowserAction_WhenSelectedRegionIsLockedAndFocusIsInScope", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.updateRegion("a", { locked: true });
      // On the panel, after the viewer's own listener there, so the document's catch-all hasn't run yet.
      document.querySelector("#panel")!.addEventListener("keydown", (event) => {
        (window as unknown as { canceled: boolean }).canceled = event.defaultPrevented;
      });
    });
    await page.locator("#in-panel").focus();

    await page.keyboard.press("Alt+ArrowLeft");

    expect(await page.evaluate(() => (window as unknown as { canceled: boolean }).canceled)).toBe(true);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("altArrowKey_ShouldMoveNothing_WhenFocusIsOutsideScope", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await page.locator("#outside").focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("keys_ShouldLeaveScopeAlone_WhenTheyDoNotEditRegions", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await page.locator("#in-panel").focus();

    for (const key of ["ArrowRight", "Delete", "Escape", "Space"]) {
      await page.keyboard.press(key);
    }

    await expect(viewer.region("a")).toHaveCount(1);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  test("keyboardScope_ShouldStopApplying_WhenSetToNull", async ({ page }) => {
    const viewer = await openViewer(page);
    await addPanel(viewer);
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.keyboardScope = null;
    });
    await page.locator("#in-panel").focus();

    await page.keyboard.press("Alt+ArrowRight");
    await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());
    await page.keyboard.press("Alt+ArrowRight");

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  /**
   * Opens a second viewer, "#second", beside the harness's "#viewer", each with region "a" selected, and returns both
   * regions. The second one is locked when asked.
   */
  async function openTwoViewers(page: Page, secondLocked = false): Promise<Locator> {
    await new Viewer(page).goto();
    await page.evaluate(async ([url, locked]) => {
      const second = document.createElement("tb-pdf-viewer") as PdfViewerElement;
      second.id = "second";
      document.body.append(second);
      const hosts = [document.querySelector("#viewer") as PdfViewerElement, second];
      await Promise.all(hosts.map((host) => host.open({ kind: "url", url: url as string })));
      hosts.forEach((host, index) => {
        const rect = { x: 100, y: 100, width: 200, height: 100 };
        host.setRegions([{ id: "a", page: 1, rect, locked: index === 1 && locked as boolean }]);
        host.selectRegion("a");
      });
    }, [fixtureUrl("letter"), secondLocked] as const);
    const regions = page.locator('[data-region-id="a"]');
    await expect(regions).toHaveCount(2);
    return regions;
  }

  async function pageRects(regions: Locator): Promise<string[]> {
    const rects = await regions.evaluateAll((elements) =>
      elements.map((element) => (element as HTMLElement).dataset.pageRect!));
    return rects.sort();
  }

  test("altArrowKey_ShouldMoveOneViewersRegion_WhenNothingHasFocusAndTwoViewersHaveScopes", async ({ page }) => {
    const regions = await openTwoViewers(page);
    await page.evaluate(() => {
      for (const host of document.querySelectorAll("tb-pdf-viewer")) {
        (host as PdfViewerElement).keyboardScope = document.body.appendChild(document.createElement("div"));
      }
    });

    await page.keyboard.press("Alt+ArrowRight");

    await expect.poll(() => pageRects(regions)).toEqual(["100,100,200,100", "101,100,200,100"]);
  });

  test("altArrowKey_ShouldMoveOneViewersRegion_WhenTwoViewersShareScope", async ({ page }) => {
    const regions = await openTwoViewers(page);
    await page.evaluate(() => {
      const panel = document.body.appendChild(document.createElement("div"));
      panel.innerHTML = '<button id="shared">Item</button>';
      for (const host of document.querySelectorAll("tb-pdf-viewer")) {
        (host as PdfViewerElement).keyboardScope = panel;
      }
    });
    await page.locator("#shared").focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect.poll(() => pageRects(regions)).toEqual(["100,100,200,100", "101,100,200,100"]);
  });

  // The body is the first viewer's scope, so the second viewer is inside it.
  test("altArrowKey_ShouldMoveNothing_WhenViewerInsideAnotherViewersScopeTurnsItDown", async ({ page }) => {
    const regions = await openTwoViewers(page, true);
    await page.evaluate(() => {
      (document.querySelector("#viewer") as PdfViewerElement).keyboardScope = document.body;
    });
    await page.locator('#second [data-region-id="a"]').focus();

    await page.keyboard.press("Alt+ArrowRight");

    await expect.poll(() => pageRects(regions)).toEqual(["100,100,200,100", "100,100,200,100"]);
  });
});

test.describe("accessible names", () => {
  test("viewer_ShouldBeNamedRegionWithNamedPages_WhenDocumentIsOpen", async ({ page }) => {
    await openViewer(page);

    await expect(page.getByRole("region", { name: "PDF viewer" })).toHaveCount(1);
    await expect(page.getByRole("group", { name: "Page 1" })).toHaveCount(1);
  });

  test("viewer_ShouldKeepApplicationsName_WhenOneIsGivenBeforeItConnects", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => {
      const element = document.createElement("tb-pdf-viewer");
      element.setAttribute("aria-label", "Contract");
      document.body.append(element);
    });

    await expect(page.getByRole("region", { name: "Contract" })).toHaveCount(1);
  });

  test("labels_ShouldRenameViewerPagesAndRegions_WhenChanged", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.labels = { viewer: "Visionneuse", page: "Page {0} sur {1}", regions: "Zones de la page {0}",
        region: "Zone {0} de la page {1}" };
    });

    await expect(page.getByRole("region", { name: "Visionneuse" })).toHaveCount(1);
    await expect(page.getByRole("group", { name: "Page 2 sur 3", exact: true })).toHaveCount(1);
    await expect(page.getByRole("listbox", { name: "Zones de la page 1" })).toHaveCount(1);
    await expect(page.getByRole("option", { name: "Zone 1 de la page 1" })).toHaveCount(1);
  });

  test("labels_ShouldNameNewPagesAndAnnounceTurns_WhenSetBeforeTheDocumentOpens", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.labels = { page: "Seite {0} von {1}" };
    });
    await viewer.open("letter");

    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));

    await expect(page.getByRole("group", { name: "Seite 3 von 3" })).toHaveCount(1);
    await expect(page.locator(".tb-pdf-announcer")).toHaveText("Seite 2 von 3");
  });

  test("labels_ShouldKeepApplicationsName_WhenItWasGivenAfterTheViewerConnected", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => {
      const element = document.createElement("tb-pdf-viewer") as PdfViewerElement;
      document.body.append(element);
      element.setAttribute("aria-label", "Contract");
      element.labels = { viewer: "Visionneuse" };
    });

    await expect(page.getByRole("region", { name: "Contract" })).toHaveCount(1);
  });

  test("labels_ShouldKeepApplicationsName_WhenChanged", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => {
      const element = document.createElement("tb-pdf-viewer") as PdfViewerElement;
      element.setAttribute("aria-label", "Contract");
      document.body.append(element);
      element.labels = { viewer: "Visionneuse" };
    });

    await expect(page.getByRole("region", { name: "Contract" })).toHaveCount(1);
  });
});

test.describe("removing and replacing", () => {
  test("removeRegion_ShouldReportRegionAsItWas_WhenRemovedByCode", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, kind: "note" });
    const events = await viewer.recordRemoved();

    await viewer.host.evaluate((element: PdfViewerElement) => element.removeRegion("a"));

    expect(await events()).toMatchObject([{ origin: "api", region: { id: "a", rect: start, kind: "note" } }]);
  });

  test("setRegions_ShouldReportOneChangeWithOnlyWhatDiffers_WhenSomeRegionsStay", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.addRegion({ id: "b", page: 1, rect: start });
    const changes = await viewer.recordEvents("tb-pdf-regions-changed");

    await viewer.host.evaluate((element: PdfViewerElement, rect) => {
      element.setRegions([{ id: "b", page: 1, rect }, { id: "c", page: 1, rect }]);
    }, start);

    const reported = (await changes()).map(({ origin, added, updated, removed }) =>
      [origin, added.map(({ id }) => id), updated.length, removed.map(({ id }) => id)]);
    expect(reported).toEqual([["api", ["c"], 0, ["a"]]]);
    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "2");
  });

  test("applyRegions_ShouldReportOneChange_WhenBatchAddsReplacesAndRemoves", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, label: "Old" });
    await viewer.addRegion({ id: "b", page: 1, rect: start });
    const changes = await viewer.recordEvents("tb-pdf-regions-changed");

    await viewer.host.evaluate((element: PdfViewerElement, rect) => {
      const upsert = [{ id: "a", page: 1, rect }, { id: "c", page: 1, rect }];
      element.applyRegions({ upsert, remove: ["b", "missing"] });
    }, start);

    expect(await changes()).toHaveLength(1);
    await expect(viewer.region("a")).toHaveAttribute("aria-label", /^Region/);
    await expect(viewer.region("b")).toHaveCount(0);
    await expect(viewer.region("c")).toHaveCount(1);
  });

  test("applyRegions_ShouldApplyToReusedId_WhenUserMovedThatIdInPreviousDocument", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const changes = await viewer.recordEvents("tb-pdf-regions-changed");
    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 40, y: from.y + 20 });
    const basedOn = (await changes())[0]!.sequence - 1;

    await viewer.open("letter");
    await viewer.host.evaluate((element: PdfViewerElement, { rect, basedOn }) => {
      element.applyRegions({ upsert: [{ id: "a", page: 1, rect }], basedOn });
    }, { rect: start, basedOn });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("upsertRegion_ShouldAddThenReplace_WhenCalledTwiceWithSameId", async ({ page }) => {
    const viewer = await openViewer(page);

    await viewer.host.evaluate((element: PdfViewerElement, rect) => {
      element.upsertRegion({ id: "a", page: 1, rect, kind: "note" });
      element.upsertRegion({ id: "a", page: 1, rect: { ...rect, x: 5 } });
    }, start);

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "5,100,200,100");
    await expect(viewer.region("a")).not.toHaveAttribute("data-region-kind");
  });

  test("removeRegion_ShouldReturnFalseWithoutThrowing_WhenRegionDoesNotExist", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    const removed = await viewer.host.evaluate((element: PdfViewerElement) =>
      [element.removeRegion("a"), element.removeRegion("a")]);

    expect(removed).toEqual([true, false]);
  });
});

test.describe("selecting several regions", () => {
  test("selectRegions_ShouldMarkEachAndShowNoHandles_WhenGivenTwo", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.addRegion({ id: "b", page: 1, rect: { x: 100, y: 300, width: 50, height: 50 } });
    const events = await viewer.recordEvents("tb-pdf-selection-change");

    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegions(["a", "b"]));

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
    await expect(viewer.region("b")).toHaveAttribute("aria-selected", "true");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "b");
    await expect(page.locator("[data-handle]")).toHaveCount(0);
    expect(await events()).toMatchObject([{ origin: "api", ids: ["a", "b"], primaryId: "b" }]);
  });

  test("click_ShouldSelectOnlyThatRegion_WhenSeveralWereSelected", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.addRegion({ id: "b", page: 1, rect: { x: 100, y: 300, width: 50, height: 50 } });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegions(["a", "b"]));

    await viewer.region("a").click();

    await expect(viewer.region("b")).toHaveAttribute("aria-selected", "false");
    await expect(page.locator('[data-handle-for="a"]')).toHaveCount(8);
    expect(await viewer.host.evaluate((element: PdfViewerElement) => element.selectedRegionIds)).toEqual(["a"]);
  });
});

test.describe("programmatic changes", () => {
  test("change_ShouldReportApiOrigin_WhenRegionIsAddedByCode", async ({ page }) => {
    const viewer = await openViewer(page);
    const events = await viewer.recordAdded();

    await viewer.addRegion({ id: "a", page: 1, rect: start });

    expect((await events()).map(({ origin }) => origin)).toEqual(["api"]);
  });

  test("regionCount_ShouldTrackPage_WhenRegionsSpanPages", async ({ page }) => {
    const viewer = await openViewer(page, "letter", 1, "single-page");
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.addRegion({ id: "b", page: 2, rect: start });

    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "1");
    expect(await viewer.getRegions()).toHaveLength(2);
    await expect(viewer.region("b")).toHaveCount(0);
  });

  test("pageRect_ShouldUpdateElement_WhenRegionIsUpdatedByCode", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.updateRegion("a", { rect: { x: 1, y: 2, width: 3, height: 4 } });
    });

    const value = await viewer.region("a").getAttribute("data-page-rect");
    expect(parseRect(value)).toEqual({ x: 1, y: 2, width: 3, height: 4 });
  });
});

test.describe("application fields", () => {
  test("region_ShouldShowKindShapeClassesAndAppData_WhenGivenThem", async ({ page }) => {
    const viewer = await openViewer(page);

    await viewer.addRegion({ id: "a", page: 1, rect: start, kind: "heading", cssClass: "emphasized important",
      appData: { section: "3", "review-step": "2" } });

    const region = viewer.region("a");
    await expect(region).toHaveAttribute("data-region-kind", "heading");
    await expect(region).toHaveAttribute("data-region-shape", "rect");
    await expect(region).toHaveAttribute("class", "tb-pdf-region emphasized important");
    await expect(region).toHaveAttribute("data-app-section", "3");
    await expect(region).toHaveAttribute("data-app-review-step", "2");
    await expect(page.locator('[data-region-kind="heading"][data-app-section="3"]')).toHaveCount(1);
  });

  test("updateRegion_ShouldRemoveAppDataAttributes_WhenKeysAreLeftOut", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, appData: { section: "3", "review-step": "2" } });

    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.updateRegion("a", { appData: { section: "4" } });
    });

    await expect(viewer.region("a")).toHaveAttribute("data-app-section", "4");
    await expect(viewer.region("a")).not.toHaveAttribute("data-app-review-step");
  });

  test("cssClass_ShouldLetApplicationStyleRegion_WhenItsStylesheetTargetsTheClass", async ({ page }) => {
    const viewer = await openViewer(page);
    await page.addStyleTag({ content: ".tb-pdf-region.emphasized { border-color: rgb(0, 128, 0); }" });

    await viewer.addRegion({ id: "a", page: 1, rect: start, cssClass: "emphasized" });

    await expect(viewer.region("a")).toHaveCSS("border-top-color", "rgb(0, 128, 0)");
  });

  test("region_ShouldStayHidden_WhenItsClassSetsADisplay", async ({ page }) => {
    const viewer = await openViewer(page);
    await page.addStyleTag({ content: ".emphasized { display: flex; }" });

    await viewer.addRegion({ id: "a", page: 1, rect: start, cssClass: "emphasized", hidden: true });

    await expect(viewer.region("a")).toHaveClass("tb-pdf-region emphasized");
    await expect(viewer.region("a")).toBeHidden();
  });

  test("region_ShouldBeNeitherVisibleNorReachable_WhenHidden", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, hidden: true });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("a"));

    const center = await viewer.host.evaluate((element: PdfViewerElement, { x, y, width, height }) =>
      element.pageToClient(1, { x: x + width / 2, y: y + height / 2 }), start);
    const reached = await viewer.region("a").evaluate((region, point) => {
      region.focus();
      const hit = document.elementFromPoint(point!.x, point!.y) === region;
      return { hit, focused: document.activeElement === region };
    }, center);

    await expect(viewer.region("a")).toBeHidden();
    expect(reached).toEqual({ hit: false, focused: false });
    await expect(page.locator("[data-handle]")).toHaveCount(0);
  });

  test("hiddenRegion_ShouldReappearInPlaceWithHandles_WhenShownAgain", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start, hidden: true });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("a"));

    await viewer.host.evaluate((element: PdfViewerElement) => { element.updateRegion("a", { hidden: false }); });

    await expect(viewer.region("a")).toBeVisible();
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await expect(page.locator("[data-handle]")).toHaveCount(8);
  });

  test("defaultLabels_ShouldBeUniqueOnPage_WhenRegionsHaveNoLabel", async ({ page }) => {
    const viewer = await openViewer(page);

    for (const id of ["a", "b", "c"]) {
      await viewer.addRegion({ id, page: 1, rect: start });
    }

    for (const [index, id] of ["a", "b", "c"].entries()) {
      await expect(viewer.region(id)).toHaveAttribute("aria-label", `Region ${index + 1} on page 1`);
    }
  });
});

test.describe("decorative regions", () => {
  const mark = { x: 50, y: 50, width: 400, height: 300 };

  test("decorativeRegion_ShouldBeDrawnOutsideTheListAndNumbering_WhenAdded", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "mark", page: 1, rect: mark, decorative: true });

    await expect(viewer.region("mark")).toBeVisible();
    await expect(viewer.region("mark")).toHaveAttribute("aria-hidden", "true");
    await expect(page.getByRole("listbox")).toHaveCount(0);
    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "0");

    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await expect(page.getByRole("option")).toHaveCount(1);
    await expect(viewer.region("a")).toHaveAttribute("aria-label", "Region 1 on page 1");
    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "1");
  });

  test("decorativeRegion_ShouldTakeTheNextNumber_WhenItStopsBeingDecorative", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "mark", page: 1, rect: mark, decorative: true });
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    await viewer.host.evaluate((element: PdfViewerElement) => element.updateRegion("mark", { decorative: false }));

    await expect(viewer.region("mark")).toHaveRole("option");
    await expect(viewer.region("mark")).not.toHaveAttribute("aria-hidden");
    await expect(viewer.region("mark")).toHaveAttribute("aria-label", "Region 2 on page 1");
    await expect(viewer.region("a")).toHaveAttribute("aria-label", "Region 1 on page 1");
    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "2");
  });

  test("decorativeRegion_ShouldLetClicksThroughToTheRegionOrPageUnderIt_WhenClicked", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.addRegion({ id: "mark", page: 1, rect: mark, decorative: true });

    const center = await viewer.center(viewer.region("a"));
    await page.mouse.click(center.x, center.y);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");

    // Inside the decorative region but outside "a": a click on empty page area clears the selection.
    const empty = await viewer.pagePoint(0.12, 0.09);
    await page.mouse.click(empty.x, empty.y);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });

  test("focus_ShouldMoveToTheNextRegion_WhenTheFocusedRegionTurnsDecorative", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.addRegion({ id: "b", page: 1, rect: { ...start, x: 350 } });
    await viewer.region("a").focus();

    await viewer.host.evaluate((element: PdfViewerElement) => element.updateRegion("a", { decorative: true }));

    await expect(viewer.region("b")).toBeFocused();
  });

  test("arrowKeys_ShouldSkipDecorativeRegions_WhenMovingFocus", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "c", page: 1, rect: { ...start, y: 400 } });
    await viewer.addRegion({ id: "b", page: 1, rect: { ...start, x: 350 }, decorative: true });
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    await viewer.region("a").focus();

    await page.keyboard.press("ArrowRight");

    expect(await page.evaluate(() => (document.activeElement as HTMLElement | null)?.dataset.regionId)).toBe("c");
    await expect(viewer.region("b")).toHaveAttribute("tabindex", "-1");
  });
});

test.describe("line regions", () => {
  /** Whether a region's line catches the pointer at a point given in page units. */
  async function lineAt(viewer: Viewer, id: string, x: number, y: number): Promise<boolean> {
    return viewer.host.evaluate((element: PdfViewerElement, { id, point }) => {
      const client = element.pageToClient(1, point)!;
      return document.elementFromPoint(client.x, client.y)?.getAttribute("data-region-id") === id;
    }, { id, point: { x, y } });
  }

  async function clickPagePoint(viewer: Viewer, x: number, y: number): Promise<void> {
    const point = await viewer.host.evaluate((element: PdfViewerElement, at) => element.pageToClient(1, at)!, { x, y });
    await viewer.page.mouse.click(point.x, point.y);
  }

  test("lineRegion_ShouldCatchThePointerOnlyAlongItsLine_WhenEitherHitAreaIsOn", async ({ page }) => {
    const viewer = await openViewer(page);
    // The slope runs from (100, 100) to (300, 200); (200, 180) is inside its rectangle but away from the line.
    await viewer.addRegion({ id: "slope", page: 1, rect: { x: 100, y: 100, width: 200, height: 100 }, shape: "line" });

    for (const regionHitArea of ["fill", "border"] as const) {
      await viewer.host.evaluate((element: PdfViewerElement, value) => {
        element.configure({ regionHitArea: value });
        element.selectRegion(null);
      }, regionHitArea);

      await clickPagePoint(viewer, 200, 150);
      await expect(viewer.host, regionHitArea).toHaveAttribute("data-selected-region", "slope");
      await clickPagePoint(viewer, 200, 180);
      await expect(viewer.host, regionHitArea).toHaveAttribute("data-selected-region", "");
    }
  });

  test("lineRegion_ShouldStayHorizontal_WhenResizedWithTheKeys", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "rule", page: 1, rect: { x: 100, y: 300, width: 200, height: 0 }, shape: "line" });
    await viewer.region("rule").focus();

    await page.keyboard.press("Alt+Shift+ArrowRight");
    await page.keyboard.press("Alt+Shift+ArrowUp");

    await expect(viewer.region("rule")).toHaveAttribute("data-page-rect", "100,300,201,0");
  });

  test("lineRegion_ShouldKeepSomeLength_WhenResizedToAPoint", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "keys", page: 1, rect: { x: 100, y: 300, width: 2, height: 0 }, shape: "line" });
    await viewer.addRegion({ id: "drag", page: 1, rect: { x: 100, y: 500, width: 200, height: 0 }, shape: "line" });

    await viewer.region("keys").focus();
    for (let press = 0; press < 3; press++) {
      await page.keyboard.press("Alt+Shift+ArrowLeft");
    }
    await clickPagePoint(viewer, 200, 500);
    const from = await viewer.center(viewer.handle("e"));
    await viewer.drag(from, { x: from.x - 200, y: from.y });

    await expect(viewer.region("keys")).toHaveAttribute("data-page-rect", "100,300,1,0");
    await expect(viewer.region("drag")).toHaveAttribute("data-page-rect", /^100,500,[1-9]\d*,0$/);
  });

  test("lineRegion_ShouldBeDrawnFromCornerToCorner_WhenThePageIsRotated", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "slope", page: 1, rect: { x: 100, y: 100, width: 200, height: 100 }, shape: "line" });
    await viewer.addRegion({ id: "rule", page: 1, rect: { x: 400, y: 100, width: 0, height: 300 }, shape: "line" });

    for (const rotation of [0, 90, 180, 270]) {
      await viewer.setRotation(rotation);

      // The slope runs from (100, 100) to (300, 200) on the page, and the rule from (400, 100) to (400, 400).
      expect([await lineAt(viewer, "slope", 150, 125), await lineAt(viewer, "slope", 250, 175),
        await lineAt(viewer, "slope", 150, 170), await lineAt(viewer, "slope", 250, 130),
        await lineAt(viewer, "rule", 400, 250), await lineAt(viewer, "rule", 425, 250)], `at ${rotation}`)
        .toEqual([true, true, false, false, true, false]);
    }
  });
});

test.describe("guides", () => {
  const guides = [{ axis: "vertical", fraction: 0.25 }, { axis: "horizontal", fraction: 0.5, lineStyle: "dashed" }] as const;
  const table = { id: "table", page: 1, rect: { x: 100, y: 100, width: 200, height: 100 }, guides };

  interface ShownLine { x: number; y: number; vertical: boolean }

  /** Each guide's center on screen, and whether it shows as a vertical line. */
  function guidesOf(viewer: Viewer, id: string): Promise<ShownLine[]> {
    return viewer.region(id).locator('[data-part="guide"]').evaluateAll((guides) => guides.map((guide) => {
      const box = guide.getBoundingClientRect();
      return { x: box.x + box.width / 2, y: box.y + box.height / 2, vertical: box.height > box.width };
    }));
  }

  /** Where the line between two points in page units shows on screen. */
  function lineOnScreen(viewer: Viewer, from: Point, to: Point): Promise<ShownLine> {
    return viewer.host.evaluate((element: PdfViewerElement, [a, b]) => {
      const start = element.pageToClient(1, a!)!;
      const end = element.pageToClient(1, b!)!;
      return { x: (start.x + end.x) / 2, y: (start.y + end.y) / 2,
        vertical: Math.abs(end.y - start.y) > Math.abs(end.x - start.x) };
    }, [from, to]);
  }

  function expectLinesClose(actual: ShownLine[], expected: ShownLine[], message?: string): void {
    expect(actual.map(({ vertical }) => vertical), message).toEqual(expected.map(({ vertical }) => vertical));
    actual.forEach((line, index) => {
      expect(Math.abs(line.x - expected[index]!.x), message).toBeLessThanOrEqual(1);
      expect(Math.abs(line.y - expected[index]!.y), message).toBeLessThanOrEqual(1);
    });
  }

  test("guides_ShouldBeDrawnInsideTheRegionAndLetThePointerThrough_WhenAdded", async ({ page }) => {
    const viewer = await openViewer(page);

    await viewer.addRegion(table);

    const lines = viewer.region("table").locator('[data-part="guide"]');
    await expect(lines).toHaveCount(2);
    for (const [index, { axis, fraction }] of guides.entries()) {
      await expect(lines.nth(index)).toHaveAttribute("data-axis", axis);
      await expect(lines.nth(index)).toHaveAttribute("data-fraction", String(fraction));
      await expect(lines.nth(index)).toHaveAttribute("aria-hidden", "true");
    }
    // The column guide is drawn as a left border, and the row guide as a top border.
    const looks = await lines.evaluateAll(([column, row]) => {
      const { borderLeftStyle, borderLeftWidth, borderLeftColor } = getComputedStyle(column!);
      const { borderTopStyle, borderTopWidth, borderTopColor } = getComputedStyle(row!);
      return [[borderLeftStyle, borderLeftWidth, borderLeftColor], [borderTopStyle, borderTopWidth, borderTopColor]];
    });
    const color = await viewer.region("table").evaluate((element) => getComputedStyle(element).borderTopColor);
    expect(looks).toEqual([["solid", "2px", color], ["dashed", "2px", color]]);
    // The column guide is a quarter of the way across, at x = 150; the row guide halfway down, at y = 150.
    expectLinesClose(await guidesOf(viewer, "table"), [
      await lineOnScreen(viewer, { x: 150, y: 100 }, { x: 150, y: 200 }),
      await lineOnScreen(viewer, { x: 100, y: 150 }, { x: 300, y: 150 }),
    ]);
    const [column] = await guidesOf(viewer, "table");
    await page.mouse.click(column!.x, column!.y);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "table");
  });

  test("guides_ShouldSitAtTheirFractionsOfTheWholeRectangle_WhenTheBorderIsThick", async ({ page }) => {
    const viewer = await openViewer(page);

    await viewer.addRegion({ ...table, style: { borderWidth: "10px" } });

    expectLinesClose(await guidesOf(viewer, "table"), [
      await lineOnScreen(viewer, { x: 150, y: 100 }, { x: 150, y: 200 }),
      await lineOnScreen(viewer, { x: 100, y: 150 }, { x: 300, y: 150 }),
    ]);
  });

  test("guides_ShouldStayAtTheirFractionsOfTheRectangle_WhenThePageIsRotated", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion(table);

    for (const rotation of [0, 90, 180, 270]) {
      await viewer.setRotation(rotation);

      expectLinesClose(await guidesOf(viewer, "table"), [
        await lineOnScreen(viewer, { x: 150, y: 100 }, { x: 150, y: 200 }),
        await lineOnScreen(viewer, { x: 100, y: 150 }, { x: 300, y: 150 }),
      ], `at ${rotation}`);
    }
  });

  test("guides_ShouldMoveWithTheRegion_WhenItIsDraggedBeforeTheDrop", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion(table);
    const before = await guidesOf(viewer, "table");

    const from = await viewer.center(viewer.region("table"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 60, from.y + 40, { steps: 5 });

    const moved = before.map((line) => ({ ...line, x: line.x + 60, y: line.y + 40 }));
    await expect(async () => expectLinesClose(await guidesOf(viewer, "table"), moved)).toPass();
    await expect(viewer.region("table")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await page.mouse.up();
  });

  test("guides_ShouldScaleWithTheRegion_WhenItIsResizedBeforeTheDrop", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion(table);
    await viewer.region("table").click();
    const before = (await viewer.region("table").boundingBox())!;

    const from = await viewer.center(viewer.handle("se"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 40, from.y + 20, { steps: 5 });

    // The box grows to 240 by 120, so the column guide is 60 in and the row guide 60 down.
    const resized = [{ x: before.x + 60, y: before.y + 60, vertical: true },
      { x: before.x + 120, y: before.y + 60, vertical: false }];
    await expect(async () => expectLinesClose(await guidesOf(viewer, "table"), resized)).toPass();
    await expect(viewer.region("table")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await page.mouse.up();
  });

  test("guides_ShouldNotBeDrawn_WhenTheRegionIsALine", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ ...table, id: "rule", shape: "line" });
    await viewer.addRegion(table);
    await expect(viewer.region("table").locator('[data-part="guide"]')).toHaveCount(2);

    await viewer.host.evaluate((element: PdfViewerElement) => element.updateRegion("table", { shape: "line" }));

    await expect(page.locator('[data-part="guide"]')).toHaveCount(0);
  });

  test("addRegion_ShouldThrowAndAddNothing_WhenAGuideIsOutsideTheRectangle", async ({ page }) => {
    const viewer = await openViewer(page);

    const error = await viewer.host.evaluate((element: PdfViewerElement, region) => {
      try {
        element.addRegion(region);
        return undefined;
      } catch (thrown) {
        return (thrown as Error).message;
      }
    }, { ...table, guides: [{ axis: "horizontal", fraction: 1.5 }] } as const);

    expect(error).toMatch(/fraction must be from 0 to 1/);
    await expect(viewer.region("table")).toHaveCount(0);
  });
});

test.describe("regions on every page", () => {
  test("region_ShouldAppearOnEveryPage_WhenItsPageIsNull", async ({ page }) => {
    const viewer = await openViewer(page, "mixed-sizes");
    await viewer.addRegion({ id: "a", page: null, rect: start });
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");

    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));

    await expect(viewer.pageElement(2).locator('[data-region-id="a"]'))
      .toHaveAttribute("data-page-rect", "100,100,200,100");
    await expect(viewer.pageElement(2)).toHaveAttribute("data-region-count", "1");
  });

  test("region_ShouldBeClippedNotMoved_WhenPageIsTooSmallForItsRectangle", async ({ page }) => {
    const viewer = await openViewer(page, "mixed-sizes");
    // Below the bottom of page 2, which is 612 units high, but on page 1, which is 792.
    await viewer.addRegion({ id: "a", page: null, rect: { x: 100, y: 650, width: 100, height: 100 } });
    await expect(viewer.region("a")).toBeInViewport();

    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
    await viewer.waitForPage(2);

    const region = viewer.pageElement(2).locator('[data-region-id="a"]');
    await expect(region).toHaveAttribute("data-page-rect", "100,650,100,100");
    const pageBox = (await viewer.pageElement(2).boundingBox())!;
    expect((await region.boundingBox())!.y).toBeGreaterThanOrEqual(pageBox.y + pageBox.height);
    await expect(viewer.pageElement(2)).toHaveCSS("overflow", "hidden");
  });

  test("drag_ShouldLeaveRegionOnEveryPage_WhenUserMovesIt", async ({ page }) => {
    const viewer = await openViewer(page, "mixed-sizes");
    await viewer.addRegion({ id: "a", page: null, rect: start });

    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 30, y: from.y + 10 });

    const moved = { x: 130, y: 110, width: 200, height: 100 };
    expect(await viewer.getRegion("a")).toMatchObject({ page: null, rect: moved });
    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
    await expect(viewer.pageElement(2).locator('[data-region-id="a"]'))
      .toHaveAttribute("data-page-rect", "130,110,200,100");
  });
});

test.describe("moving a region by a distance", () => {
  function moveBy(viewer: Viewer, id: string, deltaX: number, deltaY: number) {
    return viewer.host.evaluate((element: PdfViewerElement, [region, x, y]) =>
      element.moveRegionBy(region as string, x as number, y as number), [id, deltaX, deltaY] as const);
  }

  test("moveRegionBy_ShouldMoveRegionAndReportUserNudge_WhenCalled", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const events = await viewer.recordUpdated();

    const moved = await moveBy(viewer, "a", 15, -20);

    expect(moved.rect).toEqual({ x: 115, y: 80, width: 200, height: 100 });
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "115,80,200,100");
    expect((await events()).map(({ origin, gesture, previous }) => [origin, gesture, previous.rect]))
      .toEqual([["user", "nudge", start]]);
  });

  test("moveRegionBy_ShouldStopAtPageEdge_WhenDistanceWouldPassIt", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    const moved = await moveBy(viewer, "a", -500, 5_000);

    // The page is 792 units high, so a region 100 high can go no lower than 692.
    expect(moved.rect).toEqual({ x: 0, y: 692, width: 200, height: 100 });
  });

  test("moveRegionBy_ShouldMoveAsDisplayed_WhenPageIsRotated", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.setRotation(90);
    await viewer.addRegion({ id: "a", page: 1, rect: start });
    const before = (await viewer.region("a").boundingBox())!;

    await moveBy(viewer, "a", 10, 0);

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,90,200,100");
    const after = (await viewer.region("a").boundingBox())!;
    expect([after.x - before.x, after.y - before.y].map(Math.round)).toEqual([10, 0]);
  });

  test("moveRegionBy_ShouldKeepRegionOnItsOwnPage_WhenThatPageIsNotDisplayed", async ({ page }) => {
    const viewer = await openViewer(page, "mixed-sizes");
    const second = await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(2));
    await viewer.addRegion({ id: "a", page: 2, rect: { x: 10, y: 10, width: 50, height: 50 } });

    const moved = await moveBy(viewer, "a", 5_000, 5_000);

    expect(second.width).not.toBe(612);
    expect(moved.rect).toEqual({ x: second.width - 50, y: second.height - 50, width: 50, height: 50 });
    await expect(viewer.host).toHaveAttribute("data-current-page", "1");
  });

  test("moveRegionBy_ShouldKeepRegionOnDisplayedPage_WhenRegionIsOnEveryPage", async ({ page }) => {
    const viewer = await openViewer(page, "mixed-sizes");
    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
    const second = await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(2));
    await viewer.addRegion({ id: "a", page: null, rect: { x: 10, y: 10, width: 50, height: 50 } });

    const moved = await moveBy(viewer, "a", 5_000, 5_000);

    expect(moved.rect).toEqual({ x: second.width - 50, y: second.height - 50, width: 50, height: 50 });
  });

  test("moveRegionBy_ShouldKeepRegionOnItsNewPage_WhenItChangesPagesWhileItsPageLoads", async ({ page }) => {
    const viewer = await openViewer(page, "mixed-sizes");
    const [second, third] = await viewer.host.evaluate((element: PdfViewerElement) =>
      Promise.all([element.getPageInfo(2), element.getPageInfo(3)]));
    await viewer.addRegion({ id: "a", page: 3, rect: { x: 10, y: 10, width: 50, height: 50 } });

    const moved = await viewer.host.evaluate((element: PdfViewerElement) => {
      const moving = element.moveRegionBy("a", 5_000, 5_000);
      element.updateRegion("a", { page: 2 });
      return moving;
    });

    expect([second.width, second.height]).not.toEqual([third.width, third.height]);
    expect(moved.page).toBe(2);
    expect(moved.rect).toEqual({ x: second.width - 50, y: second.height - 50, width: 50, height: 50 });
  });

  test("moveRegionBy_ShouldRoundToWholeUnits_WhenRoundingIsOn", async ({ page }) => {
    const viewer = await openViewer(page);
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ roundCoordinates: true }));
    await viewer.addRegion({ id: "a", page: 1, rect: start });

    const moved = await moveBy(viewer, "a", 2.6, 0);

    expect(moved.rect).toEqual({ ...start, x: 103 });
  });

  for (const [state, values] of [["Locked", { locked: true }], ["Hidden", { hidden: true }]] as const) {
    test(`moveRegionBy_ShouldLeaveRegionInPlace_When${state}`, async ({ page }) => {
      const viewer = await openViewer(page);
      await viewer.addRegion({ id: "a", page: 1, rect: start, ...values });
      const events = await viewer.recordUpdated();

      const moved = await moveBy(viewer, "a", 15, 0);

      expect(moved.rect).toEqual(start);
      expect(await events()).toEqual([]);
    });
  }

  test("moveRegionBy_ShouldReject_WhenRegionDoesNotExist", async ({ page }) => {
    const viewer = await openViewer(page);

    await expect(moveBy(viewer, "missing", 1, 1)).rejects.toThrow(/No region with id "missing"/);
  });
});
