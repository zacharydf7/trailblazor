import type { Locator, Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { fixtureUrl, openViewer, Viewer } from "./support.js";

const thousand = "thousand-pages";
const region = { x: 100, y: 100, width: 200, height: 100 };

async function waitForIdle(viewer: Viewer): Promise<void> {
  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  await expect(viewer.host).not.toHaveAttribute("data-busy");
}

async function mountedPages(viewer: Viewer): Promise<number[]> {
  return viewer.host.evaluate((element) => [...element.querySelectorAll<HTMLElement>(".tb-pdf-page")]
    .filter((page) => page.dataset.mounted === "true").map((page) => Number(page.dataset.pageNumber)));
}

/** Scrolls the viewport so a page's top is this many CSS pixels below the top of the view. */
async function scrollPageTo(page: Page, pageNumber: number, offset: number): Promise<void> {
  await page.locator(".tb-pdf-viewport").evaluate((viewport, [number, by]) => {
    const target = viewport.querySelector<HTMLElement>(`.tb-pdf-page[data-page-number="${number}"]`)!;
    viewport.scrollTop = target.offsetTop - by!;
  }, [pageNumber, offset]);
}

async function goToPage(viewer: Viewer, pageNumber: number): Promise<void> {
  await viewer.host.evaluate((element: PdfViewerElement, value) => element.goToPage(value), pageNumber);
}

/** Where a page turned to stops: just below the viewer's top padding. */
async function turnedPageTop(page: Page): Promise<number> {
  const viewport = page.locator(".tb-pdf-viewport");
  const padding = await viewport.evaluate((element) => parseFloat(getComputedStyle(element).paddingTop));
  return (await viewport.boundingBox())!.y + padding;
}

/** Checks that all of an element is in the scrolling area, give or take the pixel that scrolling rounds to. */
async function expectAllInView(page: Page, locator: Locator): Promise<void> {
  const view = (await page.locator(".tb-pdf-viewport").boundingBox())!;
  const box = (await locator.boundingBox())!;
  expect(box.y).toBeGreaterThanOrEqual(view.y - 1);
  expect(box.y + box.height).toBeLessThanOrEqual(view.y + view.height + 1);
}

test.describe("pages", () => {
  test("pages_ShouldEachBeGroupNamedForItsPlace_WhenLayoutIsContinuous", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    for (const number of [1, 2, 3]) {
      await expect(page.getByRole("group", { name: `Page ${number} of 3`, exact: true })).toHaveCount(1);
    }
    await expect(viewer.host).toHaveAttribute("data-layout", "continuous");
  });

  test("layout_ShouldMountOnlyPagesNearView_WhenDocumentIsLong", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await waitForIdle(viewer);

    await expect(page.locator(".tb-pdf-page")).toHaveCount(1000);
    const mounted = await mountedPages(viewer);
    expect(mounted[0]).toBe(1);
    expect(mounted.length).toBeLessThanOrEqual(4);
    await expect(viewer.pageElement(500)).toHaveAttribute("data-mounted", "false");
    await expect(viewer.pageElement(500)).not.toHaveAttribute("data-page-state");
  });

  test("pageSize_ShouldBecomeItsOwn_WhenPageOfAnotherSizeMounts", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ initialZoom: 1 }));
    await viewer.open("mixed-sizes", 3);

    await goToPage(viewer, 1);

    const box = (await viewer.pageElement(1).boundingBox())!;
    expect([Math.round(box.width), Math.round(box.height)]).toEqual([612, 792]);
    expect(Math.abs(box.y - await turnedPageTop(page))).toBeLessThanOrEqual(1);
  });

  test("pageToClient_ShouldReturnUndefined_WhenPageIsNotMounted", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);

    const point = await viewer.host.evaluate((element: PdfViewerElement) => element.pageToClient(500, { x: 0, y: 0 }));

    expect(point).toBeUndefined();
  });
});

