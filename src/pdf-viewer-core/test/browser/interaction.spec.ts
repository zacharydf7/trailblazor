import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer } from "./support.js";

const rect = { x: 100, y: 100, width: 200, height: 100 };

declare global {
  interface Window {
    // Optional: only this spec's pages set it, but the global declaration applies to every file in the project.
    windowKeyListeners?: { active: number };
  }
}

test.describe("window listener", () => {
  test.beforeEach(async ({ page }) => {
    // Counts capturing keydown listeners on the window, however they are later removed.
    await page.addInitScript(() => {
      const state = { active: 0 };
      window.windowKeyListeners = state;
      const isCapture = (options?: boolean | EventListenerOptions) =>
        typeof options === "boolean" ? options : options?.capture === true;
      const add = window.addEventListener.bind(window);
      const remove = window.removeEventListener.bind(window);
      window.addEventListener = ((type: string, listener: EventListener, options?: AddEventListenerOptions) => {
        if (type === "keydown" && isCapture(options)) {
          state.active++;
          options?.signal?.addEventListener("abort", () => state.active--);
        }
        add(type, listener, options);
      }) as typeof window.addEventListener;
      window.removeEventListener = ((type: string, listener: EventListener, options?: EventListenerOptions) => {
        if (type === "keydown" && isCapture(options)) {
          state.active--;
        }
        remove(type, listener, options);
      }) as typeof window.removeEventListener;
    });
  });

  test("window_ShouldHaveOneCapturingListenerOnlyWhileDragging_WhenPagesHaveChanged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "mixed-sizes");
    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      await element.goToPage(2);
      await element.goToPage(1);
    });
    await viewer.waitForPage(1);
    await viewer.addRegion({ id: "a", page: 1, rect });
    const active = () => page.evaluate(() => window.windowKeyListeners!.active);
    const before = await active();

    const from = await viewer.center(viewer.region("a"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 20, from.y + 20);
    const during = await active();
    await page.mouse.up();

    expect([before, during, await active()]).toEqual([0, 1, 0]);
  });

  test("window_ShouldHaveNoCapturingListener_WhenDocumentClosesDuringDrag", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });

    const from = await viewer.center(viewer.region("a"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 20, from.y + 20);
    const active = () => page.evaluate(() => window.windowKeyListeners!.active);
    const during = await active();
    await viewer.host.evaluate((element: PdfViewerElement) => element.close());
    const afterClose = await active();
    await page.mouse.up();

    expect([during, afterClose]).toEqual([1, 0]);
  });
});

test.describe("what catches the pointer", () => {
  const cases = [["select", false, true], ["draw-rect", false, true], ["draw-rect", true, false],
    ["none", false, false]];
  for (const [tool, drawOverRegions, catches] of cases as ["select" | "draw-rect" | "none", boolean, boolean][]) {
    const over = drawOverRegions ? "WithDrawOverRegions" : "";
    test(`region_Should${catches ? "" : "Not"}CatchPointer_WhenToolIs${tool}${over}`, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1, drawOverRegions });
      await viewer.addRegion({ id: "a", page: 1, rect });
      await viewer.setTool(tool);

      const center = await viewer.center(viewer.region("a"));
      const hit = await page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.hasAttribute("data-region-id"),
        center);

      expect(hit).toBe(catches);
    });
  }

  test("drawTool_ShouldMoveRegionAndDrawNothing_WhenRegionIsDragged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.setTool("draw-rect");

    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 40, y: from.y });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "140,100,200,100");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
    await expect(page.locator("[data-region-id]")).toHaveCount(1);
  });

  test("drawTool_ShouldDrawBesideSelectedRegionsCorner_WhenItShowsNoHandles", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.setTool("draw-rect");
    await viewer.region("a").click();
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");

    const box = (await viewer.region("a").boundingBox())!;
    await viewer.drag({ x: box.x - 6, y: box.y - 6 }, { x: box.x - 60, y: box.y - 60 });

    await expect(page.locator(".tb-pdf-handle")).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("drawTool_ShouldDrawOverRegion_WhenDrawOverRegionsIsTurnedOnWhileToolIsActive", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.setTool("draw-rect");
    await viewer.region("a").click();

    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ drawOverRegions: true }));
    const from = await viewer.center(viewer.region("a"));
    await viewer.drag(from, { x: from.x + 40, y: from.y + 40 });

    await expect(page.locator("[data-region-id]")).toHaveCount(2);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("region_ShouldNotBeTabStop_WhenToolIsNone", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });

    await viewer.setTool("none");

    await expect(viewer.region("a")).toHaveAttribute("tabindex", "-1");
  });
});

