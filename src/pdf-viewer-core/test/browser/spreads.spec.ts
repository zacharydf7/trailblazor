import { readFileSync } from "node:fs";
import { join } from "node:path";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { fixturesDirectory, openViewer, Viewer } from "./support.js";

const thousand = "thousand-pages";
const layouts = ["continuous", "single-page"] as const;

async function boxOf(viewer: Viewer, pageNumber: number) {
  return (await viewer.pageElement(pageNumber).boundingBox())!;
}

/** Checks that two pages are side by side, 8 pixels apart, with the first of them on the left. */
async function expectSideBySide(viewer: Viewer, left: number, right: number): Promise<void> {
  const [first, second] = [await boxOf(viewer, left), await boxOf(viewer, right)];
  expect(Math.abs(first.y - second.y)).toBeLessThanOrEqual(1);
  expect(Math.abs(second.x - (first.x + first.width + 8))).toBeLessThanOrEqual(1);
}

/** Checks that a page has nothing beside it and sits in the middle of the view. */
async function expectAlone(viewer: Viewer, pageNumber: number): Promise<void> {
  const box = await boxOf(viewer, pageNumber);
  const view = await viewer.page.locator(".tb-pdf-viewport").evaluate((viewport) =>
    viewport.getBoundingClientRect().left + viewport.clientWidth / 2);
  expect(Math.abs(box.x + box.width / 2 - view)).toBeLessThanOrEqual(1);
}

const turnPage = (viewer: Viewer, forward: boolean) =>
  viewer.host.evaluate((element: PdfViewerElement, value) => element.turnPage(value), forward);

/** Checks that a page is the current one, with its left edge just inside the view, wherever the one beside it is. */
async function expectCurrentAtTheLeft(viewer: Viewer, pageNumber: number): Promise<void> {
  const left = await viewer.page.locator(".tb-pdf-viewport").evaluate((viewport) =>
    viewport.getBoundingClientRect().left + parseFloat(getComputedStyle(viewport).paddingLeft));
  await expect.poll(async () => Math.abs((await boxOf(viewer, pageNumber)).x - left)).toBeLessThanOrEqual(2);
  // Following a scroll takes a frame, and could still choose the page beside.
  await viewer.page.evaluate(() => new Promise((resolve) =>
    requestAnimationFrame(() => requestAnimationFrame(resolve))));
  await expect(viewer.host).toHaveAttribute("data-current-page", String(pageNumber));
}

/** Turns pages one after another, and returns the page each turn came to. */
async function pagesTurned(viewer: Viewer, forward: boolean, turns: number): Promise<(string | null)[]> {
  const pages = [];
  for (let turn = 0; turn < turns; turn++) {
    await turnPage(viewer, forward);
    pages.push(await viewer.host.getAttribute("data-current-page"));
  }
  return pages;
}