test.describe("current page", () => {
  test("scroll_ShouldMakePageCurrentAndAnnounceIt_WhenItTakesUpMostOfView", async ({ page }) => {
    const viewer = await openViewer(page, {});
    const changes = await viewer.recordEvents("tb-pdf-page-change");

    await scrollPageTo(page, 2, 300);

    await expect(viewer.host).toHaveAttribute("data-current-page", "2");
    await expect(page.locator(".tb-pdf-announcer")).toHaveText("Page 2 of 3");
    expect(await changes()).toEqual([{ page: 2 }]);
  });

  test("scroll_ShouldKeepCurrentPage_WhenNextPageTakesUpLessOfView", async ({ page }) => {
    const viewer = await openViewer(page, {});

    await scrollPageTo(page, 2, 500);
    await waitForIdle(viewer);

    await expect(viewer.host).toHaveAttribute("data-current-page", "1");
  });

  test("goToPage_ShouldScrollPageTopToTopOfViewAndResolveOncePainted_WhenLayoutIsContinuous", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);

    const state = await viewer.host.evaluate(async (element: PdfViewerElement) => {
      await element.goToPage(700);
      return element.querySelector<HTMLElement>(".tb-pdf-page[data-page-number='700']")!.dataset.pageState;
    });

    expect(state).toBe("rendered");
    await expect(viewer.host).toHaveAttribute("data-current-page", "700");
    const box = (await viewer.pageElement(700).boundingBox())!;
    expect(Math.abs(box.y - await turnedPageTop(page))).toBeLessThanOrEqual(1);
  });

  test("goToPage_ShouldKeepPageTurnedTo_WhenItIsAllInViewButNotFirst", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 0.25 }, thousand);

    await goToPage(viewer, 1000);
    await waitForIdle(viewer);

    await expect(viewer.host).toHaveAttribute("data-current-page", "1000");
    await expect(viewer.pageElement(999)).toBeInViewport({ ratio: 1 });
  });

  test("zoom_ShouldKeepCurrentPageAtTopOfView_WhenLayoutIsContinuous", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await goToPage(viewer, 300);

    await viewer.setZoom(0.5);

    await expect(viewer.host).toHaveAttribute("data-current-page", "300");
    const box = (await viewer.pageElement(300).boundingBox())!;
    expect(Math.abs(box.y - await turnedPageTop(page))).toBeLessThanOrEqual(1);
  });

  test("layout_ShouldRebuildOnCurrentPage_WhenSwitchedAndSwitchedBack", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await goToPage(viewer, 2);

    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ layout: "single-page" }));
    await viewer.waitForPage(2);
    const single = await page.locator(".tb-pdf-page").evaluateAll((pages) => pages.map((each) =>
      (each as HTMLElement).dataset.pageNumber));
    await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ layout: "continuous" }));
    await viewer.waitForPage(2);

    expect(single).toEqual(["2"]);
    await expect(viewer.host).toHaveAttribute("data-layout", "continuous");
    await expect(page.locator(".tb-pdf-page")).toHaveCount(3);
    await expect(viewer.host).toHaveAttribute("data-current-page", "2");
  });
});

