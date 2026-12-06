import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import { readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { expectRectsClose, fixturesDirectory, fixtureUrl, manifest, openViewer, Viewer } from "./support.js";

test("open_ShouldUseRealWorkerAndReportPageCount_WhenGivenValidDocument", async ({ page }) => {
  const viewer = new Viewer(page);
  viewer.failOnFakeWorker();
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-document-loaded");

  await viewer.open("letter");

  await expect(viewer.host).toHaveAttribute("data-page-count", "3");
  expect(await events()).toEqual([{ pageCount: 3, pageLabels: null, loadedWholeSize: null }]);
});

test("open_ShouldReportPageLabels_WhenDocumentDefinesThem", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-document-loaded");

  await viewer.open("page-labels");

  expect(await events()).toEqual([{ pageCount: 3, pageLabels: ["i", "ii", "iii"], loadedWholeSize: null }]);
});

test("getPageInfo_ShouldReportUnrotatedSizeAndRotation_WhenPageIsNotDisplayed", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "mixed-sizes");

  const info = await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(3));

  expect(info).toEqual({ page: 3, label: null, width: 400, height: 500, rotation: 90 });
  await expect(viewer.host).toHaveAttribute("data-current-page", "1");
});

test("getPageInfo_ShouldReportSizeAsDisplayed_WhenCoordinatesAreDisplay", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1, coordinates: "display" }, "mixed-sizes");

  const info = await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(3));

  expect(info).toEqual({ page: 3, label: null, width: 500, height: 400, rotation: 90 });
});

test("getPageInfo_ShouldReportPageLabel_WhenDocumentDefinesLabels", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "page-labels");

  const info = await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(2));

  expect(info.label).toBe("ii");
});

test("getPageInfo_ShouldKeepPageLabel_WhenListenerTriesToChangeReportedLabels", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.addEventListener("tb-pdf-document-loaded", ({ detail }) => {
      try {
        (detail.pageLabels as string[]).reverse();
      } catch {
        // A frozen array throws here, which is what keeps the labels intact.
      }
    });
  });

  await viewer.open("page-labels");
  const info = await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(1));

  expect(info.label).toBe("i");
});

test("getPageInfo_ShouldFreePageOnlyAfterItsViewIsGone_WhenAskedAboutDisplayedPage", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1, layout: "single-page" });
  // pdf.js uses the same page class for every document, so a page from a second document gives access to the method
  // that frees a page's resources. Wrapping that method records every page the viewer frees.
  await page.evaluate(async (url) => {
    const pdfJs = await import("/dist/pdfjs/pdf.min.mjs" as string) as typeof import("pdfjs-dist");
    const task = pdfJs.getDocument({ url });
    const pageClass = Object.getPrototypeOf(await (await task.promise).getPage(1)) as { cleanup(): boolean };
    await task.destroy();
    const freed: number[] = [];
    (window as unknown as { freed: number[] }).freed = freed;
    const cleanup = pageClass.cleanup;
    pageClass.cleanup = function (this: { pageNumber: number }) {
      freed.push(this.pageNumber);
      return cleanup.call(this);
    };
  }, fixtureUrl("a4"));
  const freedPages = () => page.evaluate(() => (window as unknown as { freed: number[] }).freed);

  await viewer.host.evaluate((element: PdfViewerElement) => element.getPageInfo(1));
  expect(await freedPages()).toEqual([]);

  await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(2));
  expect(await freedPages()).toEqual([1]);
});

test("zoom_ShouldReportDisplayedScale_WhenZoomIsFitMode", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  expect(await viewer.host.evaluate((element: PdfViewerElement) => element.zoom)).toBeUndefined();

  await viewer.open("letter");

  const zoom = await viewer.host.evaluate((element: PdfViewerElement) => element.zoom);
  expect(zoom).toBeGreaterThan(1);
  await expect(viewer.host).toHaveAttribute("data-zoom", String(zoom));
});

test("zoomChange_ShouldReportEachNewZoomOnce_WhenTheZoomChanges", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-zoom-change");
  await viewer.open("letter");
  const fitted = await viewer.host.evaluate((element: PdfViewerElement) => element.zoom);

  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    await element.setZoom(2);
    await element.setZoom(2);
    await element.setZoom("fit-page");
  });

  const fitPage = await viewer.host.evaluate((element: PdfViewerElement) => element.zoom);
  expect(await events()).toEqual([
    { zoom: fitted, mode: "fit-width" }, { zoom: 2, mode: null }, { zoom: fitPage, mode: "fit-page" }]);
});

