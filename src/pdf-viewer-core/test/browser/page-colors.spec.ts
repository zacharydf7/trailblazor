import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { PageColorsMode } from "../../src/viewer-options.js";
import { Viewer } from "./support.js";

type Color = [red: number, green: number, blue: number];

const paper: Color = [28, 28, 30];
const photo: Color = [40, 96, 160];
const white: Color = [255, 255, 255];

async function setColors(viewer: Viewer, mode: PageColorsMode): Promise<void> {
  await viewer.host.evaluate((host: PdfViewerElement, value) => {
    host.pageColors = value;
  }, mode);
}

/** The color of a page's canvas at a point, in CSS pixels of the page. */
function colorAt(viewer: Viewer, x: number, y: number, pageNumber = 1): Promise<Color> {
  // Found from the page each time, since painting again replaces the canvas.
  return viewer.pageElement(pageNumber).evaluate((element, [left, top]) => {
    const canvas = element.querySelector<HTMLCanvasElement>(".tb-pdf-canvas")!;
    const ratio = canvas.width / canvas.clientWidth;
    const { data } = canvas.getContext("2d")!.getImageData(left! * ratio, top! * ratio, 1, 1);
    return [data[0]!, data[1]!, data[2]!] as Color;
  }, [x, y]);
}

/** Waits for the canvas to show a color at a point, within the step or two that color profiles round to. */
async function expectColor(viewer: Viewer, x: number, y: number, color: Color, pageNumber = 1): Promise<void> {
  await expect.poll(async () => (await colorAt(viewer, x, y, pageNumber))
    .every((channel, index) => Math.abs(channel - color[index]!) <= 3),
  { message: `the color at ${x}, ${y} to be ${color.join(" ")}` }).toBe(true);
}

/** Scrolls the first page to a point, in CSS pixels of the page. */
async function scrollPageTo(viewer: Viewer, x: number, y: number): Promise<void> {
  await viewer.host.evaluate((host, [left, top]) => {
    const pageElement = host.querySelector(".tb-pdf-page") as HTMLElement;
    host.querySelector(".tb-pdf-viewport")!.scrollTo(pageElement.offsetLeft + left!, pageElement.offsetTop + top!);
  }, [x, y]);
}

/** The colors of the sharper canvas over the part in view at points of the page, or null without the canvas. */
function detailColorsAt(viewer: Viewer, points: [x: number, y: number][]): Promise<number[][] | null> {
  return viewer.pageElement().evaluate((element, at) => {
    const canvas = element.querySelector<HTMLCanvasElement>(".tb-pdf-detail");
    if (canvas === null) {
      return null;
    }
    const ratio = canvas.width / canvas.clientWidth;
    return at.map(([x, y]) => [...canvas.getContext("2d")!.getImageData(
      (x - canvas.offsetLeft) * ratio, (y - canvas.offsetTop) * ratio, 1, 1).data].slice(0, 3));
  }, points);
}

async function openImages(page: Page, mode: PageColorsMode = "dark"): Promise<Viewer> {
  const viewer = new Viewer(page);
  await viewer.goto();
  await setColors(viewer, mode);
  await viewer.open("images");
  await viewer.setZoom(1);
  return viewer;
}