test.describe("canvas budget", () => {
  for (const budget of [12 * 2 ** 20, undefined]) {
    test(`scroll_ShouldKeepCanvasesWithinBudget_WhenScrollingThroughThousandPagesWith${budget ?? "Default"}Budget`,
      async ({ page }) => {
        const viewer = await openViewer(page, budget === undefined ? {} : { canvasBudget: budget }, thousand);
        await waitForIdle(viewer);

        const result = await viewer.host.evaluate(async (element: PdfViewerElement) => {
          const viewport = element.querySelector<HTMLElement>(".tb-pdf-viewport")!;
          let reported = Number(element.dataset.canvasBytes);
          // Every value the attribute ever had, so a moment over the budget can't slip between two checks.
          new MutationObserver((records) => {
            for (const { oldValue } of records) {
              reported = Math.max(reported, Number(oldValue), Number(element.dataset.canvasBytes));
            }
          }).observe(element, { attributes: true, attributeFilter: ["data-canvas-bytes"], attributeOldValue: true });
          const idle = async () => {
            const start = performance.now();
            while (element.hasAttribute("data-busy") && performance.now() - start < 10_000) {
              await new Promise((resolve) => setTimeout(resolve, 10));
            }
          };
          let held = 0;
          let mostMounted = 0;
          const unpainted: number[] = [];
          const steps = 40;
          for (let step = 0; step <= steps; step++) {
            viewport.scrollTop = (viewport.scrollHeight - viewport.clientHeight) * step / steps;
            await new Promise(requestAnimationFrame);
            await idle();
            const canvases = [...element.querySelectorAll("canvas")];
            held = Math.max(held, canvases.reduce((total, canvas) => total + canvas.width * canvas.height * 4, 0));
            mostMounted = Math.max(mostMounted, element.querySelectorAll("[data-mounted='true']").length);
            const current = element.querySelector<HTMLElement>(
              `.tb-pdf-page[data-page-number="${element.currentPage}"]`)!;
            if (current.dataset.pageState !== "rendered") {
              unpainted.push(element.currentPage);
            }
          }
          return { reported, held, mostMounted, unpainted, last: element.currentPage };
        });

        const limit = budget ?? 192 * 2 ** 20;
        expect(result.last).toBe(1000);
        expect(result.unpainted).toEqual([]);
        expect(result.reported).toBeLessThanOrEqual(limit);
        expect(result.held).toBeLessThanOrEqual(limit);
        expect(result.mostMounted).toBeLessThanOrEqual(5);
      });
  }

  test("budget_ShouldMountOnlyPagesInView_WhenItHoldsNoMore", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 0.25 }, thousand);
    await waitForIdle(viewer);
    const inView = async () => viewer.host.evaluate((element) => {
      const view = element.querySelector(".tb-pdf-viewport")!.getBoundingClientRect();
      return [...element.querySelectorAll<HTMLElement>(".tb-pdf-page")].filter((each) => {
        const box = each.getBoundingClientRect();
        return box.bottom > view.top && box.top < view.bottom;
      }).map((each) => Number(each.dataset.pageNumber));
    });
    const withMargin = await mountedPages(viewer);
    const visible = await inView();
    const bytes = Number(await viewer.host.getAttribute("data-canvas-bytes")) / withMargin.length;

    await viewer.host.evaluate((element: PdfViewerElement, value) => element.configure({ canvasBudget: value }),
      bytes * visible.length);
    await goToPage(viewer, 500);
    await waitForIdle(viewer);

    expect(withMargin.length).toBeGreaterThan(visible.length);
    expect(await mountedPages(viewer)).toEqual(await inView());
  });

  test("goToPage_ShouldNotRenderPagesPassedOver_WhenAnotherTurnFollowsAtOnce", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    const rendered = await viewer.recordEvents("tb-pdf-page-rendered");

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      void element.goToPage(100);
      await element.goToPage(900);
    });
    await waitForIdle(viewer);

    const pages = (await rendered()).map(({ page: number }) => number);
    expect(pages).toContain(900);
    expect(pages.filter((number) => number < 800)).toEqual([]);
    await expect(viewer.pageElement(100)).toHaveAttribute("data-mounted", "false");
  });
});

test.describe("regions", () => {
  test("regions_ShouldBeInDomOnlyForMountedPages_WhenDocumentIsLong", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await viewer.host.evaluate((element: PdfViewerElement, rect) => element.setRegions([
      { id: "near", page: 1, rect }, { id: "far", page: 900, rect },
    ]), region);

    await expect(viewer.region("near")).toHaveCount(1);
    await expect(viewer.region("far")).toHaveCount(0);
    expect((await viewer.getRegion("far"))?.page).toBe(900);
    await expect(viewer.pageElement(1)).toHaveAttribute("data-region-count", "1");
    await expect(viewer.pageElement(900)).not.toHaveAttribute("data-region-count");

    await goToPage(viewer, 900);
    await waitForIdle(viewer);

    await expect(viewer.region("far")).toHaveCount(1);
    await expect(viewer.region("near")).toHaveCount(0);
    expect(await viewer.getRegions()).toHaveLength(2);
  });

  test("scrollRegionIntoView_ShouldMountItsPageAndShowIt_WhenPageIsNotMounted", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await viewer.addRegion({ id: "far", page: 640, rect: { x: 100, y: 650, width: 200, height: 100 } });

    await viewer.host.evaluate((element: PdfViewerElement) => element.scrollRegionIntoView("far"));

    await expect(viewer.host).toHaveAttribute("data-current-page", "640");
    await expectAllInView(page, viewer.region("far"));
  });

  test("scrollRegionIntoView_ShouldScrollOnlyAsFarAsNeeded_WhenPageIsMounted", async ({ page }) => {
    const viewer = await openViewer(page, {});
    await waitForIdle(viewer);
    await viewer.addRegion({ id: "next", page: 2, rect: { x: 100, y: 30, width: 200, height: 50 } });
    await expect(viewer.region("next")).toHaveCount(1);

    await viewer.host.evaluate((element: PdfViewerElement) => element.scrollRegionIntoView("next"));

    await expectAllInView(page, viewer.region("next"));
    await waitForIdle(viewer);
    await expect(viewer.host).toHaveAttribute("data-current-page", "1");
  });

  test("unassignedRegion_ShouldShowOnCurrentPageOnly_WhenLayoutIsContinuous", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "everywhere", page: null, rect: region });

    await expect(viewer.pageElement(1).locator("[data-region-id='everywhere']")).toHaveCount(1);
    await expect(viewer.region("everywhere")).toHaveCount(1);

    await goToPage(viewer, 2);

    await expect(viewer.pageElement(2).locator("[data-region-id='everywhere']")).toHaveCount(1);
    await expect(viewer.region("everywhere")).toHaveCount(1);
  });

  test("focusedRegion_ShouldKeepItsPageMounted_WhenScrolledOutOfView", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await viewer.addRegion({ id: "focused", page: 1, rect: region });
    await viewer.region("focused").focus();

    await scrollPageTo(page, 50, 0);
    await expect(viewer.host).toHaveAttribute("data-current-page", "50");
    await waitForIdle(viewer);

    await expect(viewer.pageElement(1)).toHaveAttribute("data-mounted", "true");
    await expect(viewer.region("focused")).toBeFocused();
  });
});