test("download_ShouldSaveTheDocumentUnderItsName_WhenNoNameIsGiven", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const [download] = await Promise.all([page.waitForEvent("download"),
    viewer.host.evaluate((element: PdfViewerElement) => element.download())]);

  expect(download.suggestedFilename()).toBe("letter.pdf");
  expect(readFileSync(await download.path())).toEqual(readFileSync(join(fixturesDirectory, "letter.pdf")));
});

test("download_ShouldUseTheSourcesFileName_WhenItGivesOne", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement, url) =>
    element.open({ kind: "url", url, fileName: "statement.pdf" }), fixtureUrl("letter"));

  const [download] = await Promise.all([page.waitForEvent("download"),
    viewer.host.evaluate((element: PdfViewerElement) => element.download())]);

  expect(download.suggestedFilename()).toBe("statement.pdf");
});

test("download_ShouldUseTheNameGiven_WhenGivenOne", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const [download] = await Promise.all([page.waitForEvent("download"),
    viewer.host.evaluate((element: PdfViewerElement) => element.download("statement.pdf"))]);

  expect(download.suggestedFilename()).toBe("statement.pdf");
});

test("getPageInfo_ShouldReject_WhenPageIsBeyondEnd", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const message = await viewer.host.evaluate((element: PdfViewerElement) =>
    element.getPageInfo(4).then(() => "resolved", (error: Error) => error.message));

  expect(message).toContain("from 1 to 3");
});

test("open_ShouldShowInitialPage_WhenGiven", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  await viewer.open("letter", 2);

  await expect(viewer.host).toHaveAttribute("data-current-page", "2");
  await expect(viewer.pageElement(2).locator(".textLayer")).toContainText("Page 2 sample text");
});

test("open_ShouldUseRangeRequests_WhenServerSupportsThem", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const statuses: number[] = [];
  page.on("response", (response) => {
    if (response.url().endsWith("range-large.pdf")) {
      statuses.push(response.status());
    }
  });

  await viewer.open("range-large");

  expect(statuses).toContain(206);
});

/**
 * Records the Range and Cache-Control headers of each request for a file, and returns a function that reads them once
 * all are sent.
 */
function recordRequests(page: Page, fileName = "range-large.pdf") {
  const requests: Promise<{ range?: string; cacheControl?: string }>[] = [];
  page.on("request", (request) => {
    if (request.url().endsWith(fileName)) {
      requests.push(request.allHeaders()
        .then((headers) => ({ range: headers.range, cacheControl: headers["cache-control"] })));
    }
  });
  return () => Promise.all(requests);
}

test("open_ShouldSkipTheCacheForRangeRequests_WhenTheSourceIsSameOrigin", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const requests = recordRequests(page);

  await viewer.open("range-large");

  const sent = await requests();
  expect(sent.filter((request) => request.range !== undefined)).not.toHaveLength(0);
  expect(sent.filter((request) => request.cacheControl !== "no-cache")).toEqual([]);
});

test("open_ShouldSendTheAppsCacheControl_WhenTheSourceSetsOne", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const requests = recordRequests(page);

  await viewer.host.evaluate((element: PdfViewerElement, url) =>
    void element.open({ kind: "url", url, headers: { "cache-control": "max-age=0" } }), fixtureUrl("range-large"));

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  const sent = await requests();
  expect(sent).not.toHaveLength(0);
  expect(sent.filter((request) => request.cacheControl !== "max-age=0")).toEqual([]);
});

// The harness is on 127.0.0.1, so localhost is another origin; there the server allows only Range through CORS.
test("open_ShouldNotAddCacheControl_WhenTheSourceIsCrossOrigin", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const requests = recordRequests(page);

  await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
    `http://localhost:4173${fixtureUrl("range-large")}`);

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  const sent = await requests();
  expect(sent.filter((request) => request.range !== undefined)).not.toHaveLength(0);
  expect(sent.filter((request) => request.cacheControl !== undefined)).toEqual([]);
});

test("open_ShouldStillOpen_WhenASameOriginUrlRedirectsToAnOriginThatRefusesCacheControl", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
    `/elsewhere${fixtureUrl("range-large")}`);

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
});