for (const layout of layouts) {
  test.describe(`${layout} layout`, () => {
    test("spread_ShouldPutPagesSideBySide_WhenPagesArePaired", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: 0.5 });
      await viewer.waitForPage(2);

      await expect(viewer.host).toHaveAttribute("data-spread", "pairs");
      await expectSideBySide(viewer, 1, 2);
      await viewer.goToPage(3);
      await viewer.waitForPage(3);
      await expectAlone(viewer, 3);
    });

    test("spread_ShouldShowTheFirstPageAlone_WhenItIsTheCover", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs-with-cover", initialZoom: 0.5 });

      await expectAlone(viewer, 1);
      await viewer.goToPage(2);
      await viewer.waitForPage(3);
      await expectSideBySide(viewer, 2, 3);
    });

    // Two letter pages side by side run out of width first in one of these views, and out of height in the other.
    for (const [zoom, view] of [["fit-width", { width: 1000, height: 800 }],
      ["fit-page", { width: 1600, height: 600 }]] as const) {
      test.describe(zoom, () => {
        test("zoom_ShouldFitBothPages_WhenItIsFitted", async ({ page }) => {
          await page.setViewportSize(view);
          const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: zoom });
          await viewer.waitForPage(2);

          const room = await page.locator(".tb-pdf-viewport").evaluate((viewport) => {
            const padding = 2 * parseFloat(getComputedStyle(viewport).paddingLeft);
            return { overflow: viewport.scrollWidth - viewport.clientWidth, width: viewport.clientWidth - padding,
              height: viewport.clientHeight - padding };
          });
          const [first, second] = [await boxOf(viewer, 1), await boxOf(viewer, 2)];
          const spare = zoom === "fit-width" ? room.width - (second.x + second.width - first.x)
            : room.height - first.height;
          expect(room.overflow).toBe(0);
          expect(Math.abs(spare)).toBeLessThanOrEqual(3);

          // The last page has none beside it, and keeps the size of the others.
          await viewer.goToPage(3);
          await viewer.waitForPage(3);
          expect(Math.abs((await boxOf(viewer, 3)).width - first.width)).toBeLessThanOrEqual(1);
        });
      });
    }

    test("turnPage_ShouldGoASpreadAtATime_WhenBothPagesAreInView", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: "fit-page" }, thousand);

      expect(await pagesTurned(viewer, true, 2)).toEqual(["3", "5"]);
      expect(await pagesTurned(viewer, false, 2)).toEqual(["4", "2"]);
    });

    test("turnPage_ShouldReachTheFirstAndLastPage_WhenTheyAreBesideTheCurrentOne", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs-with-cover", initialZoom: "fit-page" });

      expect(await pagesTurned(viewer, true, 3)).toEqual(["2", "3", "3"]);

      await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ spread: "pairs" }));
      expect(await pagesTurned(viewer, false, 3)).toEqual(["2", "1", "1"]);
    });

    test("turnPage_ShouldScrollToThePageBeside_WhenItIsOutOfView", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: 2 }, thousand);
      const top = (await boxOf(viewer, 1)).y;
      await page.locator(".tb-pdf-viewport").evaluate((viewport) => { viewport.scrollTop = 300; });

      expect(await pagesTurned(viewer, true, 1)).toEqual(["2"]);
      await expectCurrentAtTheLeft(viewer, 2);
      expect(Math.abs((await boxOf(viewer, 2)).y - top)).toBeLessThanOrEqual(1);
      expect(await pagesTurned(viewer, true, 1)).toEqual(["3"]);
      await expectCurrentAtTheLeft(viewer, 3);
    });

    test("open_ShouldShowThePageAskedFor_WhenOnlyOnePageOfThePairFits", async ({ page }) => {
      const viewer = new Viewer(page);
      await viewer.goto();
      await viewer.host.evaluate((element: PdfViewerElement, value) =>
        element.configure({ layout: value, spread: "pairs", initialZoom: 2 }), layout);

      await viewer.open("letter", 2);
      await expectCurrentAtTheLeft(viewer, 2);

      // Its first page is on the right.
      await viewer.open("right-to-left");
      await expectCurrentAtTheLeft(viewer, 1);
    });

    test("configure_ShouldKeepThePage_WhenOnlyOnePageOfThePairFits", async ({ page }) => {
      const viewer = await openViewer(page, { layout, initialZoom: 2 }, thousand);
      await viewer.goToPage(8);

      await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ spread: "pairs" }));

      await expectCurrentAtTheLeft(viewer, 8);
    });

    test("setZoom_ShouldKeepThePage_WhenThePairNoLongerFits", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: "fit-page" }, thousand);
      await viewer.goToPage(8);

      for (const zoom of [2, 3]) {
        await viewer.setZoom(zoom);
        await expectCurrentAtTheLeft(viewer, 8);
      }
    });

    test("turnPage_ShouldStayWhereItIs_WhenThereIsNoPageToTurnTo", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: 2 });
      await viewer.goToPage(3);
      const viewport = page.locator(".tb-pdf-viewport");
      const top = await viewport.evaluate((element) => element.scrollTop += 300);

      await turnPage(viewer, true);

      expect(await viewport.evaluate((element) => element.scrollTop)).toBe(top);
    });

    test("search_ShouldMakeTheMatchsPageCurrent_WhenItIsBesideTheCurrentOne", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: 2 }, "search");
      await viewer.goToPage(5);

      await viewer.host.evaluate((element: PdfViewerElement) => element.search("the last gamma"));

      await expect(viewer.host).toHaveAttribute("data-current-page", "6");
    });

    test("scrollRegionIntoView_ShouldMakeItsPageCurrent_WhenItIsBesideTheCurrentOne", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: 2 });
      await viewer.waitForPage(2);
      await viewer.addRegion({ id: "beside", page: 2, rect: { x: 400, y: 100, width: 100, height: 50 } });

      await viewer.host.evaluate((element: PdfViewerElement) => element.scrollRegionIntoView("beside"));

      await expect(viewer.host).toHaveAttribute("data-current-page", "2");
    });

    test("configure_ShouldKeepThePage_WhenTheSpreadChanges", async ({ page }) => {
      const viewer = await openViewer(page, { layout, initialZoom: "fit-page" }, thousand);
      await viewer.goToPage(7);
      const changes = await viewer.recordEvents("tb-pdf-page-change");

      await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ spread: "pairs" }));
      await viewer.waitForPage(7);
      await viewer.waitForPage(8);
      await expectSideBySide(viewer, 7, 8);

      await viewer.host.evaluate((element: PdfViewerElement) => element.configure({ spread: "none" }));
      await viewer.waitForPage(7);
      await expect(page.locator(".tb-pdf-spread")).toHaveCount(0);

      await expect(viewer.host).toHaveAttribute("data-current-page", "7");
      expect(await changes()).toEqual([]);
    });

    test("goToPage_ShouldShowThePageOnceShown_WhenTheViewerIsHidden", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: 2 }, thousand);
      const setHidden = (hidden: boolean) =>
        viewer.host.evaluate((element, value) => { element.style.display = value ? "none" : ""; }, hidden);
      await setHidden(true);
      await viewer.host.evaluate((element: PdfViewerElement) => void element.goToPage(8));

      await setHidden(false);
      await expectCurrentAtTheLeft(viewer, 8);
      // Hiding it makes the browser forget where it was scrolled.
      await setHidden(true);
      await setHidden(false);

      await expectCurrentAtTheLeft(viewer, 8);
    });

    test("region_ShouldMoveOnItsOwnPage_WhenThePageIsBesideTheCurrentOne", async ({ page }) => {
      const viewer = await openViewer(page, { layout, spread: "pairs", initialZoom: "fit-page" });
      await viewer.waitForPage(2);
      await viewer.addRegion({ id: "beside", page: 2, rect: { x: 100, y: 100, width: 200, height: 100 } });
      const scale = (await boxOf(viewer, 2)).width / 612;

      const from = await viewer.center(viewer.region("beside"));
      await viewer.drag(from, { x: from.x + 50 * scale, y: from.y + 20 * scale });

      const moved = (await viewer.getRegion("beside"))!;
      expect(moved.page).toBe(2);
      expect(Math.abs(moved.rect.x - 150)).toBeLessThanOrEqual(3);
      expect(Math.abs(moved.rect.y - 120)).toBeLessThanOrEqual(3);
    });
  });
}