test.describe("hidden viewer", () => {
  async function setHidden(viewer: Viewer, hidden: boolean): Promise<void> {
    await viewer.host.evaluate((element, value) => { element.style.display = value ? "none" : ""; }, hidden);
  }

  async function expectPageAtTop(viewer: Viewer, pageNumber: number): Promise<void> {
    await expect(viewer.host).toHaveAttribute("data-current-page", String(pageNumber));
    await viewer.waitForPage(pageNumber);
    await waitForIdle(viewer);
    const box = (await viewer.pageElement(pageNumber).boundingBox())!;
    expect(Math.abs(box.y - await turnedPageTop(viewer.page))).toBeLessThanOrEqual(1);
    await expect(viewer.host).toHaveAttribute("data-current-page", String(pageNumber));
  }

  for (const zoom of ["fit-width", 1] as const) {
    test(`open_ShouldShowRequestedPageOnceShown_WhenViewerOpensHiddenAtZoom${zoom}`, async ({ page }) => {
      const viewer = new Viewer(page);
      await viewer.goto();
      await viewer.host.evaluate((element: PdfViewerElement, value) => element.configure({ initialZoom: value }), zoom);
      await setHidden(viewer, true);

      await viewer.host.evaluate((element: PdfViewerElement, url) => {
        void element.open({ kind: "url", url }, 5);
      }, fixtureUrl(thousand));
      await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
      await setHidden(viewer, false);

      await expectPageAtTop(viewer, 5);
    });
  }

  test("goToPage_ShouldShowPageOnceShown_WhenViewerIsHidden", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await setHidden(viewer, true);

    await goToPage(viewer, 40);
    await setHidden(viewer, false);

    await expectPageAtTop(viewer, 40);
  });

  test("show_ShouldReturnToReadingPosition_WhenViewerWasHiddenAfterScrolling", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    await scrollPageTo(page, 30, -200);
    await expect(viewer.host).toHaveAttribute("data-current-page", "30");
    await waitForIdle(viewer);
    const scrolled = await page.locator(".tb-pdf-viewport").evaluate((viewport) => viewport.scrollTop);

    await setHidden(viewer, true);
    await page.evaluate(() => new Promise(requestAnimationFrame));
    await setHidden(viewer, false);
    await viewer.waitForPage(30);
    await waitForIdle(viewer);

    await expect(viewer.host).toHaveAttribute("data-current-page", "30");
    const restored = await page.locator(".tb-pdf-viewport").evaluate((viewport) => viewport.scrollTop);
    expect(Math.abs(restored - scrolled)).toBeLessThanOrEqual(1);
  });
});