test("open_ShouldAskOnce_WhenTheServerAnswersWithAnError", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const requests = recordRequests(page, "missing.pdf");

  await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
    fixtureUrl("missing"));

  await expect(viewer.host).toHaveAttribute("data-error-code", "network");
  expect(await requests()).toHaveLength(1);
});

test("open_ShouldReportNoWholeLoad_WhenServerOffersRanges", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-document-loaded");

  await viewer.open("range-large");
  await viewer.open("thousand-pages");

  expect((await events()).map((event) => event.loadedWholeSize)).toEqual([null, null]);
});

test("open_ShouldReportNoWholeLoad_WhenSourceIsDataUrl", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-document-loaded");
  const data = readFileSync(join(fixturesDirectory, "range-large.pdf")).toString("base64");

  await viewer.host.evaluate((host: PdfViewerElement, url) => host.open({ kind: "url", url }),
    `data:application/pdf;base64,${data}`);

  await expect.poll(async () => (await events()).map((event) => event.loadedWholeSize)).toEqual([null]);
});

test("open_ShouldReportDocumentsSize_WhenServerOffersNoRanges", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-document-loaded");
  await page.route("**/range-large.pdf", async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, headers: { ...response.headers(), "accept-ranges": "none" } });
  });

  await viewer.open("range-large");

  const size = statSync(join(fixturesDirectory, "range-large.pdf")).size;
  expect((await events()).map((event) => event.loadedWholeSize)).toEqual([size]);
});

test("open_ShouldResolveRelativeUrlAgainstTheDocumentsBase_WhenThePageHasOne", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  // As in a Blazor app, whose base is its root while the page's own address is deeper.
  await page.evaluate(() => {
    const base = document.createElement("base");
    base.href = "/tests/PdfViewerFixtures/";
    document.head.prepend(base);
  });

  await viewer.host.evaluate((element: PdfViewerElement) => void element.open({ kind: "url", url: "letter.pdf" }));

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
});

test("open_ShouldReportInvalidPdf_WhenGivenNonPdfData", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-error");

  await viewer.host.evaluate((element: PdfViewerElement) => {
    void element.open({ kind: "data", data: new TextEncoder().encode("this is not a pdf") });
  });

  await expect(viewer.host).toHaveAttribute("data-document-state", "error");
  await expect(viewer.host).toHaveAttribute("data-error-code", "invalid-pdf");
  expect(await events()).toHaveLength(1);
});

test("open_ShouldReportNetworkError_WhenDocumentIsMissing", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  await viewer.host.evaluate((element: PdfViewerElement) => void element.open({ kind: "url", url: "/missing.pdf" }));

  await expect(viewer.host).toHaveAttribute("data-document-state", "error");
  await expect(viewer.host).toHaveAttribute("data-error-code", "network");
});

test("open_ShouldReportNetworkError_WhenTheUrlHasAMalformedEscape", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  await viewer.host.evaluate((element: PdfViewerElement) => void element.open({ kind: "url", url: "/a%zz.pdf" }));

  await expect(viewer.host).toHaveAttribute("data-error-code", "network");
});

test("open_ShouldReportPasswordRequired_WhenDocumentHasUserPassword", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();

  await viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
    fixtureUrl("encrypted-user"));

  await expect(viewer.host).toHaveAttribute("data-document-state", "error");
  await expect(viewer.host).toHaveAttribute("data-error-code", "password-required");
});

test("open_ShouldShowDecryptedPage_WhenDocumentHasOnlyOwnerPassword", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "encrypted-owner");

  await expect(viewer.pageElement().locator(".textLayer")).toContainText("Page 1 sample text");
  expectRectsClose(await viewer.inkBounds(), manifest["encrypted-owner"]![0]!, 1);
});

test("open_ShouldKeepOnlyLatestDocument_WhenCalledRapidly", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const events = await viewer.recordEvents("tb-pdf-document-loaded");

  await viewer.host.evaluate(async (element: PdfViewerElement, urls) => {
    await Promise.all(urls.map((url) => element.open({ kind: "url", url })));
  }, [fixtureUrl("a4"), fixtureUrl("rotate-90"), fixtureUrl("mixed-sizes"), fixtureUrl("letter")]);

  await expect(viewer.host).toHaveAttribute("data-page-count", "3");
  await expect(viewer.pageElement(1)).toHaveAttribute("data-page-width", "612");
  await viewer.waitForPage();
  expect(await events()).toEqual([{ pageCount: 3, pageLabels: null, loadedWholeSize: null }]);
});