test("goToPage_ShouldOnlyMakeThePageCurrent_WhenItShowsBesideTheCurrentOne", async ({ page }) => {
  const viewer = await openViewer(page, { layout: "single-page", spread: "pairs", initialZoom: "fit-page" });
  await viewer.waitForPage(2);
  const changes = await viewer.recordEvents("tb-pdf-page-change");
  const canvas = await viewer.pageElement(2).locator("canvas").elementHandle();

  await viewer.goToPage(2);

  await expect(viewer.host).toHaveAttribute("data-current-page", "2");
  expect(await changes()).toEqual([{ page: 2 }]);
  expect(await canvas!.evaluate((element) => element.isConnected)).toBe(true);
});

test("goToPage_ShouldKeepThePageInPlace_WhenAWiderOneBesideItLoads", async ({ page }) => {
  const viewer = await openViewer(page, { spread: "pairs-with-cover", initialZoom: 3 }, "mixed-sizes");

  await viewer.goToPage(3);
  await viewer.waitForPage(2);

  // Page 2 is landscape, and took page 1's size until it loaded.
  expect((await boxOf(viewer, 2)).width).toBeGreaterThan((await boxOf(viewer, 3)).width);
  await expectCurrentAtTheLeft(viewer, 3);
});

test("pagesAhead_ShouldBeTheSpreadsOnEitherSide_WhenPagesArePaired", async ({ page }) => {
  const viewer = await openViewer(page, { layout: "single-page", spread: "pairs", initialZoom: 0.5 }, thousand);

  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "3 4");
  await turnPage(viewer, true);
  await expect(viewer.host).toHaveAttribute("data-pages-ahead", "1 2 5 6");
});

