import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { NewPageRegion } from "../../src/region-store.js";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { PageLayout } from "../../src/viewer-options.js";
import { fixtureUrl, openViewer, Viewer } from "./support.js";

// Timings are taken inside the page, so Playwright's round trips don't count. Each budget is several times what the
// action took when written, which leaves room for a slow or busy machine, while a change in how the cost grows with
// the number of regions still fails. Interactions are measured up to a forced layout rather than the next frame,
// because waiting for a frame adds up to a frame's worth of idle time that isn't the viewer's work.

/**
 * An interaction's own script time, and its total once the layout it leaves behind is included. Layout dominates the
 * total, so the script time gets a tight budget of its own, or extra script work would hide inside the total's margin.
 */
interface Timing {
  script: number;
  total: number;
}

interface PerformanceHelpers {
  /** Regions spread evenly over a letter-sized page, with ids from "region-<firstIndex>" onward (by default 0). */
  grid(count: number, page: number, firstIndex?: number): NewPageRegion[];
  /** Brings style and layout up to date, so their cost counts toward the measured action. */
  layout(): void;
  /** Resolves after the next frame has painted. */
  nextFrame(): Promise<void>;
  /** Timings that listeners collect during a gesture. */
  samples: Timing[];
}

declare global {
  interface Window {
    // Optional: only this spec's pages set it, but the global declaration applies to every file in the project.
    perf?: PerformanceHelpers;
  }
}

test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    window.perf = {
      grid(count, page, firstIndex = 0) {
        const columns = Math.ceil(Math.sqrt(count));
        const width = 612 / columns;
        const height = 792 / columns;
        return Array.from({ length: count }, (_, index) => {
          const x = (index % columns) * width;
          const y = Math.floor(index / columns) * height;
          return { id: `region-${firstIndex + index}`, page, rect: { x, y, width: width / 2, height: height / 2 } };
        });
      },
      layout() {
        document.querySelector("tb-pdf-viewer")!.getBoundingClientRect();
      },
      nextFrame() {
        return new Promise((resolve) => requestAnimationFrame(() => setTimeout(resolve)));
      },
      samples: [],
    };
  });
});

function expectWithinBudget(measured: number, budget: number, part = ""): void {
  console.log(`${test.info().title}${part}: ${measured.toFixed(1)} ms, budget ${budget} ms`);
  expect(measured).toBeLessThanOrEqual(budget);
}

function expectTimingsWithinBudget(timings: Timing[], scriptBudget: number, totalBudget: number): void {
  expectWithinBudget(median(timings.map((timing) => timing.script)), scriptBudget, " (script)");
  expectWithinBudget(median(timings.map((timing) => timing.total)), totalBudget, " (total)");
}

function median(values: number[]): number {
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.floor(sorted.length / 2)]!;
}

async function openWithRegions(page: Page, count: number, layout: PageLayout = "continuous"): Promise<Viewer> {
  const viewer = await openViewer(page, { initialZoom: 1, layout });
  await viewer.host.evaluate(async (element: PdfViewerElement, value) => {
    element.setRegions(window.perf!.grid(value, 1));
    await window.perf!.nextFrame();
  }, count);
  return viewer;
}

/**
 * Collects each pointer move's timings in perf.samples. Script time is measured from the window's capturing listener,
 * which runs first, to its bubbling listener, which runs last.
 */
async function recordMoveTimings(page: Page): Promise<void> {
  await page.evaluate(() => {
    let start = 0;
    window.addEventListener("pointermove", () => start = performance.now(), { capture: true });
    window.addEventListener("pointermove", () => {
      const script = performance.now() - start;
      window.perf!.layout();
      window.perf!.samples.push({ script, total: performance.now() - start });
    });
  });
}

test("open_ShouldShowFirstPageWithinBudget_WhenViewerIsNew", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  const time = await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
    const start = performance.now();
    await element.open({ kind: "url", url });
    return performance.now() - start;
  }, fixtureUrl("letter"));

  await expect(viewer.pageElement()).toHaveAttribute("data-page-state", "rendered");
  expectWithinBudget(time, 500);
});

for (const [count, budget] of [[1_000, 60], [5_000, 250], [10_000, 450]] as const) {
  test(`setRegions_ShouldPaintWithinBudget_WhenGiven${count}Regions`, async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    const time = await viewer.host.evaluate(async (element: PdfViewerElement, value) => {
      const regions = window.perf!.grid(value, 1);
      const start = performance.now();
      element.setRegions(regions);
      await window.perf!.nextFrame();
      return performance.now() - start;
    }, count);

    await expect(viewer.pageElement()).toHaveAttribute("data-region-count", String(count));
    expectWithinBudget(time, budget);
  });
}

