import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { expectRectsClose, openViewer } from "./support.js";

const webLink = { name: "Link to https://example.com/trails" };

test("links_ShouldBeRealLinksOverTheirRectangles_WhenThePageHasThem", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");

  await expect(viewer.pageElement(1).locator(".tb-pdf-link")).toHaveCount(4);

  const web = page.getByRole("link", webLink);
  await expect(web).toHaveAttribute("href", "https://example.com/trails");
  await expect(web).toHaveAttribute("target", "_blank");
  await expect(web).toHaveAttribute("rel", "noopener noreferrer");
  expectRectsClose(await viewer.boundsOnPage(web), { x: 72, y: 80, width: 200, height: 20 }, 1);
  const toPage = page.getByRole("link", { name: "Go to page 2" }).first();
  await expect(toPage).toHaveAttribute("data-link-page", "2");
  expectRectsClose(await viewer.boundsOnPage(toPage), { x: 72, y: 120, width: 200, height: 20 }, 1);
});

test("links_ShouldGoToTheirPages_WhenNamedByADestinationOrAnAction", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");

  const byName = page.getByRole("link", { name: "Go to page 1" });
  const byAction = page.getByRole("link", { name: "Go to page 2" }).last();

  expectRectsClose(await viewer.boundsOnPage(byName), { x: 72, y: 160, width: 200, height: 20 }, 1);
  expectRectsClose(await viewer.boundsOnPage(byAction), { x: 72, y: 360, width: 200, height: 20 }, 1);
});

test("links_ShouldNotShow_WhenTheyGoNowhereOrToAScript", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");
  await expect(viewer.pageElement(1).locator(".tb-pdf-link")).toHaveCount(4);

  const targets = await viewer.pageElement(1).locator(".tb-pdf-link").evaluateAll((links) =>
    links.map((link) => link.getAttribute("href")));

  expect(targets).toEqual(["https://example.com/trails", "#", "#", "#"]);
});

test("pageLink_ShouldGoToItsPage_WhenClicked", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");

  await page.getByRole("link", { name: "Go to page 2" }).first().click();

  await expect(viewer.host).toHaveAttribute("data-current-page", "2");
});

test("pageLink_ShouldGoToItsPageAndKeepFocusInTheViewer_WhenEnterIsPressedOnIt", async ({ page }) => {
  for (const layout of ["continuous", "single-page"] as const) {
    const viewer = await openViewer(page, { initialZoom: 1, layout }, "links");

    await page.getByRole("link", { name: "Go to page 2" }).first().press("Enter");

    await expect(viewer.host).toHaveAttribute("data-current-page", "2");
    await expect(page.locator(".tb-pdf-viewport")).toBeFocused();
  }
});

test("links_ShouldTurnWithThePage_WhenThePagesAreRotated", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");
  const web = page.getByRole("link", webLink);
  await expect(web).toHaveCount(1);

  await viewer.setRotation(90);

  await expect.poll(async () => (await viewer.boundsOnPage(web)).width).toBeCloseTo(20, 0);
  expectRectsClose(await viewer.boundsOnPage(web), { x: 692, y: 72, width: 20, height: 200 }, 1);
});

test("links_ShouldStayOverTheirRectangles_WhenRegionsUseDisplayCoordinatesOnARotatedPage", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1, coordinates: "display" }, "links");
  const web = page.getByRole("link", webLink);
  await expect(web).toHaveCount(1);

  await viewer.setRotation(90);

  await expect.poll(async () => (await viewer.boundsOnPage(web)).width).toBeCloseTo(20, 0);
  expectRectsClose(await viewer.boundsOnPage(web), { x: 692, y: 72, width: 20, height: 200 }, 1);
});

test("links_ShouldGrowWithThePage_WhenZoomedIn", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 2 }, "links");

  expectRectsClose(await viewer.boundsOnPage(page.getByRole("link", webLink)),
    { x: 144, y: 160, width: 400, height: 40 }, 1);
});

test("links_ShouldComeBeforeTheRegionsInTabOrder_WhenTabbingThroughAPage", async ({ page, browserName }) => {
  test.skip(browserName === "webkit", "Safari's Tab skips links unless its Press Tab to highlight each item is on.");
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");
  await viewer.addRegion({ id: "a", page: 1, rect: { x: 300, y: 300, width: 100, height: 50 } });
  await page.locator(".tb-pdf-viewport").focus();

  await page.keyboard.press("Tab");
  const first = await page.evaluate(() => document.activeElement?.getAttribute("aria-label"));
  for (let link = 1; link < 4; link++) {
    await page.keyboard.press("Tab");
  }
  await page.keyboard.press("Tab");

  expect(first).toBe(webLink.name);
  await expect(viewer.region("a")).toBeFocused();
});

test("region_ShouldTakeThePointer_WhenDrawnOverALink", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");
  await viewer.addRegion({ id: "over", page: 1, rect: { x: 72, y: 120, width: 200, height: 20 } });

  await viewer.region("over").click();

  await expect(viewer.region("over")).toHaveAttribute("aria-selected", "true");
  await expect(viewer.host).toHaveAttribute("data-current-page", "1");
});

test("links_ShouldTakeTheirNamesFromTheLabels_WhenTheLabelsChange", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");
  await expect(viewer.pageElement(1).locator(".tb-pdf-link")).toHaveCount(4);

  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.labels = { link: "Verweis auf {0}", pageLink: "Zu Seite {0}" };
  });

  await expect(page.getByRole("link", { name: "Verweis auf https://example.com/trails" })).toHaveCount(1);
  await expect(page.getByRole("link", { name: "Zu Seite 2" })).toHaveCount(2);
});

test("links_ShouldNotShow_WhenThePageHasNone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await expect(viewer.pageElement(1)).toHaveAttribute("data-text-state", "ready");

  await expect(viewer.pageElement(1).locator(".tb-pdf-links")).toHaveCount(0);
});