test("scroll_ShouldMakeTheFirstPageOfThePairCurrent_WhenBothAreAsMuchInView", async ({ page }) => {
  const viewer = await openViewer(page, { spread: "pairs", initialZoom: "fit-width" }, thousand);
  const changes = await viewer.recordEvents("tb-pdf-page-change");

  await viewer.pageElement(3).evaluate((element: HTMLElement) => {
    element.closest(".tb-pdf-viewport")!.scrollTop = element.offsetTop;
  });

  await expect(viewer.host).toHaveAttribute("data-current-page", "3");
  expect(await changes()).toEqual([{ page: 3 }]);
});

test("spread_ShouldStartOnTheRight_WhenTheViewerReadsRightToLeft", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement) => {
    document.documentElement.dir = "rtl";
    element.configure({ spread: "pairs", initialZoom: 0.5 });
  });
  await viewer.open("letter");

  await expectSideBySide(viewer, 2, 1);
});

test("spread_ShouldFollowTheDocument_WhenItSaysWhichWayItReads", async ({ page }) => {
  const viewer = await openViewer(page, { spread: "pairs", initialZoom: 0.5 }, "right-to-left");
  await expect(viewer.host).toHaveAttribute("data-reading-direction", "rtl");
  await expectSideBySide(viewer, 2, 1);

  await viewer.open("letter");

  await expect(viewer.host).not.toHaveAttribute("data-reading-direction");
  await expectSideBySide(viewer, 1, 2);
});

test("open_ShouldStillShowTheDocument_WhenItsViewerPreferencesAreDamaged", async ({ page }) => {
  // Its direction is now in object 9, which the table of offsets finds under another number.
  const document = readFileSync(join(fixturesDirectory, "right-to-left.pdf"), "latin1");
  const damaged = document.replace("/R2L ", "9 0 R").replace("\n9 0 obj", "\n8 0 obj");
  expect(damaged).toHaveLength(document.length);
  const viewer = new Viewer(page);
  await page.route("**/right-to-left.pdf", (route) =>
    route.fulfill({ body: Buffer.from(damaged, "latin1"), contentType: "application/pdf" }));
  await viewer.goto();

  await viewer.open("right-to-left");

  await viewer.waitForPage(1);
  await expect(viewer.host).not.toHaveAttribute("data-reading-direction");
});

test("goToPage_ShouldShowThePageAlone_WhenTheOneBesideItCannotLoad", async ({ page }) => {
  // The same length, so the document's table of offsets stays right: page 2 is now a page's content, not a page.
  const letter = readFileSync(join(fixturesDirectory, "letter.pdf"), "latin1");
  const broken = letter.replace(/(\/Kids \[\d+ 0 R )\d( 0 R)/, `$1${/\/Contents (\d) /.exec(letter)![1]}$2`);
  expect(broken).toHaveLength(letter.length);
  expect(broken).not.toBe(letter);
  const viewer = new Viewer(page);
  await page.route("**/letter.pdf", (route) =>
    route.fulfill({ body: Buffer.from(broken, "latin1"), contentType: "application/pdf" }));
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement) =>
    element.configure({ layout: "single-page", spread: "pairs", initialZoom: 0.5 }));
  const errors = await viewer.recordEvents("tb-pdf-error");

  await viewer.open("letter");

  await expectAlone(viewer, 1);
  await expect.poll(errors).toMatchObject([{ code: "page", documentFailed: false }]);
});