test.describe("presses outside the viewer", () => {
  /** Adds a button after the viewer, outside it, and returns it. */
  async function addOutsideButton(page: Page) {
    await page.evaluate(() => {
      const button = document.createElement("button");
      button.id = "outside";
      button.textContent = "Outside";
      document.body.append(button);
    });
    return page.locator("#outside");
  }

  test("outsidePress_ShouldClearSelection_WhenClearSelectionOnOutsidePressIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, clearSelectionOnOutsidePress: true });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.region("a").click();
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
    const selections = await viewer.recordEvents("tb-pdf-selection-change");

    await (await addOutsideButton(page)).click();

    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    expect(await selections()).toMatchObject([{ origin: "user", ids: [] }]);
  });

  test("outsidePress_ShouldKeepSelection_WhenClearSelectionOnOutsidePressIsOff", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.region("a").click();

    await (await addOutsideButton(page)).click();

    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  test("outsidePress_ShouldKeepSelection_WhenViewerIsReadOnly", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, clearSelectionOnOutsidePress: true });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.selectRegion("a");
      element.readOnly = true;
    });

    await (await addOutsideButton(page)).click();

    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  test("insidePress_ShouldKeepSelection_WhenViewerIsInsideShadowRoot", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, clearSelectionOnOutsidePress: true });
    await viewer.addRegion({ id: "a", page: 1, rect });

    const selected = await viewer.host.evaluate((element: PdfViewerElement) => {
      const shadowHost = document.createElement("div");
      element.replaceWith(shadowHost);
      shadowHost.attachShadow({ mode: "open" }).append(element);
      element.selectRegion("a");
      element.querySelector(".tb-pdf-viewport")!
        .dispatchEvent(new PointerEvent("pointerdown", { bubbles: true, composed: true, button: 0 }));
      return element.selectedRegionIds;
    });

    expect(selected).toEqual(["a"]);
  });

  test("outsidePress_ShouldStillClearSelection_WhenViewerWasMovedInDocument", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, clearSelectionOnOutsidePress: true });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.parentElement!.append(element);
      element.selectRegion("a");
    });

    await (await addOutsideButton(page)).click();

    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });
});

test.describe("other pointers during a gesture", () => {
  test("drag_ShouldIgnoreAnotherPointer_WhenItMovesAndLiftsOutsidePage", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });

    const from = await viewer.center(viewer.region("a"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 20, from.y + 20);
    await page.locator(".tb-pdf-viewport").evaluate((viewport) => {
      for (const type of ["pointermove", "pointerup", "pointercancel"]) {
        viewport.dispatchEvent(new PointerEvent(type, { pointerId: 99, bubbles: true, clientX: 5, clientY: 5 }));
      }
    });
    await page.mouse.move(from.x + 40, from.y + 40);
    await page.mouse.up();

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "140,140,200,100");
  });
});

test.describe("page change during a gesture", () => {
  test("drawRect_ShouldAddNothing_WhenPageChangesBeforeRelease", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" }, "mixed-sizes");
    await viewer.setTool("draw-rect");
    const events = await viewer.recordAdded();

    const from = await viewer.pagePoint(0.2, 0.2);
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 80, from.y + 80);
    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
    await viewer.waitForPage(2);
    await page.mouse.move(from.x + 100, from.y + 100);
    await page.mouse.up();

    expect(await events()).toEqual([]);
    expect(await viewer.getRegions()).toEqual([]);
  });

  test("move_ShouldReportNothing_WhenPageChangesBeforeRelease", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" }, "mixed-sizes");
    await viewer.addRegion({ id: "a", page: 1, rect });
    const events = await viewer.recordUpdated();

    const from = await viewer.center(viewer.region("a"));
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 40, from.y + 40);
    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
    await viewer.waitForPage(2);
    await page.mouse.move(from.x + 60, from.y + 60);
    await page.mouse.up();

    expect(await events()).toEqual([]);
    expect((await viewer.getRegion("a"))!.rect).toEqual(rect);
  });
});

