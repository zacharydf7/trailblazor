import { expect, test, type Page } from "@playwright/test";
import { readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import type { ViewerBridge } from "../../src/blazor-bridge.js";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { ViewerOptions } from "../../src/viewer-options.js";
import { fixturesDirectory, fixtureUrl, openViewer, Viewer } from "./support.js";

const rect = { x: 100, y: 100, width: 200, height: 100 };

/** A fixture with its structure elements far from everything else in the file, so they load in a part of their own. */
function withStructureApart(fixture: string): { bytes: Buffer; structureAt: number } {
  const source = readFileSync(join(fixturesDirectory, `${fixture}.pdf`), "latin1");
  const objects = [...source.matchAll(/^(\d+) 0 obj\n[^]*?\nendobj\n/gm)];
  const filler = `%${"x".repeat(200_000)}\n`;
  const offsets = new Map<number, number>();
  let output = "%PDF-1.7\n";
  const append = (structure: boolean) => {
    for (const [body, id] of objects.filter(([each]) => each.includes("/StructElem") === structure)) {
      offsets.set(Number(id), output.length);
      output += body;
    }
    output += filler;
  };
  append(false);
  const structureAt = output.length;
  append(true);
  const entries = objects.map((_, index) => `${String(offsets.get(index + 1)).padStart(10, "0")} 00000 n \n`).join("");
  const trailer = /trailer\n.*\n/.exec(source)![0];
  output += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n${entries}${trailer}`
    + `startxref\n${output.length}\n%%EOF\n`;
  return { bytes: Buffer.from(output, "latin1"), structureAt };
}

type RecordingWindow = Window & { dotNetCalls: unknown[][]; bridge: ViewerBridge };

/** Attaches a bridge that records every call it makes to .NET, and returns a way to read them back. */
async function attachRecording(viewer: Viewer,
  subscriptions: { regions: boolean; selection: boolean; deleteRequested?: boolean; wheelZoom?: boolean;
    password?: boolean }) {
  await viewer.host.evaluate(async (element: PdfViewerElement, flags) => {
    const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
    const recorder = window as unknown as RecordingWindow;
    recorder.dotNetCalls = [];
    const dotNet = {
      invokeMethodAsync: (...call: unknown[]) => { recorder.dotNetCalls.push(call); return Promise.resolve(); },
    };
    recorder.bridge = attach(element, dotNet, {}, { drawn: false, deleteRequested: false,
      wheelZoom: false, password: false, ...flags });
  }, subscriptions);
  return () => viewer.page.evaluate(() => (window as unknown as RecordingWindow).dotNetCalls);
}

/** Draws one rectangle with the real mouse, which adds a region and, when selectOnCreate is on, selects it. */
async function drawRegion(viewer: Viewer): Promise<void> {
  await viewer.setTool("draw-rect");
  await viewer.drag(await viewer.pagePoint(0.2, 0.2), await viewer.pagePoint(0.4, 0.3));
  await expect(viewer.pageElement()).toHaveAttribute("data-region-count", "1");
}

test.describe("commands that overlap", () => {
  test("goToPage_ShouldStillNavigate_WhenZoomChangesWhilePageLoads", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const navigating = element.goToPage(2);
      await element.setZoom(2);
      await navigating;
    });

    await expect(viewer.host).toHaveAttribute("data-current-page", "2");
    await viewer.waitForPage(2);
    await expect(viewer.pageElement(2)).toHaveAttribute("data-render-scale", "2");
  });

  test("goToPage_ShouldShowLastRequestedPage_WhenCalledRepeatedly", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" });

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      await Promise.all([element.goToPage(2), element.goToPage(3), element.goToPage(2)]);
    });

    await viewer.waitForPage(2);
    await expect(viewer.pageElement(3)).toHaveCount(0);
  });

  test("close_ShouldDiscardFile_WhenReadFinishesAfterwards", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      const bytes = await (await fetch(url)).arrayBuffer();
      const file = new Blob([bytes]);
      let finishRead = () => {};
      const readStarted = new Promise<void>((started) => {
        file.arrayBuffer = () => new Promise((resolve) => {
          finishRead = () => resolve(bytes);
          started();
        });
      });
      const opening = element.open({ kind: "file", file });
      await readStarted;
      await element.close();
      finishRead();
      await opening;
    }, fixtureUrl("letter"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "idle");
    await expect(page.locator(".tb-pdf-page")).toHaveCount(0);
  });

  test("open_ShouldKeepLaterFile_WhenEarlierFileFinishesReadingLast", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate(async (element: PdfViewerElement, [slowUrl, fastUrl]) => {
      const slowBytes = await (await fetch(slowUrl!)).arrayBuffer();
      const fastBytes = await (await fetch(fastUrl!)).arrayBuffer();
      const slowFile = new Blob([slowBytes]);
      let finishSlowRead = () => {};
      const readStarted = new Promise<void>((started) => {
        slowFile.arrayBuffer = () => new Promise((resolve) => {
          finishSlowRead = () => resolve(slowBytes);
          started();
        });
      });
      const opening = element.open({ kind: "file", file: slowFile });
      await readStarted;
      await element.open({ kind: "file", file: new Blob([fastBytes]) });
      finishSlowRead();
      await opening;
    }, [fixtureUrl("letter"), fixtureUrl("a4")]);

    await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
    await expect(viewer.host).toHaveAttribute("data-page-count", "1");
  });

  test("close_ShouldEndIdle_WhenCalledRightAfterOpen", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await viewer.open("letter");

    await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      const opening = element.open({ kind: "url", url });
      await Promise.all([opening, element.close()]);
    }, fixtureUrl("a4"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "idle");
    await expect(page.locator(".tb-pdf-page")).toHaveCount(0);
  });

  test("open_ShouldEndReady_WhenCalledRightAfterClose", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await viewer.open("letter");

    await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      await Promise.all([element.close(), element.open({ kind: "url", url })]);
    }, fixtureUrl("a4"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
    await expect(viewer.host).toHaveAttribute("data-page-count", "1");
  });
});

test.describe("state during transitions", () => {
  test("open_ShouldReportLoadingAtOnce_WhenReplacingDocument", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    const state = await viewer.host.evaluate((element: PdfViewerElement, url) => {
      void element.open({ kind: "url", url });
      return element.dataset.documentState;
    }, fixtureUrl("a4"));

    expect(state).toBe("loading");
    await viewer.waitForPage();
  });

  test("close_ShouldReportIdleAtOnce_WhenDocumentIsOpen", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    const state = await viewer.host.evaluate((element: PdfViewerElement) => {
      void element.close();
      return element.dataset.documentState;
    });

    expect(state).toBe("idle");
  });
});

test.describe("bad zoom", () => {
  test("configure_ShouldIgnoreInitialZoom_WhenValueIsNotFinite", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: Number.NaN });

    expect((await viewer.pageElement().boundingBox())!.width).toBeGreaterThan(100);
  });

  test("configure_ShouldKeepInitialZoomInLimits_WhenValueIsTooLarge", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 50 });

    await expect(viewer.host).toHaveAttribute("data-zoom", "10");
  });

  test("setZoom_ShouldBeIgnored_WhenValueIsNotFinite", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await viewer.host.evaluate((element: PdfViewerElement) => element.setZoom(Number.NaN));

    await expect(viewer.host).toHaveAttribute("data-zoom", "1");
    await viewer.setZoom(1.5);
    await expect(viewer.pageElement()).toHaveAttribute("data-render-scale", "1.5");
  });

  test("setZoom_ShouldNotBreakNextDocument_WhenGivenNaNBeforeAnyPage", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate((element: PdfViewerElement) => element.setZoom(Number.NaN));
    await viewer.open("letter");

    expect((await viewer.pageElement().boundingBox())!.width).toBeGreaterThan(100);
  });
});

test.describe("failures after opening", () => {
  test("setZoom_ShouldReportRenderErrorAndEndBusy_WhenBrowserRefusesCanvas", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" });
    const errors = await viewer.recordEvents("tb-pdf-error");
    await page.evaluate(() => {
      const width = Object.getOwnPropertyDescriptor(HTMLCanvasElement.prototype, "width")!;
      Object.defineProperty(HTMLCanvasElement.prototype, "width", {
        ...width,
        set() {
          throw new Error("Canvas refused.");
        },
      });
    });

    await viewer.host.evaluate((element: PdfViewerElement) => element.setZoom(2));

    await expect(viewer.pageElement(1)).toHaveAttribute("data-page-state", "error");
    await expect(viewer.host).not.toHaveAttribute("data-busy");
    expect(await errors()).toEqual([{ code: "render", message: "Canvas refused.", documentFailed: false }]);
  });

  test("goToPage_ShouldReportErrorAndKeepPage_WhenPageCannotLoad", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const errors = await viewer.recordEvents("tb-pdf-error");

    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(Number.NaN));

    await expect.poll(errors).toHaveLength(1);
    expect((await errors())[0]).toMatchObject({ code: "page", documentFailed: false });
    await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
    await expect(viewer.pageElement(1)).toHaveAttribute("data-page-state", "rendered");
  });

  test("goToPage_ShouldKeepTheDocument_WhenThePageCannotLoadWhileAnotherStillIs", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "thousand-pages");
    const errors = await viewer.recordEvents("tb-pdf-error");

    await viewer.host.evaluate((element: PdfViewerElement) => {
      void element.goToPage(500);
      void element.goToPage(Number.NaN);
    });

    await expect.poll(errors).toMatchObject([{ code: "page", documentFailed: false }]);
    await viewer.waitForPage(500);
  });

  test("open_ShouldFailDocument_WhenFirstPageCannotLoad", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    const errors = await viewer.recordEvents("tb-pdf-error");

    await viewer.host.evaluate((element: PdfViewerElement, url) => {
      void element.open({ kind: "url", url }, Number.NaN);
    }, fixtureUrl("letter"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "error");
    expect((await errors())[0]).toMatchObject({ documentFailed: true });
    await expect(viewer.host).not.toHaveAttribute("data-page-count");
    expect(await viewer.host.evaluate((element: PdfViewerElement) => element.currentPage)).toBe(0);
  });

  test("open_ShouldSucceed_WhenStylesFailedToLoadEarlier", async ({ page }) => {
    const viewer = new Viewer(page);
    await page.route("**/tb-pdf-viewer.css", (route) => route.abort());
    await viewer.goto();
    await viewer.host.evaluate((element: PdfViewerElement, url) => {
      void element.open({ kind: "url", url });
    }, fixtureUrl("letter"));
    await expect(viewer.host).toHaveAttribute("data-document-state", "error");

    await page.unroute("**/tb-pdf-viewer.css");
    await viewer.open("letter");

    await expect(viewer.host).toHaveAttribute("data-page-count", "3");
  });

  test("open_ShouldReportNetworkError_WhenConnectionIsRefused", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.route("**/letter.pdf", (route) => route.abort("connectionrefused"));

    await viewer.host.evaluate((element: PdfViewerElement, url) => {
      void element.open({ kind: "url", url });
    }, fixtureUrl("letter"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "error");
    await expect(viewer.host).toHaveAttribute("data-error-code", "network");
  });

  /** Opens a document that loads in parts, and returns ways to cut the connection to its server and mend it. */
  async function openOverAFailingConnection(page: Page, options: ViewerOptions) {
    const viewer = await openViewer(page, options, "range-large");
    await expect(viewer.host).not.toHaveAttribute("data-busy");
    return {
      viewer,
      errors: await viewer.recordEvents("tb-pdf-error"),
      cut: (times?: number) => page.route("**/range-large.pdf", (route) => route.abort("internetdisconnected"),
        { times }),
      mend: async () => {
        await page.unroute("**/range-large.pdf");
        await page.evaluate(() => window.dispatchEvent(new Event("online")));
      },
    };
  }

  test("goToPage_ShouldShowThePage_WhenTheConnectionFailsForAMoment", async ({ page }) => {
    const { viewer, errors, cut } = await openOverAFailingConnection(page, { initialZoom: 1 });
    await cut(1);

    await viewer.goToPage(20);

    await viewer.waitForPage(20);
    expect(await errors()).toEqual([]);
  });

  test("goToPage_ShouldReportThePageAndPaintItLater_WhenTheConnectionIsDownForAWhile", async ({ page }) => {
    const { viewer, errors, cut, mend } = await openOverAFailingConnection(page,
      { initialZoom: 1, layout: "continuous" });
    await cut();
    void viewer.goToPage(20);

    await expect(viewer.pageElement(20)).toHaveAttribute("data-page-state", "error", { timeout: 15_000 });
    expect(await errors()).not.toEqual([]);
    await viewer.goToPage(1);
    await viewer.waitForPage(1);
    void viewer.goToPage(20);
    await expect(viewer.pageElement(20)).toHaveAttribute("data-page-state", "error", { timeout: 15_000 });
    await mend();

    await viewer.waitForPage(20);
    await viewer.goToPage(21);
    await viewer.waitForPage(21);
  });

  test("search_ShouldReportTheFailureOnceAndFindAllLater_WhenTheConnectionIsDownForAWhile", async ({ page }) => {
    const { viewer, errors, cut, mend } = await openOverAFailingConnection(page, { initialZoom: 1 });
    const search = () => viewer.host.evaluate((element: PdfViewerElement) => element.search("sample"));
    await cut();

    const whileDown = await search();
    const reported = await errors();
    const download = viewer.host.evaluate((element: PdfViewerElement) =>
      element.getDocumentData().then(() => "loaded", (error: Error) => error.message));

    expect(whileDown.total).toBeLessThan(40);
    expect(reported).toMatchObject([{ code: "page", documentFailed: false }]);
    expect(await download).not.toBe("loaded");
    await mend();
    expect((await search()).total).toBe(40);
    expect(await viewer.host.evaluate(async (element: PdfViewerElement) =>
      (await element.getDocumentData()).length)).toBe(statSync(join(fixturesDirectory, "range-large.pdf")).size);
  });

  test("search_ShouldReportOnceAndThePageGetItsTagsLater_WhenThePagesStructureWillNotLoad", async ({ page }) => {
    const { bytes, structureAt } = withStructureApart("tagged-pages");
    let down = true;
    await page.route("**/structure-apart.pdf", async (route) => {
      const headers = { "accept-ranges": "bytes", "content-type": "application/pdf" };
      const range = /^bytes=(\d+)-(\d+)$/.exec(route.request().headers().range ?? "");
      if (range === null) {
        await route.fulfill({ body: bytes, headers });
        return;
      }
      const [begin, end] = [Number(range[1]), Number(range[2]) + 1];
      await (down && begin <= structureAt && structureAt < end ? route.abort("internetdisconnected")
        : route.fulfill({ status: 206, body: bytes.subarray(begin, end), headers }));
    });
    const viewer = new Viewer(page);
    await viewer.goto();
    const errors = await viewer.recordEvents("tb-pdf-error");
    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      await element.open({ kind: "url", url: "/structure-apart.pdf" });
      // Each zoom lays the text out again and leaves the wait for its structure behind.
      await element.setZoom(1.5);
      await element.setZoom(2);
    });
    const heading = page.getByRole("heading", { name: "Section 1", exact: true });

    const result = await viewer.host.evaluate((element: PdfViewerElement) => element.search("guide"));

    expect(result.total).toBe(12);
    await expect(viewer.pageElement(1)).toHaveAttribute("data-text-state", "ready");
    await expect(heading).toHaveCount(0);
    expect(await errors()).toHaveLength(1);
    down = false;
    await page.evaluate(() => window.dispatchEvent(new Event("online")));
    await expect(heading).toHaveCount(1);
  });

  test("open_ShouldFailDocument_WhenFileCannotBeRead", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const errors = await viewer.recordEvents("tb-pdf-error");

    await viewer.host.evaluate((element: PdfViewerElement) => {
      const file = new Blob(["unused"]);
      file.arrayBuffer = () => Promise.reject(new Error("The file was deleted."));
      void element.open({ kind: "file", file });
    });

    await expect(viewer.host).toHaveAttribute("data-document-state", "error");
    expect((await errors())[0]).toMatchObject({ message: "The file was deleted.", documentFailed: true });
  });

  test("errorCode_ShouldClear_WhenGoodDocumentFollowsBadOne", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await viewer.host.evaluate((element: PdfViewerElement) => {
      void element.open({ kind: "data", data: new TextEncoder().encode("not a pdf") });
    });
    await expect(viewer.host).toHaveAttribute("data-error-code", "invalid-pdf");

    await viewer.open("letter");

    await expect(viewer.host).not.toHaveAttribute("data-error-code");
  });
});

test.describe("removing a region during its own drag", () => {
  async function pressAndMove(viewer: Viewer): Promise<{ x: number; y: number }> {
    const from = await viewer.center(viewer.region("a"));
    await viewer.page.mouse.move(from.x, from.y);
    await viewer.page.mouse.down();
    await viewer.page.mouse.move(from.x + 20, from.y + 20);
    return { x: from.x + 40, y: from.y + 40 };
  }

  test("drag_ShouldEndWithoutErrors_WhenRegionIsRemovedByCode", async ({ page }) => {
    const pageErrors: Error[] = [];
    page.on("pageerror", (error) => pageErrors.push(error));
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.addRegion({ id: "b", page: 1, rect: { x: 400, y: 400, width: 100, height: 100 } });

    const next = await pressAndMove(viewer);
    await viewer.host.evaluate((element: PdfViewerElement) => element.removeRegion("a"));
    await page.mouse.move(next.x, next.y);
    await page.mouse.up();

    await expect(viewer.region("a")).toHaveCount(0);
    const other = await viewer.center(viewer.region("b"));
    await viewer.drag(other, { x: other.x + 10, y: other.y });
    await expect(viewer.region("b")).toHaveAttribute("data-page-rect", "410,400,100,100");
    expect(pageErrors).toEqual([]);
  });

  test("deleteKey_ShouldBeIgnored_WhenPressedDuringDrag", async ({ page }) => {
    const pageErrors: Error[] = [];
    page.on("pageerror", (error) => pageErrors.push(error));
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });

    const next = await pressAndMove(viewer);
    await page.keyboard.press("Delete");
    await page.mouse.move(next.x, next.y);
    await page.mouse.up();

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "140,140,200,100");
    expect(pageErrors).toEqual([]);
  });
});

test.describe("layout", () => {
  test("viewer_ShouldShowPage_WhenParentHasNoHeight", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => {
      const parent = document.createElement("div");
      parent.id = "auto-height";
      document.body.replaceChildren(parent);
      parent.append(document.createElement("tb-pdf-viewer"));
    });
    const host = page.locator("#auto-height tb-pdf-viewer");

    await host.evaluate((element: PdfViewerElement, url) => {
      element.style.height = "auto";
      void element.open({ kind: "url", url });
    }, fixtureUrl("letter"));

    const firstPage = host.locator(".tb-pdf-page[data-page-number='1']");
    await expect(firstPage).toHaveAttribute("data-page-state", "rendered");
    expect((await host.boundingBox())!.height).toBeGreaterThanOrEqual(300);
    expect((await firstPage.boundingBox())!.width).toBeGreaterThan(100);
  });

  test("viewer_ShouldFitWidth_WhenViewportHasWidthButNoHeight", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate((element: PdfViewerElement, url) => {
      element.style.minHeight = "0";
      element.style.height = "0";
      void element.open({ kind: "url", url });
    }, fixtureUrl("letter"));

    await expect(viewer.pageElement()).toHaveAttribute("data-page-state", "rendered");
  });
});

test.describe("lifecycle attributes", () => {
  test("host_ShouldReportEmptyState_WhenNothingHasHappened", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await expect(viewer.host).toHaveAttribute("data-document-state", "idle");
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    await expect(viewer.host).toHaveAttribute("data-last-change", "0");
    await expect(viewer.host).not.toHaveAttribute("data-zoom");
  });

  test("close_ShouldForgetRegionsAndZoomAttribute_WhenDocumentHadThem", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("a"));

    await viewer.host.evaluate((element: PdfViewerElement) => element.close());

    expect(await viewer.getRegions()).toEqual([]);
    await expect(viewer.host).toHaveAttribute("data-selected-region", "");
    await expect(viewer.host).not.toHaveAttribute("data-zoom");
    expect(await viewer.host.evaluate((element: PdfViewerElement) => element.currentPage)).toBe(0);
  });

  test("addRegion_ShouldAcceptReusedId_WhenDocumentWasReplaced", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });

    await viewer.open("a4");
    await viewer.addRegion({ id: "a", page: 1, rect });

    await expect(viewer.region("a")).toHaveCount(1);
  });

  test("currentPage_ShouldBeNewPage_WhenDocumentLoadedEventFires", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(3));
    await viewer.waitForPage(3);

    const [pageAtLoad, changes] = await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      let seen = -1;
      const pages: number[] = [];
      element.addEventListener("tb-pdf-document-loaded", () => { seen = element.currentPage; });
      element.addEventListener("tb-pdf-page-change", (event) => pages.push((event as CustomEvent).detail.page));
      await element.open({ kind: "url", url });
      return [seen, pages] as const;
    }, fixtureUrl("a4"));

    expect(pageAtLoad).toBe(1);
    expect(changes).toEqual([1]);
  });
});

test.describe("listeners of the document loaded event", () => {
  test("goToPage_ShouldWin_WhenCalledFromListener", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate((element: PdfViewerElement, url) => {
      element.addEventListener("tb-pdf-document-loaded", () => void element.goToPage(3), { once: true });
      void element.open({ kind: "url", url });
    }, fixtureUrl("letter"));

    await viewer.waitForPage(3);
    await expect(viewer.host).toHaveAttribute("data-current-page", "3");
  });

  test("close_ShouldReportNoError_WhenCalledFromListener", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    const errors = await viewer.recordEvents("tb-pdf-error");

    await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      element.addEventListener("tb-pdf-document-loaded", () => void element.close(), { once: true });
      await element.open({ kind: "url", url });
    }, fixtureUrl("letter"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "idle");
    expect(await errors()).toEqual([]);
  });
});

test.describe("listeners that navigate while a document is replaced", () => {
  // Closing the old document clears its regions, which listeners hear about while that document is still open.
  test("open_ShouldShowFirstPageOfNewDocument_WhenListenerNavigatesAsOldRegionsAreCleared", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });

    await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      element.addEventListener("tb-pdf-regions-changed", () => void element.goToPage(2), { once: true });
      await element.open({ kind: "url", url });
    }, fixtureUrl("a4"));

    await viewer.waitForPage(1);
    await expect(viewer.pageElement(1)).toHaveAttribute("data-page-width", "595");
    await expect(viewer.host).toHaveAttribute("data-current-page", "1");
  });
});

test.describe("handles", () => {
  test("handles_ShouldHide_WhenSelectedRegionStopsBeingSelectable", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await viewer.host.evaluate((element: PdfViewerElement) => element.selectRegion("a"));
    await expect(page.locator("[data-handle]")).toHaveCount(8);

    await viewer.host.evaluate((element: PdfViewerElement) => { element.updateRegion("a", { selectable: false }); });

    await expect(page.locator("[data-handle]")).toHaveCount(0);
  });
});

test.describe("Blazor bridge", () => {
  test("userChanges_ShouldReachDotNetAsOneMessage_WhenUserDrawsRegionThatIsSelectedOnCreate", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, selectOnCreate: true });
    const calls = await attachRecording(viewer, { regions: true, selection: true });

    await drawRegion(viewer);

    const id = await page.locator("[data-region-id]").getAttribute("data-region-id");
    const message = {
      sequence: 2,
      regions: { added: [{ id, page: 1 }], updated: [], removed: [] },
      selection: { origin: "user", primaryId: id, count: 1 },
    };
    expect(await calls()).toMatchObject([["NotifyChanges", message]]);
    expect(await calls()).toHaveLength(1);
  });

  test("changesMadeByCode_ShouldNotReachDotNet_WhenDotNetHandlesRegionChanges", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachRecording(viewer, { regions: true, selection: false });

    await viewer.host.evaluate(async (element: PdfViewerElement, value) => {
      element.addRegion({ id: "a", page: 1, rect: value });
      element.updateRegion("a", { locked: true });
      element.setRegions([{ id: "b", page: 1, rect: value }]);
      element.removeRegion("b");
      await Promise.resolve();
    }, rect);

    expect(await calls()).toEqual([]);
  });

  for (const [handled, regions, selection] of [["Regions", true, false], ["Selection", false, true]] as const) {
    test(`userChanges_ShouldCarryOnlyHandledKind_WhenDotNetHandlesOnly${handled}`, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1, selectOnCreate: true });
      const calls = await attachRecording(viewer, { regions, selection });

      await drawRegion(viewer);

      const [[method, message]] = await calls() as [[string, { regions: unknown; selection: unknown }]];
      expect(await calls()).toHaveLength(1);
      expect(method).toBe("NotifyChanges");
      expect([message.regions !== null, message.selection !== null]).toEqual([regions, selection]);
    });
  }

  test("userChanges_ShouldNotReachDotNet_WhenItHasNoHandlers", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachRecording(viewer, { regions: false, selection: false });

    await drawRegion(viewer);

    expect(await calls()).toEqual([]);
  });

  test("documentLoaded_ShouldReachDotNetWithFirstPageButNoPageLabels_WhenDocumentDefinesThem", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    const loaded = await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      const calls: unknown[][] = [];
      const dotNet = { invokeMethodAsync: (...call: unknown[]) => { calls.push(call); return Promise.resolve(); } };
      attach(element, dotNet, {}, { regions: false, selection: false, drawn: false, deleteRequested: false,
        wheelZoom: false, password: false });
      await element.open({ kind: "url", url }, 7);
      return calls.filter(([method]) => method === "NotifyDocumentLoaded");
    }, fixtureUrl("page-labels"));

    expect(loaded).toEqual([["NotifyDocumentLoaded", { pageCount: 3, page: 3, loadedWholeSize: null }]]);
  });

  test("selectionChange_ShouldReachDotNetAsCountWithoutIds_WhenSeveralAreSelected", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachRecording(viewer, { regions: false, selection: true });

    const ids = await viewer.host.evaluate((element: PdfViewerElement, value) => {
      element.addRegion({ id: "a", page: 1, rect: value });
      element.addRegion({ id: "b", page: 1, rect: value });
      element.selectRegions(["a", "b"]);
      return new TextDecoder().decode((window as unknown as RecordingWindow).bridge.getSelectedRegionIds());
    }, rect);

    const message = { sequence: 3, regions: null, selection: { origin: "api", primaryId: "b", count: 2 } };
    expect(await calls()).toEqual([["NotifyChanges", message]]);
    expect(JSON.parse(ids)).toEqual(["a", "b"]);
  });

  test("applyRegions_ShouldReplaceWholeRegion_WhenDotNetLeavesValuesOut", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect, kind: "heading", label: "Region", style: { color: "red" },
      cssClass: "emphasized", appData: { section: "3" } });
    await attachRecording(viewer, { regions: true, selection: true });

    await viewer.host.evaluate((_, value) => {
      (window as unknown as RecordingWindow).bridge.applyRegions({ upsert: [{ id: "a", page: 1, rect: value }] });
    }, rect);

    const stored = (await viewer.getRegion("a"))!;
    expect([stored.kind, stored.label, stored.style, stored.cssClass, stored.appData])
      .toEqual([undefined, undefined, undefined, undefined, undefined]);
    await expect(viewer.region("a")).not.toHaveAttribute("data-region-kind");
    await expect(viewer.region("a")).not.toHaveAttribute("data-app-section");
    await expect(viewer.region("a")).toHaveAttribute("class", "tb-pdf-region");
  });

  // A batch from .NET says which change it had last heard of. A user's edit it hadn't heard of yet must survive it.
  for (const [heard, outcome, expected] of [
    [false, "LeaveUserMoveAlone", "140,120,200,100"], [true, "OverwriteUserMove", "5,5,200,100"],
  ] as const) {
    test(`applyRegions_Should${outcome}_WhenDotNetHad${heard ? "" : "Not"}HeardOfIt`, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1 });
      await viewer.addRegion({ id: "a", page: 1, rect });
      await viewer.addRegion({ id: "b", page: 1, rect: { ...rect, y: 400 } });
      const calls = await attachRecording(viewer, { regions: true, selection: false });
      const from = await viewer.center(viewer.region("a"));
      await viewer.drag(from, { x: from.x + 40, y: from.y + 20 });
      const [[, { sequence }]] = await calls() as [[string, { sequence: number }]];

      await viewer.host.evaluate((_, { value, basedOn }) => {
        const upsert = [
          { id: "a", page: 1, rect: { ...value, x: 5, y: 5 } }, { id: "b", page: 1, rect: { ...value, x: 5 } },
        ];
        (window as unknown as RecordingWindow).bridge.applyRegions({ upsert, basedOn });
      }, { value: rect, basedOn: heard ? sequence : sequence - 1 });

      await expect(viewer.region("a")).toHaveAttribute("data-page-rect", expected);
      await expect(viewer.region("b")).toHaveAttribute("data-page-rect", "5,100,200,100");
    });
  }

  test("open_ShouldCloseDocument_WhenFileInputHasNoFile", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      const bridge = attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: true, selection: true, drawn: false, deleteRequested: false, wheelZoom: false, password: false });
      bridge.open({ kind: "file-input", input: document.createElement("input") }, 1);
    });

    await expect(viewer.host).toHaveAttribute("data-document-state", "idle");
  });

  test("open_ShouldOpenTheSameFileAgain_WhenTheInputWasClearedAfterItsFirstOpen", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    const loads = await viewer.recordEvents("tb-pdf-document-loaded");

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      const bridge = attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: true, selection: true, drawn: false, deleteRequested: false, wheelZoom: false, password: false });
      const input = Object.assign(document.createElement("input"), { type: "file" });
      const chosen = new DataTransfer();
      chosen.items.add(new File([await (await fetch("/tests/PdfViewerFixtures/letter.pdf")).arrayBuffer()],
        "trail.pdf"));
      input.files = chosen.files;
      bridge.open({ kind: "file-input", input }, 1);
      await new Promise((loaded) => element.addEventListener("tb-pdf-document-loaded", loaded, { once: true }));
      bridge.open({ kind: "file-input", input }, 1);
    });

    await expect.poll(async () => (await loads()).length).toBe(2);
    await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  });

  // Blazor's InputFile keeps each chosen file on its input, under the name, size and file it reports to .NET.
  async function openBrowserFile(viewer: Viewer, lastModified: number): Promise<void> {
    await viewer.host.evaluate(async (element: PdfViewerElement, wanted: number) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      const bridge = attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: true, selection: true, drawn: false, deleteRequested: false, wheelZoom: false, password: false });
      const file = async (name: string, modified: number) => new File(
        [await (await fetch(`/tests/PdfViewerFixtures/${name}.pdf`)).arrayBuffer()], "trail.pdf",
        { lastModified: modified });
      const input = Object.assign(document.createElement("input"), { _blazorFilesById: {
        1: { name: "trail.pdf", size: 100, blob: await file("letter", 1) },
        2: { name: "trail.pdf", size: 100, blob: await file("range-large", 2) },
      } });
      bridge.open({ kind: "browser-file", input, name: "trail.pdf", size: 100, lastModified: wanted }, 1);
    }, lastModified);
  }

  test("open_ShouldOpenTheChosenFile_WhenTheFieldHoldsAnotherWithTheSameNameAndSize", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await openBrowserFile(viewer, 2);

    await expect(viewer.host).toHaveAttribute("data-page-count", "40");
  });

  test("open_ShouldFailTheDocument_WhenTheFieldNoLongerHoldsTheFile", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await openBrowserFile(viewer, 3);

    await expect(viewer.host).toHaveAttribute("data-document-state", "error");
  });

  test("zoomBy_ShouldDoNothing_WhenNoPageHasBeenSized", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: true, selection: true, drawn: false, deleteRequested: false,
          wheelZoom: false, password: false }).zoomBy(1.25);
    });
    await viewer.open("letter");

    expect((await viewer.pageElement().boundingBox())!.width).toBeGreaterThan(100);
  });

  test("failedCommand_ShouldRaiseError_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const errors = await viewer.recordEvents("tb-pdf-error");

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: true, selection: true, drawn: false, deleteRequested: false,
          wheelZoom: false, password: false }).setRotation(45);
    });

    await expect.poll(errors).toHaveLength(1);
    expect((await errors())[0]).toMatchObject({ code: "command", documentFailed: false });
  });
});

test.describe("Blazor bridge commands", () => {
  test("goToPage_ShouldResolveAfterPageHasRendered_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" }, "mixed-sizes");

    const state = await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      const bridge = attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: false, selection: false, drawn: false, deleteRequested: false, wheelZoom: false, password: false });
      await bridge.goToPage(2);
      return element.querySelector<HTMLElement>(".tb-pdf-page")!.dataset;
    });

    expect([state.pageNumber, state.pageState]).toEqual(["2", "rendered"]);
  });

  test("subscribe_ShouldStartRegionNotifications_WhenDotNetGainsHandlerLater", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    const calls = await attachRecording(viewer, { regions: false, selection: false });
    const from = await viewer.center(viewer.region("a"));

    await viewer.drag(from, { x: from.x + 10, y: from.y });
    const before = await calls();
    await page.evaluate(() => {
      (window as unknown as RecordingWindow).bridge
        .subscribe({ regions: true, selection: false, drawn: false, deleteRequested: false,
          wheelZoom: false, password: false });
    });
    await viewer.drag({ x: from.x + 10, y: from.y }, { x: from.x + 20, y: from.y });

    expect([before, (await calls()).map(([method]) => method)]).toEqual([[], ["NotifyChanges"]]);
  });

  test("rotateBy_ShouldAddToCurrentRotation_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.setRotation(90);

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: false, selection: false, drawn: false, deleteRequested: false, wheelZoom: false, password: false })
        .rotateBy(90);
    });

    await expect(viewer.pageElement()).toHaveAttribute("data-rotation", "180");
  });

  test("configure_ShouldApplyOptionsLive_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });

    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      attach(element, { invokeMethodAsync: () => Promise.resolve() }, {},
        { regions: false, selection: false, drawn: false, deleteRequested: false, wheelZoom: false, password: false })
        .configure({ regionHitArea: "border" });
    });

    await expect(viewer.host).toHaveAttribute("data-region-hit-area", "border");
  });
});

type WaitingWindow = RecordingWindow & { finishHandler: () => void; failHandler: (error: Error) => void };

/**
 * Attaches a bridge whose .NET side handles drawn regions, with a handler that stays unfinished until the test
 * finishes or fails it, as one waiting on a dialog does.
 */
async function attachWaitingOnDrawnHandler(viewer: Viewer) {
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
    const waiting = window as unknown as WaitingWindow;
    waiting.dotNetCalls = [];
    const dotNet = {
      invokeMethodAsync: (...call: unknown[]) => {
        waiting.dotNetCalls.push(call);
        return call[0] !== "NotifyRegionDrawn" ? Promise.resolve() : new Promise<void>((resolve, reject) => {
          waiting.finishHandler = resolve;
          waiting.failHandler = reject;
        });
      },
    };
    waiting.bridge = attach(element, dotNet, {},
      { regions: true, selection: false, drawn: true, deleteRequested: false, wheelZoom: false, password: false });
  });
  return () => viewer.page.evaluate(() => (window as unknown as WaitingWindow).dotNetCalls);
}

test.describe("drawn regions that .NET decides on", () => {
  test("regionDrawn_ShouldStayDraftAndReachDotNet_WhenDotNetHandlesDrawnRegions", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachWaitingOnDrawnHandler(viewer);

    const id = await viewer.drawDraft();

    const [[method, { region }]] = await calls() as [[string, { region: { id: string; page: number } }]];
    expect(await calls()).toHaveLength(1);
    expect([method, region.id, region.page]).toEqual(["NotifyRegionDrawn", id, 1]);
    await expect(viewer.drafts).toBeVisible();
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
  });

  test("draft_ShouldBeDiscarded_WhenDotNetHandlerFinishesWithoutCommittingIt", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachWaitingOnDrawnHandler(viewer);
    await viewer.drawDraft();

    await page.evaluate(() => (window as unknown as WaitingWindow).finishHandler());

    await expect(viewer.drafts).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
    expect((await calls()).map(([method]) => method)).toEqual(["NotifyRegionDrawn"]);
  });

  test("draft_ShouldBecomeOneRegion_WhenDotNetAddsItsIdBeforeHandlerFinishes", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachWaitingOnDrawnHandler(viewer);
    const id = await viewer.drawDraft();

    await page.evaluate(({ value, drawn }) => {
      const waiting = window as unknown as WaitingWindow;
      waiting.bridge.applyRegions({ upsert: [{ id: drawn, page: 1, rect: value, label: "Kept region" }] });
      waiting.finishHandler();
    }, { value: rect, drawn: id });

    await expect(viewer.drafts).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(1);
    await expect(viewer.region(id)).toHaveAttribute("aria-label", "Kept region");
    // .NET added the region itself, so it isn't told of it as a change the user made.
    expect((await calls()).map(([method]) => method)).toEqual(["NotifyRegionDrawn"]);
  });

  test("commitDraft_ShouldKeepDraftAsDrawnAndReportItAsUserChange_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachWaitingOnDrawnHandler(viewer);
    const id = await viewer.drawDraft();

    await page.evaluate((drawn) => {
      const waiting = window as unknown as WaitingWindow;
      waiting.bridge.commitDraft(drawn);
      waiting.finishHandler();
    }, id);

    await expect(viewer.region(id)).toBeVisible();
    await expect(viewer.drafts).toHaveCount(0);
    const [, [method, { regions }]] = await calls() as [unknown, [string, { regions: { added: { id: string }[] } }]];
    expect([method, regions.added.map((added) => added.id)]).toEqual(["NotifyChanges", [id]]);
  });

  test("discardDraft_ShouldDropDraftBeforeHandlerFinishes_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await attachWaitingOnDrawnHandler(viewer);
    const id = await viewer.drawDraft();

    await page.evaluate((drawn) => (window as unknown as WaitingWindow).bridge.discardDraft(drawn), id);

    await expect(viewer.drafts).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
  });

  test("draft_ShouldBeDiscarded_WhenNotificationFailsAsOnLostCircuit", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await attachWaitingOnDrawnHandler(viewer);
    await viewer.drawDraft();

    await page.evaluate(() => (window as unknown as WaitingWindow).failHandler(new Error("The circuit is gone.")));

    await expect(viewer.drafts).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
  });

  test("dispose_ShouldDiscardDraft_WhenDotNetHandlerIsStillRunning", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await attachWaitingOnDrawnHandler(viewer);
    await viewer.drawDraft();

    await page.evaluate(() => (window as unknown as WaitingWindow).bridge.dispose());

    await expect(viewer.drafts).toHaveCount(0);
    await expect(page.locator("[data-region-id]")).toHaveCount(0);
  });

  test("dispose_ShouldKeepDraftThatAnotherListenerHolds_WhenCalled", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await attachRecording(viewer, { regions: false, selection: false });
    await viewer.keepDrawnRegionsAsDrafts();
    await viewer.drawDraft();

    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.dispose());

    await expect(viewer.drafts).toHaveCount(1);
  });
});

test.describe("wheel zoom that .NET counts", () => {
  for (const wheelZoom of [true, false]) {
    test(`controlWheel_ShouldTellDotNetOnlyWhenSubscribed_WhenWheelZoomSubscriptionIs${wheelZoom}`, async ({ page }) => {
      const viewer = await openViewer(page, { initialZoom: 1 });
      const calls = await attachRecording(viewer, { regions: false, selection: false, wheelZoom });
      const zooms = await viewer.recordEvents("tb-pdf-wheel-zoom");
      const point = await viewer.pagePoint(0.5, 0.25);
      await page.mouse.move(point.x, point.y);

      await page.keyboard.down("Control");
      await page.mouse.wheel(0, -100);
      await page.keyboard.up("Control");

      await expect.poll(async () => (await zooms()).length).toBe(1);
      const wheelCalls = (await calls()).map(([method]) => method).filter((method) => method === "NotifyWheelZoom");
      expect(wheelCalls).toEqual(wheelZoom ? ["NotifyWheelZoom"] : []);
    });
  }

  test("password_ShouldAskDotNetAndOpenWithItsAnswer_WhenADocumentNeedsOne", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    const calls = await attachRecording(viewer, { regions: false, selection: false, password: true });

    await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
      fixtureUrl("encrypted-user"));
    await expect.poll(calls).toContainEqual(["NotifyPasswordRequired", { incorrect: false }]);
    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.submitPassword("user"));

    await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  });

  test("password_ShouldFailTheDocument_WhenTheQuestionNeverReachesDotNet", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await viewer.host.evaluate(async (element: PdfViewerElement) => {
      const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
      // As when the circuit is lost before the question reaches .NET.
      const dotNet = {
        invokeMethodAsync: (method: unknown) =>
          method === "NotifyPasswordRequired" ? Promise.reject(new Error("The circuit is gone.")) : Promise.resolve(),
      };
      attach(element, dotNet, {}, { regions: false, selection: false, drawn: false, deleteRequested: false,
        wheelZoom: false, password: true });
    });

    await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
      fixtureUrl("encrypted-user"));

    await expect(viewer.host).toHaveAttribute("data-error-code", "password-required");
  });

  test("password_ShouldFailTheDocumentWithoutAsking_WhenDotNetStopsAskingWhileItOpens", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    const calls = await attachRecording(viewer, { regions: false, selection: false, password: true });
    // Held back, so .NET stops asking after the open has started and before the document asks for its password.
    let release!: () => void;
    const released = new Promise<void>((resolve) => release = resolve);
    await page.route("**/encrypted-user.pdf", async (route) => {
      await released;
      await route.continue();
    });
    const requested = page.waitForRequest("**/encrypted-user.pdf");

    await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
      fixtureUrl("encrypted-user"));
    await requested;
    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.subscribe({ regions: false,
      selection: false, drawn: false, deleteRequested: false, wheelZoom: false, password: false }));
    release();

    await expect(viewer.host).toHaveAttribute("data-error-code", "password-required");
    expect((await calls()).map(([method]) => method)).not.toContain("NotifyPasswordRequired");
  });

  test("password_ShouldFailTheDocument_WhenDotNetCancels", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    const calls = await attachRecording(viewer, { regions: false, selection: false, password: true });

    await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
      fixtureUrl("encrypted-user"));
    await expect.poll(calls).toContainEqual(["NotifyPasswordRequired", { incorrect: false }]);
    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.cancelPassword());

    await expect(viewer.host).toHaveAttribute("data-error-code", "password-required");
  });

  test("print_ShouldResolveAndReportTheFailure_WhenItFails", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await attachRecording(viewer, { regions: false, selection: false });
    const errors = await viewer.recordEvents("tb-pdf-error");

    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.print());

    expect(await errors()).toEqual([{ code: "command", message: "No document is open.", documentFailed: false }]);
  });

  test("setZoom_ShouldTellDotNetTheNewZoom_WhenItChanges", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    const calls = await attachRecording(viewer, { regions: false, selection: false });

    await viewer.setZoom(2);

    await expect.poll(calls).toContainEqual(["NotifyZoomChanged", { zoom: 2, mode: null }]);
  });
});

test.describe("editing that .NET takes part in", () => {
  test("deleteKey_ShouldAskDotNetAndRemoveNothing_WhenDotNetHandlesDeleteRequests", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect, kind: "heading" });
    const calls = await attachRecording(viewer, { regions: true, selection: false, deleteRequested: true });

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    const [[method, { region }]] = await calls() as [[string, { region: { id: string; kind: string } }]];
    expect(await calls()).toHaveLength(1);
    expect([method, region.id, region.kind]).toEqual(["NotifyDeleteRequested", "a", "heading"]);
    await expect(viewer.region("a")).toHaveCount(1);
  });

  test("deleteKey_ShouldRemoveRegionAndReportIt_WhenDotNetHasNoHandlerForDeleteRequests", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    const calls = await attachRecording(viewer, { regions: true, selection: false });

    await viewer.region("a").focus();
    await page.keyboard.press("Delete");

    await expect(viewer.region("a")).toHaveCount(0);
    const [[method, { regions }]] = await calls() as [[string, { regions: { removed: { id: string }[] } }]];
    expect([method, regions.removed.map(({ id }) => id)]).toEqual(["NotifyChanges", ["a"]]);
  });

  test("setReadOnly_ShouldSuspendAndResumeEditing_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await attachRecording(viewer, { regions: false, selection: false });
    const from = await viewer.center(viewer.region("a"));

    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.setReadOnly(true));
    await viewer.drag(from, { x: from.x + 40, y: from.y });
    const whileReadOnly = await viewer.region("a").getAttribute("data-page-rect");
    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.setReadOnly(false));
    await viewer.drag(from, { x: from.x + 40, y: from.y });

    expect(whileReadOnly).toBe("100,100,200,100");
    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "140,100,200,100");
  });

  test("moveRegionBy_ShouldMoveRegionAndReportNudgeToDotNet_WhenSentFromDotNet", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    const calls = await attachRecording(viewer, { regions: true, selection: false });

    await page.evaluate(() => (window as unknown as RecordingWindow).bridge.moveRegionBy("a", 10, 5));

    await expect(viewer.region("a")).toHaveAttribute("data-page-rect", "110,105,200,100");
    const [[method, { regions }]] = await calls() as [[string, { regions: { updated: { gesture: string }[] } }]];
    expect([method, regions.updated.map(({ gesture }) => gesture)]).toEqual(["NotifyChanges", ["nudge"]]);
  });

  test("selectRegionIfPresent_ShouldSelectNothingAndSaySo_WhenRegionIsGone", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 });
    await viewer.addRegion({ id: "a", page: 1, rect });
    await attachRecording(viewer, { regions: false, selection: false });

    const present = await page.evaluate(() => (window as unknown as RecordingWindow).bridge.selectRegionIfPresent("a"));
    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "true");
    const gone = await page.evaluate(() => (window as unknown as RecordingWindow).bridge.selectRegionIfPresent("gone"));

    await expect(viewer.region("a")).toHaveAttribute("aria-selected", "false");
    expect([present.present, gone.present]).toEqual([true, false]);
    expect(gone.sequence).toBeGreaterThan(present.sequence);
  });
});

test.describe("commands sent while a document opens", () => {
  test("goToPage_ShouldOpenOnThatPageAndResolveOnceShown_WhenSentBeforeDocumentLoads", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    const result = await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      const rendered: number[] = [];
      element.addEventListener("tb-pdf-page-rendered", (event) => rendered.push((event as CustomEvent).detail.page));
      element.configure({ layout: "single-page" });
      void element.open({ kind: "url", url });
      await element.goToPage(3);
      return { rendered, state: element.querySelector<HTMLElement>(".tb-pdf-page")!.dataset.pageState };
    }, fixtureUrl("mixed-sizes"));

    expect(result).toEqual({ rendered: [3], state: "rendered" });
    await expect(viewer.host).toHaveAttribute("data-current-page", "3");
  });

  test("setPageRotation_ShouldApply_WhenSentBeforeDocumentLoads", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      void element.open({ kind: "url", url });
      await element.setPageRotation(1, 90);
    }, fixtureUrl("letter"));

    await expect(viewer.pageElement()).toHaveAttribute("data-rotation", "90");
  });

  test("getPageInfo_ShouldAnswer_WhenAskedBeforeDocumentLoads", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    const info = await viewer.host.evaluate((element: PdfViewerElement, url) => {
      void element.open({ kind: "url", url });
      return element.getPageInfo(2);
    }, fixtureUrl("mixed-sizes"));

    expect(info.page).toBe(2);
  });

  test("goToPage_ShouldNotWaitForDiscardedDocument_WhenSentAfterCloseDuringLoad", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    const result = await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
      let discardedLoadFinished = false;
      void element.open({ kind: "url", url }).then(() => { discardedLoadFinished = true; });
      void element.close();
      await element.goToPage(2);
      return { discardedLoadFinished, state: element.dataset.documentState };
    }, fixtureUrl("mixed-sizes"));

    expect(result).toEqual({ discardedLoadFinished: false, state: "idle" });
  });
});