test("setRegions_ShouldPaintWithinBudget_WhenGiven5000RegionsWithApplicationFields", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const appData = (index: number) => ({ section: String(index % 7), step: "1", owner: "a" });
    const regions = window.perf!.grid(5_000, 1)
      .map((region, index) => ({ ...region, kind: "heading", cssClass: "emphasized", appData: appData(index) }));
    const start = performance.now();
    element.setRegions(regions);
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement().locator('[data-app-section="3"]')).not.toHaveCount(0);
  expectWithinBudget(time, 250);
});

test("applyRegions_ShouldPaintWithinBudget_WhenBatchChanges2000Of5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const regions = window.perf!.grid(5_000, 1);
    const upsert = regions.slice(0, 1_000).map((region) => ({ ...region, locked: true }));
    const remove = regions.slice(4_000).map(({ id }) => id);
    const start = performance.now();
    element.applyRegions({ upsert, remove });
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "4000");
  expectWithinBudget(time, 75);
});

test("addRegion_ShouldPaintWithinBudget_WhenAdding1000RegionsOneAtATime", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const regions = window.perf!.grid(1_000, 1, 5_000);
    const start = performance.now();
    regions.forEach((region) => element.addRegion(region));
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "6000");
  expectWithinBudget(time, 100);
});

test("selectRegion_ShouldStayWithinBudget_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);

  const samples = await viewer.host.evaluate((element: PdfViewerElement) => Array.from({ length: 50 }, (_, index) => {
    const start = performance.now();
    element.selectRegion(`region-${index * 100}`);
    window.perf!.layout();
    return performance.now() - start;
  }));

  await expect(viewer.region("region-4900")).toHaveAttribute("aria-selected", "true");
  expectWithinBudget(median(samples), 1);
});

test("selectRegions_ShouldPaintWithinBudget_WhenSelectingAll5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const ids = element.getRegions().map(({ id }) => id);
    const start = performance.now();
    element.selectRegions(ids);
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement().locator('[aria-selected="true"]')).toHaveCount(5_000);
  expectWithinBudget(time, 250);
});

test("readOnly_ShouldTurnOnAndOffWithinBudget_WhenPageHas5000RegionsAndEveryTenthStaysEditable", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    element.setRegions(window.perf!.grid(5_000, 1)
      .map((region, index) => ({ ...region, editableWhenReadOnly: index % 10 === 0 })));
    await window.perf!.nextFrame();
  });

  const samples = await viewer.host.evaluate((element: PdfViewerElement) => Array.from({ length: 20 }, (_, index) => {
    const start = performance.now();
    element.readOnly = index % 2 === 0;
    window.perf!.layout();
    return performance.now() - start;
  }));

  await expect(viewer.host).toHaveAttribute("data-readonly", "false");
  expectWithinBudget(median(samples), 100);
});

test("arrowKey_ShouldMoveFocusWithinBudget_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);
  await viewer.region("region-0").focus();

  const samples = await viewer.host.evaluate(() => Array.from({ length: 50 }, () => {
    const start = performance.now();
    document.activeElement!.dispatchEvent(new KeyboardEvent("keydown", { key: "ArrowDown", bubbles: true }));
    window.perf!.layout();
    return performance.now() - start;
  }));

  await expect(viewer.region("region-50")).toBeFocused();
  expectWithinBudget(median(samples), 2);
});

test("arrowKey_ShouldMoveFocusWithinBudget_WhenPageHas5000RegionsInFocusOrder", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  // The focus order shuffles the grid, so every press has to sort the regions fully, as for an application's own list.
  // 7919 is prime, so the order reaches every region once, and 50 presses from region-0 end on region-3950.
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    element.setRegions(window.perf!.grid(5_000, 1)
      .map((region, index) => ({ ...region, focusOrder: (index * 7_919) % 5_000 })));
    await window.perf!.nextFrame();
  });
  await viewer.region("region-0").focus();

  const samples = await viewer.host.evaluate(() => Array.from({ length: 50 }, () => {
    const start = performance.now();
    document.activeElement!.dispatchEvent(new KeyboardEvent("keydown", { key: "ArrowDown", bubbles: true }));
    window.perf!.layout();
    return performance.now() - start;
  }));

  await expect(viewer.region("region-3950")).toBeFocused();
  expectWithinBudget(median(samples), 2);
});