test("open_ShouldStartAtFirstPageWithNoRegions_WhenReplacingDocumentWithShorterOne", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter", 3);
  await viewer.addRegion({ id: "a", page: 3, rect: { x: 1, y: 1, width: 5, height: 5 } });

  await viewer.open("a4");

  await expect(viewer.host).toHaveAttribute("data-current-page", "1");
  expect(await viewer.getRegions()).toEqual([]);
});

test("goToPage_ShouldClampAndReportChange_WhenGivenPageBeyondEnd", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter");
  const events = await viewer.recordEvents("tb-pdf-page-change");

  await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(99));
  await viewer.waitForPage(3);

  expect(await events()).toEqual([{ page: 3 }]);
});

test("goToPage_ShouldKeepPageAndFocus_WhenGivenPageAlreadyShown", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter");
  await viewer.addRegion({ id: "a", page: 1, rect: { x: 100, y: 100, width: 200, height: 100 } });
  await viewer.region("a").focus();
  await viewer.pageElement().evaluate((element) => { element.dataset.marked = "true"; });

  await viewer.host.evaluate((element: PdfViewerElement) => element.goToPage(1));

  await expect(viewer.region("a")).toBeFocused();
  await expect(viewer.pageElement()).toHaveAttribute("data-marked", "true");
});

test("goToPage_ShouldEndOnShownPage_WhenGivenItWhileTurnToAnotherPageIsUnderWay", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter");

  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const turn = element.goToPage(2);
    await element.goToPage(1);
    await turn;
  });

  await expect(viewer.host).toHaveAttribute("data-current-page", "1");
});

test("removal_ShouldReturnToIdle_WhenElementLeavesDocument", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter");

  // A removed element can't be found by a locator, so wait from inside the page. Teardown includes stopping the worker.
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    element.remove();
    while (element.dataset.documentState !== "idle") {
      await new Promise((resolve) => setTimeout(resolve, 10));
    }
  });

  expect(await page.locator(".tb-pdf-page").count()).toBe(0);
});

test("close_ShouldLeaveNoWorkerOrPage_WhenDocumentsWereOpenedRepeatedly", async ({ page }) => {
  await page.addInitScript(() => {
    const state = window as unknown as { liveWorkers: number };
    state.liveWorkers = 0;
    window.Worker = class extends Worker {
      constructor(...parameters: ConstructorParameters<typeof Worker>) {
        super(...parameters);
        state.liveWorkers++;
      }

      override terminate(): void {
        state.liveWorkers--;
        super.terminate();
      }
    };
  });
  const liveWorkers = () => page.evaluate(() => (window as unknown as { liveWorkers: number }).liveWorkers);
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter");
  expect(await liveWorkers()).toBe(1);

  await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
    for (let cycle = 0; cycle < 10; cycle++) {
      await element.open({ kind: "url", url });
    }
    await element.close();
  }, fixtureUrl("letter"));

  expect(await liveWorkers()).toBe(0);
  await expect(page.locator(".tb-pdf-page, tb-pdf-viewer canvas")).toHaveCount(0);
});

test("move_ShouldKeepDocumentOpen_WhenElementIsReinsertedImmediately", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.open("letter");

  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const parent = element.parentElement!;
    parent.removeChild(element);
    parent.appendChild(element);
    await new Promise((resolve) => setTimeout(resolve, 0));
  });

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
});

test("multipleViewers_ShouldEachShowOwnDocument_WhenOnSamePage", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await page.evaluate(async ([first, second]) => {
    const hostA = document.querySelector("tb-pdf-viewer") as PdfViewerElement;
    const hostB = document.createElement("tb-pdf-viewer") as PdfViewerElement;
    hostB.id = "second";
    document.body.append(hostB);
    await Promise.all([hostA.open({ kind: "url", url: first! }), hostB.open({ kind: "url", url: second! })]);
  }, [fixtureUrl("letter"), fixtureUrl("a4")]);

  await expect(page.locator("#viewer")).toHaveAttribute("data-page-count", "3");
  await expect(page.locator("#second")).toHaveAttribute("data-page-count", "1");
  await expect(page.locator("#second .tb-pdf-page")).toHaveAttribute("data-page-width", "595");
});