test.describe("page colors", () => {
  test("page_ShouldBeLightOnDarkKeepingHuesAndPhotos_WhenPageColorsAreDark", async ({ page }) => {
    const viewer = await openImages(page);

    await expectColor(viewer, 20, 20, paper);
    await expect(viewer.pageElement()).toHaveCSS("background-color", "rgb(28, 28, 30)");
    // The ink stays red, at the lightness pure red has turned over.
    const [red, green, blue] = await colorAt(viewer, 200, 200);
    expect(red).toBeGreaterThan(green + 40);
    expect(Math.abs(green - blue)).toBeLessThan(6);
    // The photo keeps its colors, and the scan's white goes dark and its black band light.
    await expectColor(viewer, 150, 430, photo);
    // No light line around it.
    for (const x of [99, 100, 101, 198, 199, 200]) {
      expect(Math.max(...await colorAt(viewer, x, 430)), `at ${x}`).toBeLessThanOrEqual(photo[2] + 3);
    }
    await expectColor(viewer, 370, 430, paper);
    await expectColor(viewer, 312, 430, [212, 212, 212]);
    // So does the end of a scan that's mostly off the page.
    await expectColor(viewer, 20, 530, paper);
  });

  test("photo_ShouldKeepItsColors_WhenThePageIsRotatedOrZoomed", async ({ page }) => {
    const viewer = await openImages(page);

    // Page 2 is turned a quarter clockwise, so a point at 150, 430 lands at 792 - 430, 150.
    await viewer.goToPage(2);
    await expectColor(viewer, 362, 150, photo, 2);
    await expectColor(viewer, 362, 370, paper, 2);
    await viewer.goToPage(1);
    await viewer.setZoom(2);

    await expectColor(viewer, 300, 860, photo);
    await expectColor(viewer, 740, 860, paper);
  });

  test("detail_ShouldHaveTheSameColors_WhenThePageIsTooBigForOneCanvas", async ({ page }) => {
    const viewer = await openImages(page);
    await viewer.setZoom(10);
    await scrollPageTo(viewer, 900, 3900);

    // The photo is 1000 to 2000 across and 4000 to 4600 down.
    await expect.poll(() => detailColorsAt(viewer, [[1200, 4100], [950, 3950]])).toEqual([photo, paper]);
  });

  test("detail_ShouldTurnAScanOver_WhenItHoldsOnlyItsDarkEdge", async ({ page }) => {
    await page.setViewportSize({ width: 200, height: 200 });
    const viewer = await openImages(page);
    await viewer.setZoom(10);

    // The scan is 3000 to 4000 across and 4000 to 4600 down, with its black band up to 3250.
    await scrollPageTo(viewer, 2900, 4200);

    await expect.poll(() => detailColorsAt(viewer, [[2950, 4300], [3050, 4300]])).toEqual([paper, [212, 212, 212]]);
  });

  test("page_ShouldBeDrawnAgain_WhenTheModeChanges", async ({ page }) => {
    const viewer = await openImages(page, "original");
    const changes = await viewer.recordEvents("tb-pdf-page-colors-change");
    await expectColor(viewer, 20, 20, white);

    await setColors(viewer, "dark");
    await expectColor(viewer, 20, 20, paper);
    await setColors(viewer, "original");

    await expectColor(viewer, 20, 20, white);
    await expectColor(viewer, 370, 430, white);
    await expect(viewer.pageElement()).toHaveCSS("background-color", "rgb(255, 255, 255)");
    expect(await changes()).toEqual([{ dark: true }, { dark: false }]);
  });

  test("page_ShouldFollowTheColorScheme_WhenPageColorsFollowTheTheme", async ({ page }) => {
    const viewer = await openImages(page, "theme");
    await expectColor(viewer, 20, 20, white);

    await page.evaluate(() => { document.documentElement.style.colorScheme = "dark"; });
    await expectColor(viewer, 20, 20, paper);
    await expect(viewer.host).toHaveAttribute("data-page-colors", "dark");
    await page.evaluate(() => { document.documentElement.style.colorScheme = "light"; });

    await expectColor(viewer, 20, 20, white);
  });

  test("page_ShouldFollowTheDevice_WhenTheThemeDoes", async ({ page }) => {
    const viewer = await openImages(page, "theme");
    await page.evaluate(() => { document.documentElement.style.colorScheme = "light dark"; });

    await page.emulateMedia({ colorScheme: "dark" });

    await expectColor(viewer, 20, 20, paper);
  });

  test("page_ShouldFollowTheColorScheme_WhenTheAppTurnsTransitionsOff", async ({ page }) => {
    const viewer = await openImages(page, "theme");
    await page.addStyleTag({ content: "*, *::before, *::after { transition: none !important; }" });

    await page.evaluate(() => { document.documentElement.style.colorScheme = "dark"; });

    await expectColor(viewer, 20, 20, paper);
  });

  test("page_ShouldHaveTheThemesColors_WhenTheThemeChangedWhileTheViewerWasHidden", async ({ page }) => {
    const viewer = await openImages(page, "theme");
    // The viewer learns that it's hidden once a frame has been drawn without it.
    await viewer.host.evaluate(async (host) => {
      host.style.display = "none";
      await new Promise(requestAnimationFrame);
      await new Promise(requestAnimationFrame);
    });
    await page.evaluate(() => { document.documentElement.style.colorScheme = "dark"; });

    await viewer.host.evaluate((host) => { host.style.display = ""; });

    await expectColor(viewer, 20, 20, paper);
  });

  test("page_ShouldHaveTheThemesColors_WhenHiddenAndShownAroundAThemeChangeInOneFrame", async ({ page }) => {
    const viewer = await openImages(page, "theme");

    // The viewer's size is the same in the frames before and after.
    await viewer.host.evaluate((host) => {
      host.style.display = "none";
      getComputedStyle(host).display;
      document.documentElement.style.colorScheme = "dark";
      host.style.display = "";
    });

    await expectColor(viewer, 20, 20, paper);
  });

  test("page_ShouldHaveTheColorsAroundIt_WhenTheViewerMovesIntoADarkPartOfTheApp", async ({ page }) => {
    const viewer = await openImages(page, "theme");

    await viewer.host.evaluate((host) => {
      const dark = document.createElement("div");
      dark.style.cssText = "color-scheme: dark; height: 100%";
      host.replaceWith(dark);
      dark.append(host);
    });

    await expectColor(viewer, 20, 20, paper);
  });

  test("page_ShouldTakeTheAppsColors_WhenTheyChange", async ({ page }) => {
    const viewer = await openImages(page);

    await page.evaluate(() => {
      document.documentElement.style.setProperty("--tb-pdf-dark-paper", "rgb(10 30 20)");
      document.documentElement.style.setProperty("--tb-pdf-dark-text", "light-dark(red, rgb(200 230 210))");
    });

    await expectColor(viewer, 20, 20, [10, 30, 20]);
    await expectColor(viewer, 312, 430, [200, 230, 210]);
    await expectColor(viewer, 150, 430, photo);
  });

  test("page_ShouldKeepLightAndDarkInPlace_WhenItsPaperIsLighterThanItsText", async ({ page }) => {
    const viewer = await openImages(page);
    await viewer.addRegion({ id: "plain", page: 1, rect: { x: 80, y: 20, width: 40, height: 40 } });

    await page.evaluate(() => {
      document.documentElement.style.setProperty("--tb-pdf-dark-paper", "rgb(244 236 216)");
      document.documentElement.style.setProperty("--tb-pdf-dark-text", "rgb(60 47 30)");
    });

    await expectColor(viewer, 20, 20, [244, 236, 216]);
    await expectColor(viewer, 312, 430, [60, 47, 30]);
    await expectColor(viewer, 150, 430, photo);
    // The color for light paper.
    await expect(viewer.region("plain")).toHaveCSS("border-top-color", "rgb(21, 101, 192)");
  });

  test("region_ShouldTakeTheColorForItsPaper_WhenTheColorHasOneForEach", async ({ page }) => {
    const viewer = await openImages(page, "original");
    await viewer.addRegion({ id: "own", page: 1, rect: { x: 20, y: 20, width: 40, height: 40 },
      style: { color: "light-dark(rgb(1, 1, 1), rgb(2, 2, 2))" } });
    await viewer.addRegion({ id: "plain", page: 1, rect: { x: 80, y: 20, width: 40, height: 40 } });
    // A dark app around white paper doesn't change the regions on it.
    await page.evaluate(() => { document.documentElement.style.colorScheme = "dark"; });
    await expect(viewer.region("own")).toHaveCSS("border-top-color", "rgb(1, 1, 1)");
    await expect(viewer.region("plain")).toHaveCSS("border-top-color", "rgb(21, 101, 192)");

    await setColors(viewer, "dark");

    await expect(viewer.region("own")).toHaveCSS("border-top-color", "rgb(2, 2, 2)");
    await expect(viewer.region("plain")).toHaveCSS("border-top-color", "rgb(144, 202, 249)");
  });

  test("regionStyle_ShouldDrawEveryRegionWithoutItsOwn_WhenSetOrChanged", async ({ page }) => {
    const viewer = await openImages(page, "original");
    const setStyle = (style: PdfViewerElement["regionStyle"]) => viewer.host.evaluate((host: PdfViewerElement, value) => {
      host.regionStyle = value;
    }, style);
    await viewer.addRegion({ id: "own", page: 1, rect: { x: 20, y: 20, width: 40, height: 40 },
      style: { color: "rgb(1, 1, 1)" } });
    await viewer.addRegion({ id: "plain", page: 1, rect: { x: 80, y: 20, width: 40, height: 40 } });
    await viewer.addRegion({ id: "later", page: 2, rect: { x: 80, y: 20, width: 40, height: 40 } });

    await setStyle({ color: "rgb(3, 3, 3)", fill: "rgb(4, 4, 4)", borderWidth: 3, borderStyle: "dotted" });

    const own = viewer.region("own");
    const plain = viewer.region("plain");
    await expect(own).toHaveCSS("border-top-color", "rgb(1, 1, 1)");
    await expect(own).toHaveCSS("background-color", "rgb(4, 4, 4)");
    await expect(plain).toHaveCSS("border-top-color", "rgb(3, 3, 3)");
    await expect(plain).toHaveCSS("border-top-style", "dotted");
    await expect(plain).toHaveCSS("border-top-width", "3px");
    // Page units follow the zoom.
    await viewer.setZoom(2);
    await expect(plain).toHaveCSS("border-top-width", "6px");
    await viewer.goToPage(2);
    await expect(viewer.region("later")).toHaveCSS("border-top-color", "rgb(3, 3, 3)");

    await setStyle(null);

    await expect(viewer.region("later")).toHaveCSS("border-top-color", "rgb(21, 101, 192)");
  });

  test("thumbnail_ShouldKeepTheDocumentsColors_WhenPagesAreDarkUnlessAskedForAsShown", async ({ page }) => {
    const viewer = await openImages(page);

    const corners = await viewer.host.evaluate(async (host: PdfViewerElement) => {
      const cornerOf = async (asShown: boolean) => {
        const image = new Image();
        image.src = await host.thumbnail(1, 120, asShown);
        await image.decode();
        const canvas = document.createElement("canvas");
        const context = canvas.getContext("2d")!;
        context.drawImage(image, 0, 0);
        return [...context.getImageData(5, 5, 1, 1).data].slice(0, 3);
      };
      return [await cornerOf(false), await cornerOf(true)];
    });

    expect(corners).toEqual([white, paper]);
  });
});