test("altArrowKey_ShouldShowMoveWithinBudget_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);
  await viewer.region("region-0").focus();

  const samples = await viewer.host.evaluate(() => Array.from({ length: 50 }, () => {
    const start = performance.now();
    const press = { key: "ArrowRight", altKey: true, bubbles: true };
    document.activeElement!.dispatchEvent(new KeyboardEvent("keydown", press));
    const script = performance.now() - start;
    window.perf!.layout();
    return { script, total: performance.now() - start };
  }));
  // Releasing Alt ends the run, which the store then gets as one change.
  await page.evaluate(() => window.dispatchEvent(new KeyboardEvent("keyup", { key: "Alt" })));

  await expect(viewer.region("region-0")).toHaveAttribute("data-page-rect", /^50,/);
  expectTimingsWithinBudget(samples, 1, 10);
});

test("updateRegion_ShouldStayWithinBudget_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);

  const samples = await viewer.host.evaluate((element: PdfViewerElement) => Array.from({ length: 50 }, (_, index) => {
    const start = performance.now();
    element.updateRegion(`region-${index * 100}`, { rect: { x: index, y: index, width: 20, height: 20 } });
    const script = performance.now() - start;
    window.perf!.layout();
    return { script, total: performance.now() - start };
  }));

  await expect(viewer.region("region-4900")).toHaveAttribute("data-page-rect", "49,49,20,20");
  expectTimingsWithinBudget(samples, 0.5, 10);
});

test("drag_ShouldStayWithinBudgetPerMove_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);
  await recordMoveTimings(page);
  const from = await viewer.center(viewer.region("region-0"));

  await viewer.drag(from, { x: from.x + 200, y: from.y + 150 }, 40);

  const samples = await page.evaluate(() => window.perf!.samples);
  expect(samples.length).toBeGreaterThanOrEqual(40);
  await expect(viewer.region("region-0")).not.toHaveAttribute("data-page-rect", /^0,0,/);
  expectTimingsWithinBudget(samples, 1, 10);
});

test("drawRect_ShouldStayWithinBudgetPerMove_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);
  // The regions cover the page, and a press on one would select it rather than draw.
  await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ drawOverRegions: true }));
  await viewer.setTool("draw-rect");
  await recordMoveTimings(page);
  const from = await viewer.pagePoint(0.1, 0.1);

  await viewer.drag(from, { x: from.x + 200, y: from.y + 150 }, 40);

  const samples = await page.evaluate(() => window.perf!.samples);
  expect(samples.length).toBeGreaterThanOrEqual(40);
  await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "5001");
  expectTimingsWithinBudget(samples, 1, 2);
});

test("setZoom_ShouldRepaintWithinBudget_WhenPageHas5000Regions", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000);

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const start = performance.now();
    await element.setZoom(2);
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement()).toHaveAttribute("data-render-scale", "2");
  expectWithinBudget(time, 250);
});

test("setZoom_ShouldRepaintWithinBudget_WhenPageHas5000RegionsWithBordersInPageUnits", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    element.setRegions(window.perf!.grid(5_000, 1).map((region) => ({ ...region, style: { borderWidth: 1 } })));
    await window.perf!.nextFrame();
  });

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const start = performance.now();
    await element.setZoom(2);
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement()).toHaveAttribute("data-render-scale", "2");
  expectWithinBudget(time, 150);
});

test("goToPage_ShouldShowPageWithinBudget_WhenPagesHave5000RegionsEach", async ({ page }) => {
  const viewer = await openWithRegions(page, 5_000, "single-page");
  await viewer.host.evaluate((element: PdfViewerElement) => {
    window.perf!.grid(5_000, 2, 5_000).forEach((region) => element.addRegion(region));
  });

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const start = performance.now();
    await element.goToPage(2);
    await window.perf!.nextFrame();
    return performance.now() - start;
  });

  await expect(viewer.pageElement(2)).toHaveAttribute("data-region-count", "5000");
  expectWithinBudget(time, 250);
});

test("goToPage_ShouldShowTextWithinBudget_WhenPageHas3000TextRuns", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" }, "dense-text");

  const { time, textState } = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const start = performance.now();
    await element.goToPage(2);
    const pageElement = element.querySelector<HTMLElement>(".tb-pdf-page")!;
    while (pageElement.dataset.textState === "pending") {
      await window.perf!.nextFrame();
    }
    return { time: performance.now() - start, textState: pageElement.dataset.textState };
  });

  expect(textState).toBe("ready");
  expect(await viewer.pageElement(2).locator(".textLayer span").count()).toBeGreaterThanOrEqual(3_000);
  expectWithinBudget(time, 600);
});

test("goToPage_ShouldShowFarPageWithinBudget_WhenContinuousLayoutHasThousandPages", async ({ page }) => {
  const viewer = await openViewer(page, {}, "thousand-pages");

  const time = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const start = performance.now();
    await element.goToPage(500);
    return performance.now() - start;
  });

  await expect(viewer.pageElement(500)).toHaveAttribute("data-page-state", "rendered");
  expectWithinBudget(time, 150);
});
