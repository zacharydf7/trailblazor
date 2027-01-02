import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { Rect } from "../../src/geometry.js";
import type { SearchOptions, SearchResult } from "../../src/search.js";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { openViewer, Viewer } from "./support.js";

declare global {
  interface Window {
    // Optional: only this spec's pages set them, but the global declaration applies to every file in the project.
    holdStructure?: boolean;
    releaseStructure?: () => void;
  }
}

/** A line of the search fixture: where its text starts and its baseline, in page units from the top-left corner. */
type Line = [x: number, baseline: number];

const firstLine: Line = [72, 100];
const secondLine: Line = [72, 140];
const lastPageLine: Line = [72, 700];

async function search(viewer: Viewer, query: string, options: SearchOptions = {}): Promise<SearchResult> {
  return viewer.host.evaluate((host: PdfViewerElement, [text, value]) => host.search(text, value),
    [query, options] as const);
}

async function nextMatch(viewer: Viewer): Promise<SearchResult> {
  return viewer.host.evaluate((host: PdfViewerElement) => host.nextMatch());
}

async function previousMatch(viewer: Viewer): Promise<SearchResult> {
  return viewer.host.evaluate((host: PdfViewerElement) => host.previousMatch());
}

async function goToMatch(viewer: Viewer, index: number): Promise<SearchResult> {
  return viewer.host.evaluate((host: PdfViewerElement, value) => host.goToMatch(value), index);
}

async function goToPage(viewer: Viewer, pageNumber: number): Promise<void> {
  await viewer.host.evaluate((host: PdfViewerElement, value) => host.goToPage(value), pageNumber);
}

/** The highlight of a match, in the page's own units, read through the viewer's coordinate methods. */
async function matchRect(viewer: Viewer, index: number): Promise<Rect> {
  return viewer.host.evaluate((host: PdfViewerElement, value) => {
    const mark = host.querySelector(`[data-match-index="${value}"]`)!;
    const page = Number(mark.closest<HTMLElement>(".tb-pdf-page")!.dataset.pageNumber);
    const box = mark.getBoundingClientRect();
    const corners = [host.clientToPage(page, { x: box.left, y: box.top })!,
      host.clientToPage(page, { x: box.right, y: box.bottom })!];
    const xs = corners.map(({ x }) => x);
    const ys = corners.map(({ y }) => y);
    const [left, top] = [Math.min(...xs), Math.min(...ys)];
    return { x: left, y: top, width: Math.max(...xs) - left, height: Math.max(...ys) - top };
  }, index);
}

/**
 * Checks that a highlight covers characters of a line: Courier at 20 units gives each character 12 units of width, and
 * the highlight's middle sits between the baseline and the top of the capitals.
 */
function expectOnCharacters(rect: Rect, [x, baseline]: Line, column: number, length: number): void {
  expect(Math.abs(rect.x - (x + 12 * column))).toBeLessThanOrEqual(1.5);
  expect(Math.abs(rect.width - 12 * length)).toBeLessThanOrEqual(1.5);
  const middle = rect.y + rect.height / 2;
  expect(middle).toBeGreaterThan(baseline - 16);
  expect(middle).toBeLessThan(baseline);
}

/** Checks that all of an element is in the scrolling area, give or take the pixel that scrolling rounds to. */
async function expectInView(viewer: Viewer, index: number): Promise<void> {
  const view = (await viewer.page.locator(".tb-pdf-viewport").boundingBox())!;
  const box = (await viewer.host.locator(`[data-match-index="${index}"]`).first().boundingBox())!;
  expect(box.y).toBeGreaterThanOrEqual(view.y - 1);
  expect(box.y + box.height).toBeLessThanOrEqual(view.y + view.height + 1);
}

/**
 * Keeps the pages' structure requests from the worker while `window.holdStructure` is set, so no text the viewer lays
 * out can be ready, and sends them once `window.releaseStructure()` is called.
 */
async function holdStructureRequests(page: Page): Promise<void> {
  await page.addInitScript(() => {
    const held: (() => void)[] = [];
    window.holdStructure = false;
    window.releaseStructure = () => {
      window.holdStructure = false;
      held.splice(0).forEach((send) => send());
    };
    window.Worker = class extends Worker {
      override postMessage(message: unknown, options?: StructuredSerializeOptions | Transferable[]): void {
        const send = () => super.postMessage(message, options as StructuredSerializeOptions | undefined);
        if (window.holdStructure && (message as { action?: unknown } | null)?.action === "GetStructTree") {
          held.push(send);
        } else {
          send();
        }
      }
    };
  });
}