test.describe("fast scrolling", () => {
  test("unassignedRegion_ShouldStayOnItsPage_WhenCurrentPageChangesWhileItHasFocus", async ({ page }) => {
    const viewer = await openViewer(page, {});
    await viewer.addRegion({ id: "everywhere", page: null, rect: region });
    await viewer.region("everywhere").focus();

    await scrollPageTo(page, 2, 300);
    await expect(viewer.host).toHaveAttribute("data-current-page", "2");
    await waitForIdle(viewer);

    await expect(viewer.region("everywhere")).toBeFocused();
    await expect(viewer.pageElement(1).locator("[data-region-id='everywhere']")).toHaveCount(1);

    await page.locator(".tb-pdf-viewport").focus();

    await expect(viewer.pageElement(2).locator("[data-region-id='everywhere']")).toHaveCount(1);
    await expect(viewer.region("everywhere")).toHaveCount(1);
  });

  test("scroll_ShouldAnnounceOnlyPageItRestsOn_WhenScrollingQuicklyAcrossManyPages", async ({ page }) => {
    const viewer = await openViewer(page, {}, thousand);
    const changes = await viewer.recordEvents("tb-pdf-page-change");
    await page.evaluate(() => {
      const announcer = document.querySelector(".tb-pdf-announcer")!;
      const said: string[] = [];
      (window as unknown as { said: string[] }).said = said;
      new MutationObserver(() => {
        if (announcer.textContent !== "") {
          said.push(announcer.textContent!);
        }
      }).observe(announcer, { childList: true, characterData: true, subtree: true });
    });

    await page.locator(".tb-pdf-viewport").evaluate(async (viewport) => {
      for (let pageNumber = 2; pageNumber <= 12; pageNumber++) {
        viewport.scrollTop = viewport.querySelector<HTMLElement>(`[data-page-number="${pageNumber}"]`)!.offsetTop;
        await new Promise(requestAnimationFrame);
        await new Promise(requestAnimationFrame);
      }
    });

    await expect(viewer.host).toHaveAttribute("data-current-page", "12");
    await expect.poll(() => page.evaluate(() => (window as unknown as { said: string[] }).said))
      .toEqual(["Page 12 of 1000"]);
    expect((await changes()).length).toBeGreaterThan(5);
  });

  test("scroll_ShouldLeaveOnlyPagesNearViewMountedWithinBudget_WhenScrollingOnWithoutWaiting", async ({ page }) => {
    const budget = 12 * 2 ** 20;
    const viewer = await openViewer(page, { canvasBudget: budget }, thousand);
    await viewer.host.evaluate((element: PdfViewerElement, rect) => {
      element.setRegions(Array.from({ length: 1000 }, (_, index) => ({ id: `r${index + 1}`, page: index + 1, rect })));
      const store = window as unknown as { most: number };
      store.most = Number(element.dataset.canvasBytes);
      // Every value the attribute ever had, so a moment over the budget can't slip between two checks.
      new MutationObserver((records) => {
        for (const { oldValue } of records) {
          store.most = Math.max(store.most, Number(oldValue), Number(element.dataset.canvasBytes));
        }
      }).observe(element, { attributes: true, attributeFilter: ["data-canvas-bytes"], attributeOldValue: true });
    }, region);

    // A fixed pattern of jumps and short steps, a frame apart, while pages are still loading and painting.
    await page.locator(".tb-pdf-viewport").evaluate(async (viewport) => {
      const range = viewport.scrollHeight - viewport.clientHeight;
      for (let step = 0; step < 60; step++) {
        viewport.scrollTop = step % 3 === 0 ? range * ((step * 37) % 100) / 100 : viewport.scrollTop + 700;
        await new Promise(requestAnimationFrame);
      }
      viewport.scrollTop = range * 0.613;
      await new Promise(requestAnimationFrame);
      await new Promise(requestAnimationFrame);
    });
    await waitForIdle(viewer);

    const state = await viewer.host.evaluate((element: PdfViewerElement) => {
      const viewport = element.querySelector<HTMLElement>(".tb-pdf-viewport")!;
      const top = viewport.scrollTop - viewport.clientHeight;
      const bottom = viewport.scrollTop + 2 * viewport.clientHeight;
      const pages = [...element.querySelectorAll<HTMLElement>(".tb-pdf-page")];
      const pageOf = (each: Element) => Number(each.closest<HTMLElement>(".tb-pdf-page")!.dataset.pageNumber);
      return {
        most: (window as unknown as { most: number }).most,
        current: element.currentPage,
        near: pages.filter((each) => each.offsetTop + each.offsetHeight > top && each.offsetTop < bottom)
          .map(pageOf),
        mounted: pages.filter((each) => each.dataset.mounted === "true")
          .map((each) => ({ page: pageOf(each), state: each.dataset.pageState })),
        regionPages: [...element.querySelectorAll("[data-region-id]")].map(pageOf),
        canvasPages: [...element.querySelectorAll("canvas")].map(pageOf),
      };
    });

    const mountedPages = state.mounted.map(({ page: number }) => number);
    expect(state.most).toBeLessThanOrEqual(budget);
    expect(mountedPages).toContain(state.current);
    expect(mountedPages.filter((number) => !state.near.includes(number))).toEqual([]);
    expect(state.mounted.filter(({ state: pageState }) => pageState !== "rendered")).toEqual([]);
    expect(state.regionPages.sort((first, second) => first - second)).toEqual(mountedPages);
    expect(state.canvasPages.filter((number) => !mountedPages.includes(number))).toEqual([]);
  });
});