test.describe("read-only mode", () => {
  async function setReadOnly(viewer: Awaited<ReturnType<typeof openViewer>>, readOnly: boolean): Promise<void> {
    await viewer.host.evaluate((element: PdfViewerElement, value) => { element.readOnly = value; }, readOnly);
  }

  test("readOnly_ShouldShowAsAttributeAndKeepTool_WhenTurnedOnAndOff", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");
    const initially = await viewer.host.getAttribute("data-readonly");

    await setReadOnly(viewer, true);
    const whileOn = [await viewer.host.getAttribute("data-readonly"), await viewer.host.getAttribute("data-tool")];
    await setReadOnly(viewer, false);

    expect([initially, whileOn]).toEqual(["false", ["true", "draw-rect"]]);
    await expect(viewer.host).toHaveAttribute("data-readonly", "false");
  });

  test("readOnly_ShouldIgnorePressAndDrag_WhenUserActsOnRegion", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    const from = await viewer.center(viewer.region("a"));
    await setReadOnly(viewer, true);

    await viewer.drag(from, { x: from.x + 40, y: from.y + 40 });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
  });

  test("readOnly_ShouldIgnoreKeys_WhenRegionHadFocusBeforeItWasTurnedOn", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.region("a").click();
    await setReadOnly(viewer, true);

    for (const key of ["Alt+ArrowRight", "Alt+Shift+ArrowRight", "Delete", "Escape"]) {
      await page.keyboard.press(key);
    }

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  test("readOnly_ShouldDrawNothing_WhenDrawToolIsChosen", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");
    await setReadOnly(viewer, true);

    await viewer.drag(await viewer.pagePoint(0.2, 0.2), await viewer.pagePoint(0.4, 0.3));

    await expect(page.locator("[data-region-id], [data-draft-id], [data-draft]")).toHaveCount(0);
  });

  test("readOnly_ShouldLeaveRegionsAndSelectionUnchanged_WhenTurnedOnAndOff", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.host.evaluate((element: PdfViewerElement, value) => {
      element.setRegions([
        { id: "a", page: 1, rect: value }, { id: "locked", page: 1, rect: value, locked: true },
        { id: "fixed", page: 1, rect: value, selectable: false }, { id: "hidden", page: 2, rect: value, hidden: true },
      ]);
      element.selectRegions(["a", "locked"]);
    }, rect);
    const before = await viewer.getRegions();
    const regionChanges = await viewer.recordEvents("tb-pdf-regions-changed");
    const selectionChanges = await viewer.recordEvents("tb-pdf-selection-change");

    await setReadOnly(viewer, true);
    await setReadOnly(viewer, false);

    expect(await viewer.getRegions()).toEqual(before);
    expect(await viewer.host.evaluate((element: PdfViewerElement) => element.selectedRegionIds))
      .toEqual(["a", "locked"]);
    expect([await regionChanges(), await selectionChanges()]).toEqual([[], []]);
  });

  test("readOnly_ShouldLetChosenToolWorkAgain_WhenTurnedOff", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setTool("draw-rect");
    await setReadOnly(viewer, true);

    await setReadOnly(viewer, false);
    await viewer.drag(await viewer.pagePoint(0.2, 0.2), await viewer.pagePoint(0.4, 0.3));

    await expect(page.locator("[data-region-id]")).toHaveCount(1);
  });

  test("readOnly_ShouldHideHandlesUntilTurnedOff_WhenRegionIsSelected", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.region("a").click();
    await expect(page.locator("[data-handle]")).toHaveCount(8);

    await setReadOnly(viewer, true);
    const whileOn = await page.locator("[data-handle]").count();
    await setReadOnly(viewer, false);

    expect(whileOn).toBe(0);
    await expect(page.locator("[data-handle]")).toHaveCount(8);
  });

  test("readOnly_ShouldEndDragWithoutChange_WhenTurnedOnDuringIt", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    const events = await viewer.recordUpdated();
    const from = await viewer.center(viewer.region("a"));

    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x + 40, from.y + 40);
    await setReadOnly(viewer, true);
    await page.mouse.move(from.x + 60, from.y + 60);
    await page.mouse.up();

    expect(await events()).toEqual([]);
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "100,100,200,100");
  });

  test("readOnly_ShouldLetUserMoveOnlyRegionMarkedEditable_WhenBothAreDragged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "plain", page: 1, rect });
    await viewer.addRegion({ id: "editable", page: 1, rect: { ...rect, y: 400 }, editableWhenReadOnly: true });
    await setReadOnly(viewer, true);

    for (const id of ["plain", "editable"]) {
      const from = await viewer.center(viewer.region(id));
      await viewer.drag(from, { x: from.x + 40, y: from.y });
    }

    await expect(viewer.region("plain")).toHaveAttribute("data-page-rect", "100,100,200,100");
    await expect(viewer.region("editable")).toHaveAttribute("data-page-rect", "140,400,200,100");
    await expect(viewer.region("plain")).toHaveAttribute("data-editable-when-read-only", "false");
    await expect(viewer.region("editable")).toHaveAttribute("data-editable-when-read-only", "true");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "editable");
  });

  for (const tool of ["draw-rect", "none"] as const) {
    test(`readOnly_ShouldLetUserMoveRegionMarkedEditable_WhenChosenToolIs${tool}`, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1 });
      await viewer.setTool(tool);
      await viewer.addRegion({ id: "editable", page: 1, rect, editableWhenReadOnly: true });
      await setReadOnly(viewer, true);

      const from = await viewer.center(viewer.region("editable"));
      await viewer.drag(from, { x: from.x + 40, y: from.y });

      await expect(viewer.region("editable")).toHaveAttribute("data-page-rect", "140,100,200,100");
      await expect(viewer.host).toHaveAttribute("data-selected-region", "editable");
      await expect(page.locator("[data-region-id]")).toHaveCount(1);
    });
  }

  test("readOnly_ShouldShowHandlesAndTakeKeys_WhenSelectedRegionIsMarkedEditable", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "editable", page: 1, rect, editableWhenReadOnly: true });
    await setReadOnly(viewer, true);

    await viewer.region("editable").click();
    await page.keyboard.press("Alt+ArrowRight");

    await expect(page.locator("[data-handle]")).toHaveCount(8);
    await expect(viewer.region("editable")).toHaveAttribute("data-page-rect", "101,100,200,100");
  });

  test("readOnly_ShouldLeaveOnlyEditableRegionAsTabStop_WhenTurnedOn", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "plain", page: 1, rect });
    await viewer.addRegion({ id: "editable", page: 1, rect: { ...rect, y: 400 }, editableWhenReadOnly: true });

    await setReadOnly(viewer, true);

    await expect(viewer.region("plain")).toHaveAttribute("tabindex", "-1");
    await expect(viewer.region("editable")).toHaveAttribute("tabindex", "0");
  });

  test("readOnly_ShouldKeepSelection_WhenEmptyPageAreaIsPressed", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("a"));
    await setReadOnly(viewer, true);

    const empty = await viewer.pagePoint(0.9, 0.9);
    await page.mouse.click(empty.x, empty.y);

    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });

  for (const hitArea of ["fill", "border"] as const) {
    const name = `readOnly_ShouldLetPressReachEditableRegion_WhenSelectedRegionCoversItAndHitAreaIs${hitArea}`;
    test(name, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1, regionHitArea: hitArea });
      await viewer.addRegion({ id: "editable", page: 1, rect, editableWhenReadOnly: true });
      await viewer.addRegion({ id: "cover", page: 1, rect: { x: 50, y: 50, width: 400, height: 300 } });
      await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("cover"));
      await setReadOnly(viewer, true);

      // The top edge, because in the border hit area an unselected region catches the pointer only along its edges.
      const box = (await viewer.region("editable").boundingBox())!;
      await page.mouse.click(box.x + box.width / 2, box.y + 1);

      await expect(viewer.host).toHaveAttribute("data-selected-region", "editable");
    });
  }

  test("readOnly_ShouldStillApplyChanges_WhenApplicationMakesThem", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await setReadOnly(viewer, true);

    await viewer.host.evaluate((element: PdfViewerElement) => {
      element.updateRegion("a", { rect: { x: 5, y: 5, width: 20, height: 20 } });
      element.selectRegion("a");
    });

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "5,5,20,20");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "a");
  });
});