test.describe("search", () => {
  test("search_ShouldHighlightEachMatchOnItsText_WhenMatchesAreOnPageInView", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");

    const result = await search(viewer, "gamma");

    expect(result).toEqual({ query: "gamma", index: 1, total: 3, page: 1 });
    await expect(viewer.host).toHaveAttribute("data-search-state", "ready");
    await expect(viewer.host).toHaveAttribute("data-search-index", "1");
    await expect(viewer.host).toHaveAttribute("data-search-total", "3");
    const first = viewer.pageElement(1).locator('[data-match-index="1"]');
    await expect(first).toHaveText("gamma");
    await expect(first).toHaveAttribute("data-current", "true");
    expectOnCharacters(await matchRect(viewer, 1), firstLine, 11, 5);
    const second = viewer.pageElement(1).locator('[data-match-index="2"]');
    await expect(second).toHaveText("Gamma");
    await expect(second).not.toHaveAttribute("data-current");
    expectOnCharacters(await matchRect(viewer, 2), secondLine, 0, 5);
    await expect(first).toHaveCSS("outline-width", "2px");
    await expect(second).toHaveCSS("outline-width", "1px");
    await expect(second).toHaveCSS("outline-color", "rgb(138, 101, 0)");
  });

  test("nextMatch_ShouldScrollToMatchAndHighlightIt_WhenMatchIsOnPageNotMounted", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");
    await expect(viewer.pageElement(6)).toHaveAttribute("data-mounted", "false");

    await nextMatch(viewer);
    const result = await nextMatch(viewer);

    expect(result).toEqual({ query: "gamma", index: 3, total: 3, page: 6 });
    await expect(viewer.host).toHaveAttribute("data-current-page", "6");
    const current = viewer.host.locator('[data-match-index="3"]');
    await expect(current).toHaveText("gamma");
    await expect(current).toHaveAttribute("data-current", "true");
    await expect(viewer.host.locator("[data-match-index][data-current]")).toHaveCount(1);
    await expectInView(viewer, 3);
    expectOnCharacters(await matchRect(viewer, 3), lastPageLine, 9, 5);
  });

  test("previousMatch_ShouldScrollMatchIntoView_WhenItIsBelowViewOnItsPage", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 2 }, "search");
    await search(viewer, "gamma");

    await previousMatch(viewer);

    await expectInView(viewer, 3);
    await expect(viewer.host).toHaveAttribute("data-current-page", "6");
  });

  test("previousMatch_ShouldScrollMatchIntoView_WhenItsPageTextIsReadyAfterPagePaints", async ({ page }) => {
    await holdStructureRequests(page);
    const viewer = await openViewer(page, { initialZoom: 2 }, "search");
    await search(viewer, "gamma");

    await viewer.host.evaluate(async (host: PdfViewerElement) => {
      window.holdStructure = true;
      const moving = host.previousMatch();
      await new Promise<void>((resolve) => host.addEventListener("tb-pdf-page-rendered", ({ detail }) => {
        if (detail.page === 6) {
          resolve();
        }
      }));
      window.releaseStructure!();
      await moving;
    });

    await expectInView(viewer, 3);
    await expect(viewer.host).toHaveAttribute("data-current-page", "6");
  });

  test("previousMatch_ShouldHighlightMatch_WhenPageIsZoomedWhileSearchWaitsForItsText", async ({ page }) => {
    await holdStructureRequests(page);
    const viewer = await openViewer(page, { initialZoom: 2 }, "search");
    await search(viewer, "gamma");

    const shown = await viewer.host.evaluate(async (host: PdfViewerElement) => {
      const steps: string[] = [];
      window.holdStructure = true;
      const moving = host.previousMatch().then(() => steps.push("resolved"));
      await new Promise<void>((resolve) => host.addEventListener("tb-pdf-page-rendered", ({ detail }) => {
        if (detail.page === 6 && detail.scale === 2) {
          resolve();
        }
      }));
      // A task later, the search is waiting for the page's text, and the zoom paints the page and lays it out again.
      await new Promise((resolve) => setTimeout(resolve));
      const page6 = host.querySelector<HTMLElement>('.tb-pdf-page[data-page-number="6"]')!;
      steps.push(`zoomed with text ${page6.dataset.textState}`);
      await host.setZoom(3);
      window.releaseStructure!();
      await moving;
      const marked = page6.querySelector(".tb-pdf-match[data-current]") !== null;
      return { steps, text: page6.dataset.textState, marked };
    });

    expect(shown).toEqual({ steps: ["zoomed with text pending", "resolved"], text: "ready", marked: true });
  });

  test("highlight_ShouldStayOnItsText_WhenZoomedAfterMovingToMatchOnAnotherPage", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");
    await previousMatch(viewer);

    await viewer.setZoom(2);

    await expect(viewer.host.locator('[data-match-index="3"]')).toHaveAttribute("data-current", "true");
    expectOnCharacters(await matchRect(viewer, 3), lastPageLine, 9, 5);
  });

  test("highlight_ShouldStayOnItsText_WhenPageIsRotated", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");

    await viewer.setRotation(90);

    expectOnCharacters(await matchRect(viewer, 1), firstLine, 11, 5);
    expectOnCharacters(await matchRect(viewer, 2), secondLine, 0, 5);
  });

  test("highlight_ShouldComeBack_WhenPageIsMountedAgain", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");
    await previousMatch(viewer);
    await goToPage(viewer, 1);
    await expect(viewer.pageElement(6)).toHaveAttribute("data-mounted", "false");

    await goToPage(viewer, 6);
    await viewer.waitForPage(6);

    await expect(viewer.pageElement(6).locator('[data-match-index="3"]')).toHaveAttribute("data-current", "true");
    expectOnCharacters(await matchRect(viewer, 3), lastPageLine, 9, 5);
  });

  test("previousMatch_ShouldWrapToLastMatch_WhenFirstIsCurrent", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");

    const result = await previousMatch(viewer);

    expect(result).toEqual({ query: "gamma", index: 3, total: 3, page: 6 });
  });

  test("nextMatch_ShouldWrapToFirstMatch_WhenLastIsCurrent", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");
    await previousMatch(viewer);

    const result = await nextMatch(viewer);

    expect(result).toEqual({ query: "gamma", index: 1, total: 3, page: 1 });
    await expect(viewer.host).toHaveAttribute("data-current-page", "1");
    await expectInView(viewer, 1);
  });

  test("search_ShouldStartAtCurrentPage_WhenEarlierPagesHaveMatches", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await goToPage(viewer, 3);

    const result = await search(viewer, "gamma");

    expect(result).toEqual({ query: "gamma", index: 3, total: 3, page: 6 });
  });

  test("goToMatch_ShouldScrollToTheMatchAtThatPosition_WhenItsPageIsNotMounted", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");

    const result = await goToMatch(viewer, 3);

    expect(result.index).toBe(3);
    await expectInView(viewer, 3);
    await expect(viewer.host.locator('[data-match-index="3"]')).toHaveAttribute("data-current", "true");
  });

  test("goToMatch_ShouldStayAtTheCurrentMatch_WhenThereIsNoneAtThatPosition", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");

    expect((await goToMatch(viewer, 4)).index).toBe(1);
    expect((await goToMatch(viewer, 0)).index).toBe(1);
  });

  test("getSearchMatches_ShouldGiveEachMatchWithTheTextAroundIt_WhenAskedWhileTheSearchRuns", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");

    const [all, second, beyond] = await viewer.host.evaluate((host: PdfViewerElement) => {
      void host.search("gamma");
      return Promise.all([host.getSearchMatches(1, 10), host.getSearchMatches(2, 1), host.getSearchMatches(4, 10)]);
    });

    expect(all).toEqual([
      { index: 1, page: 1, before: "alpha beta ", text: "gamma", after: " Gamma rays" },
      { index: 2, page: 1, before: "alpha beta gamma ", text: "Gamma", after: " rays" },
      { index: 3, page: 6, before: "the last ", text: "gamma", after: "" },
    ]);
    expect(second).toEqual([all![1]]);
    expect(beyond).toEqual([]);
  });

  test("getSearchMatches_ShouldGiveNothing_WhenTheSearchIsCleared", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");
    await viewer.host.evaluate((host: PdfViewerElement) => host.clearSearch());

    expect(await viewer.host.evaluate((host: PdfViewerElement) => host.getSearchMatches(1, 10))).toEqual([]);
  });

  test("nextMatch_ShouldTurnToMatchPage_WhenLayoutIsSinglePage", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" }, "search");
    await search(viewer, "gamma");

    await previousMatch(viewer);

    await expect(viewer.host).toHaveAttribute("data-current-page", "6");
    await expect(viewer.pageElement(6).locator('[data-match-index="3"]')).toHaveAttribute("data-current", "true");
    expectOnCharacters(await matchRect(viewer, 3), lastPageLine, 9, 5);
  });

  test("search_ShouldCountOnlyMatchingCase_WhenCaseSensitiveIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");

    const result = await search(viewer, "gamma", { caseSensitive: true });

    expect(result).toEqual({ query: "gamma", index: 1, total: 2, page: 1 });
    await expect(viewer.host.locator("[data-match-index]")).toHaveText(["gamma"]);
  });

  test("search_ShouldSkipPartsOfWords_WhenWholeWordIsOn", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");

    expect((await search(viewer, "gam")).total).toBe(3);
    expect(await search(viewer, "gam", { wholeWord: true })).toEqual({ query: "gam", index: 0, total: 0, page: null });
    await expect(viewer.host.locator("[data-match-index]")).toHaveCount(0);
  });

  test("search_ShouldAnnounceResult_WhenItFinishesAndWhenMatchChanges", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    const announcer = page.locator(".tb-pdf-announcer");

    await search(viewer, "gamma");
    await expect(announcer).toHaveText("1 of 3");
    await previousMatch(viewer);
    await expect(announcer).toHaveText("3 of 3");
    await search(viewer, "zeta");
    await expect(announcer).toHaveText("No matches");
  });

  test("search_ShouldReportEachChange_WhenSearchingSteppingAndClearing", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    const changes = await viewer.recordEvents("tb-pdf-search-change");

    await search(viewer, "gamma");
    await nextMatch(viewer);
    await viewer.host.evaluate((host: PdfViewerElement) => host.clearSearch());

    expect(await changes()).toEqual([
      { query: "gamma", index: 1, total: 3, page: 1 },
      { query: "gamma", index: 2, total: 3, page: 1 },
      { query: "", index: 0, total: 0, page: null },
    ]);
    await expect(viewer.host.locator("[data-match-index]")).toHaveCount(0);
    await expect(viewer.host).not.toHaveAttribute("data-search-state");
    await expect(viewer.host).not.toHaveAttribute("data-search-total");
    expect(await viewer.host.evaluate((host: PdfViewerElement) => host.searchResult)).toBeNull();
  });

  test("search_ShouldResolveWithNewerSearch_WhenReplacedBeforeItFinishes", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");

    const results = await viewer.host.evaluate((host: PdfViewerElement) =>
      Promise.all([host.search("alpha"), host.search("gamma")]));

    expect(results).toEqual([{ query: "gamma", index: 1, total: 3, page: 1 }, { query: "gamma", index: 1, total: 3,
      page: 1 }]);
    await expect(viewer.host.locator("[data-match-index]")).toHaveText(["gamma", "Gamma"]);
  });

  test("search_ShouldNotReportReplacedSearch_WhenReplacedWhileMovingToItsMatch", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    const changes = await viewer.recordEvents("tb-pdf-search-change");

    const results = await viewer.host.evaluate(async (host: PdfViewerElement) => {
      let newer: Promise<SearchResult> | undefined;
      host.addEventListener("tb-pdf-page-change", () => newer ??= host.search("gamma"));
      const replaced = await host.search("last");
      return [replaced, await newer];
    });

    const newest = { query: "gamma", index: 3, total: 3, page: 6 };
    expect(results).toEqual([newest, newest]);
    expect(await changes()).toEqual([newest]);
    await expect(page.locator(".tb-pdf-announcer")).toHaveText("3 of 3");
  });

  test("search_ShouldEnd_WhenAnotherDocumentOpens", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");
    await search(viewer, "gamma");
    const changes = await viewer.recordEvents("tb-pdf-search-change");

    await viewer.open("letter");

    expect(await changes()).toEqual([{ query: "", index: 0, total: 0, page: null }]);
    await expect(viewer.host).not.toHaveAttribute("data-search-state");
    await expect(viewer.host.locator("[data-match-index]")).toHaveCount(0);
  });

  test("search_ShouldResolveWithNoMatch_WhenDocumentClosesBeforeItsTurn", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "search");

    const results = await viewer.host.evaluate(async (host: PdfViewerElement) => {
      const searches = [host.search("gamma"), host.search("last")];
      await host.close();
      return Promise.all(searches);
    });

    const ended = { query: "", index: 0, total: 0, page: null };
    expect(results).toEqual([ended, ended]);
  });

  test("search_ShouldFindMatchOnPageFarFromView_WhenDocumentIsLong", async ({ page }) => {
    const viewer = await openViewer(page, {}, "thousand-pages");

    const result = await search(viewer, "Page 987 sample");

    expect(result).toEqual({ query: "Page 987 sample", index: 1, total: 1, page: 987 });
    await expect(viewer.host).toHaveAttribute("data-current-page", "987");
    await expect(viewer.pageElement(987).locator("[data-match-index]")).toHaveText("Page 987 sample");
  });

  test("search_ShouldReject_WhenNoDocumentIsOpen", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    const failure = await viewer.host.evaluate((host: PdfViewerElement) =>
      host.search("gamma").then(() => "", (error: Error) => error.message));

    expect(failure).toBe("No document is open.");
  });
});
