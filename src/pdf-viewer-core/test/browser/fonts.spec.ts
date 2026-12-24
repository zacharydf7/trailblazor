import { expect, test } from "@playwright/test";
import { expectRectsClose, manifest, openViewer } from "./support.js";

test("page_ShouldDrawGlyphsWhereDocumentPutsThem_WhenFontIsType3", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "type3-font");

  expectRectsClose(await viewer.inkBounds(), manifest["type3-font"]![0]!, 1);
});

test("textLayer_ShouldCoverGlyphs_WhenFontIsType3", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "type3-font");

  const text = viewer.pageElement().locator(".textLayer span", { hasText: "ABBA" });
  const span = await viewer.boundsOnPage(text);
  const ink = await viewer.inkBounds();

  // The span is as wide as the text's advance and as tall as its line, so it's a little larger than the ink.
  expect(span.x).toBeCloseTo(ink.x, 0);
  expect(span.x + span.width).toBeGreaterThanOrEqual(ink.x + ink.width - 1);
  expect(span.x + span.width).toBeLessThanOrEqual(ink.x + ink.width + 12);
  expect(span.y).toBeLessThanOrEqual(ink.y + 1);
  expect(span.y + span.height).toBeGreaterThanOrEqual(ink.y + ink.height - 1);
});

test("textLayer_ShouldHaveJapaneseText_WhenFontNeedsCMapFiles", async ({ page }) => {
  const cMapStatuses: number[] = [];
  page.on("response", (response) => {
    if (response.url().includes("/cmaps/")) {
      cMapStatuses.push(response.status());
    }
  });

  const viewer = await openViewer(page, { initialZoom: 1 }, "cjk-cmap");

  await expect(viewer.pageElement().locator(".textLayer")).toContainText("日本語");
  expect(cMapStatuses.length).toBeGreaterThan(0);
  expect(cMapStatuses.every((status) => status === 200)).toBe(true);
});

// A font the browser has under none of its local names is fetched from the address that follows them, so one there would
// be asked for only on a device without Arial or Helvetica.
test("page_ShouldNameNoFontFileThePackageLacks_WhenStandardFontsAreNotEmbedded", async ({ page }) => {
  await page.addInitScript(() => {
    const sources: string[] = [];
    Object.assign(window, { fontSources: sources });
    window.FontFace = class extends FontFace {
      constructor(family: string, source: string | BufferSource, descriptors?: FontFaceDescriptors) {
        super(family, source, descriptors);
        if (typeof source === "string") {
          sources.push(source);
        }
      }
    };
  });

  const viewer = await openViewer(page, { initialZoom: 1 }, "standard-fonts");

  await expect(viewer.pageElement().locator(".textLayer")).toContainText("Helvetica-BoldOblique");
  const sources = await page.evaluate(() => (window as unknown as { fontSources: string[] }).fontSources);
  expect(sources.filter((source) => source.includes("local(Helvetica")).length).toBeGreaterThan(0);
  expect(sources.filter((source) => source.includes("url("))).toEqual([]);
});

// Text in a standard font the document doesn't embed comes from the fonts on the user's device, except for Symbol and
// ZapfDingbats, which ship with the viewer.
// Each line of the fixture is one of the fourteen fonts, 28 units below the one before.
test("page_ShouldDrawEveryLine_WhenStandardFontsAreNotEmbedded", async ({ page }) => {
  const fonts: string[] = [];
  page.on("response", (response) => {
    if (response.url().endsWith(".pfb")) {
      fonts.push(`${response.status()} ${response.url().split("/").at(-1)}`);
    }
  });

  const viewer = await openViewer(page, { initialZoom: 1 }, "standard-fonts");

  const layer = viewer.pageElement().locator(".textLayer");
  for (const text of ["Helvetica-BoldOblique", "Times-Roman", "Times-BoldItalic", "Courier-BoldOblique", "αβγ"]) {
    await expect(layer).toContainText(text);
  }
  const inkPerLine = await viewer.pageElement().evaluate((element) => {
    const canvas = element.querySelector("canvas")!;
    const { data, width } = canvas.getContext("2d")!.getImageData(0, 0, canvas.width, canvas.height);
    const scale = canvas.width / canvas.getBoundingClientRect().width;
    // The first baseline is 290 units from the top, and a line's glyphs sit within 16 units above it and 5 below.
    return Array.from({ length: 14 }, (_, line) => {
      let dark = 0;
      for (let y = Math.round((274 + 28 * line) * scale); y < Math.round((295 + 28 * line) * scale); y++) {
        for (let x = 0; x < width; x++) {
          const offset = (y * width + x) * 4;
          dark += Number(data[offset]! < 128 && data[offset + 1]! < 128 && data[offset + 2]! < 128);
        }
      }
      return dark;
    });
  });
  expect(inkPerLine.every((dark) => dark > 20), `dark pixels per line: ${inkPerLine.join(", ")}`).toBe(true);
  expect(fonts.sort()).toEqual(["200 FoxitDingbats.pfb", "200 FoxitSymbol.pfb"]);
});
