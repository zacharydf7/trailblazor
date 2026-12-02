import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { expectRectsClose, Viewer } from "./support.js";

async function openLetter(viewer: Viewer, zoom = 1): Promise<void> {
  await viewer.open("letter");
  await viewer.setZoom(zoom);
}

test.describe("theme", () => {
  test("background_ShouldFollowTheThemesSunkenSurface_WhenTrailblazorsTokensAreLoaded", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => document.documentElement.style.setProperty("--tb-color-surface-sunken", "rgb(1, 2, 3)"));

    await openLetter(viewer);

    await expect(viewer.host).toHaveCSS("background-color", "rgb(1, 2, 3)");
  });

  test("background_ShouldBeDarkGray_WhenNoThemeIsLoaded", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();

    await openLetter(viewer);

    await expect(viewer.host).toHaveCSS("background-color", "rgb(82, 86, 89)");
  });

  test("page_ShouldStayWhitePaper_WhenThePageIsDark", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => {
      document.documentElement.style.colorScheme = "dark";
      document.documentElement.style.setProperty("--tb-color-surface-sunken", "rgb(20, 20, 20)");
    });

    await openLetter(viewer);

    await expect(viewer.pageElement()).toHaveCSS("background-color", "rgb(255, 255, 255)");
    // So the system colors of focus rings on the paper stay dark.
    await expect(viewer.pageElement()).toHaveCSS("color-scheme", "light");
    await expect(viewer.host).toHaveCSS("background-color", "rgb(20, 20, 20)");
  });
});

test.describe("right to left", () => {
  test("drawRect_ShouldCreateRegionWhereDragged_WhenThePageIsRightToLeft", async ({ page }) => {
    const viewer = new Viewer(page);
    await viewer.goto();
    await page.evaluate(() => {
      document.documentElement.dir = "rtl";
    });
    // Wide enough to scroll sideways, which a right-to-left page would otherwise start from the right.
    await openLetter(viewer, 2);
    await viewer.setTool("draw-rect");
    const from = await viewer.pagePoint(0.1, 0.1);
    const to = await viewer.pagePoint(0.2, 0.15);

    await viewer.drag(from, to);

    await expect(viewer.host).toHaveCSS("direction", "ltr");
    expect(await viewer.host.evaluate((host: PdfViewerElement) =>
      host.querySelector<HTMLElement>(".tb-pdf-viewport")!.scrollLeft)).toBe(0);
    const region = page.locator("[data-region-id]");
    await expect(region).toHaveCount(1);
    const pageBox = (await viewer.pageElement().boundingBox())!;
    expectRectsClose(await viewer.boundsOnPage(region), {
      x: from.x - pageBox.x, y: from.y - pageBox.y, width: to.x - from.x, height: to.y - from.y,
    }, 1);
  });
});
