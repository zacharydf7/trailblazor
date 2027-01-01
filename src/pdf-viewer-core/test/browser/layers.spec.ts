import { expect, test } from "@playwright/test";
import type { DocumentLayer } from "../../src/engine.js";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { Color, Viewer } from "./support.js";
import { colorAt, openViewer } from "./support.js";

/** The middle of each block of the layers fixture, English and Spanish being in the same place. */
const blocks = [["Ink", 200], ["Names", 330], ["Screen notes", 430], ["Draft", 530]] as const;
const names: Record<string, string> = { "255 0 0": "red", "0 0 255": "blue", "0 255 0": "green", "255 255 0": "yellow",
  "255 0 255": "magenta", "255 255 255": "none" };
const nameOf = (color: Color | number[]) => names[color.slice(0, 3).join(" ")] ?? color.join(" ");

const getLayers = (viewer: Viewer): Promise<DocumentLayer[]> =>
  viewer.host.evaluate((element: PdfViewerElement) => element.getLayers());

/** Shows or hides layers by their names. */
function setLayers(viewer: Viewer, layers: string[], visible: boolean): Promise<void> {
  return viewer.host.evaluate(async (element: PdfViewerElement, [wanted, show]) => {
    const all = (await element.getLayers()).flatMap((layer) => [layer, ...layer.items]);
    await element.setLayersVisible(wanted.map((name) => all.find((layer) => layer.name === name)!.id!), show);
  }, [layers, visible] as const);
}

/** Waits for the page to show each block in a color, or "none" where nothing is drawn. */
async function expectBlocks(viewer: Viewer, colors: string[], pageNumber = 1): Promise<void> {
  await expect.poll(async () => {
    const shown: string[] = [];
    for (const [, y] of blocks) {
      shown.push(nameOf(await colorAt(viewer, 200, y, pageNumber)));
    }
    return shown;
  }).toEqual(colors);
}

/** The colors an image of the first page shows the blocks in. */
function blocksIn(viewer: Viewer, url: string): Promise<string[]> {
  return viewer.page.evaluate(async ([source, places]) => {
    const image = new Image();
    image.src = source;
    await image.decode();
    const canvas = document.createElement("canvas");
    canvas.width = image.naturalWidth;
    canvas.height = image.naturalHeight;
    const context = canvas.getContext("2d")!;
    context.drawImage(image, 0, 0);
    const scale = image.naturalWidth / 612;
    return places.map((y) => [...context.getImageData(200 * scale, y * scale, 1, 1).data]);
  }, [url, blocks.map(([, y]) => y)] as const).then((colors) => colors.map(nameOf));
}

/** Prints, with a stand-in for the print dialog, and gives the image of the first page that it would print. */
async function printFirstPage(viewer: Viewer): Promise<string[]> {
  const url = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    let image = "";
    window.print = () => {
      // The viewer lets go of its images after the print, so this keeps a copy.
      const shown = document.querySelector<HTMLImageElement>(".tb-pdf-print__page img")!;
      const canvas = document.createElement("canvas");
      canvas.width = shown.naturalWidth;
      canvas.height = shown.naturalHeight;
      canvas.getContext("2d")!.drawImage(shown, 0, 0);
      image = canvas.toDataURL();
    };
    await element.print();
    return image;
  });
  return blocksIn(viewer, url);
}

test("getLayers_ShouldListThemAsTheDocumentDoesWithTheRestLast_WhenItHasSome", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");

  const id = expect.any(String);
  expect(await getLayers(viewer)).toEqual([
    { id, name: "Ink", visible: true, items: [] },
    { id: null, name: "Names", visible: true, items: [
      { id, name: "English", visible: true, items: [] }, { id, name: "Spanish", visible: false, items: [] }] },
    { id, name: "Screen notes", visible: true, items: [] },
    { id: null, name: null, visible: true, items: [{ id, name: "Draft", visible: true, items: [] }] },
  ]);
});

test("getLayers_ShouldBeEmpty_WhenTheDocumentHasNone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  expect(await getLayers(viewer)).toEqual([]);
});

test("setLayersVisible_ShouldDrawThePagesWithThoseLayers_WhenSomeAreHiddenOrShown", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  const changes = await viewer.recordEvents("tb-pdf-layers-change");
  await expectBlocks(viewer, ["red", "blue", "yellow", "magenta"]);

  await setLayers(viewer, ["Ink", "Draft"], false);
  await expectBlocks(viewer, ["none", "blue", "yellow", "none"]);
  await expectBlocks(viewer, ["none", "blue", "yellow", "none"], 2);

  // The document says that its two languages exclude each other.
  await setLayers(viewer, ["Spanish"], true);
  await expectBlocks(viewer, ["none", "green", "yellow", "none"]);
  expect((await getLayers(viewer))[1]!.items.map(({ visible }) => visible)).toEqual([false, true]);

  await viewer.host.evaluate((element: PdfViewerElement) => element.resetLayers());
  await expectBlocks(viewer, ["red", "blue", "yellow", "magenta"]);
  expect(await changes()).toHaveLength(3);
});

test("setLayersVisible_ShouldLeaveTheRestHidden_WhenTheLayerThatReplacedThemIsHidden", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");

  await setLayers(viewer, ["Spanish"], true);
  await setLayers(viewer, ["Spanish"], false);
  await expectBlocks(viewer, ["red", "none", "yellow", "magenta"]);

  await setLayers(viewer, ["Spanish"], true);
  await setLayers(viewer, ["English"], true);
  await setLayers(viewer, ["English"], false);
  await expectBlocks(viewer, ["red", "none", "yellow", "magenta"]);
  expect(await printFirstPage(viewer)).toEqual(["red", "none", "none", "magenta"]);
});

test("setLayersVisible_ShouldKeepBothChanges_WhenTheyAreAskedForAtOnce", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");

  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const layers = await element.getLayers();
    await Promise.all([element.setLayersVisible([layers[0]!.id!], false),
      element.setLayersVisible([layers.at(-1)!.items[0]!.id!], false)]);
  });

  await expectBlocks(viewer, ["none", "blue", "yellow", "none"]);
});

test("layers_ShouldReportNoChange_WhenTheyAlreadyShowAsAskedFor", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  const changes = await viewer.recordEvents("tb-pdf-layers-change");
  await viewer.host.evaluate((element: PdfViewerElement) => element.resetLayers());
  await setLayers(viewer, ["Ink"], false);

  await setLayers(viewer, ["Ink"], false);

  expect(await changes()).toHaveLength(1);
});

test("setLayersVisible_ShouldRejectAndChangeNone_WhenAnIdHasNoLayer", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");

  await expect(viewer.host.evaluate(async (element: PdfViewerElement) =>
    element.setLayersVisible([(await element.getLayers())[0]!.id!, "missing"], false))).rejects.toThrow("missing");

  expect((await getLayers(viewer))[0]!.visible).toBe(true);
});

test("layers_ShouldShowAsTheDocumentHasThem_WhenItIsOpenedAgain", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  await setLayers(viewer, ["Ink"], false);

  await viewer.open("layers");

  await expectBlocks(viewer, ["red", "blue", "yellow", "magenta"]);
});

test("thumbnail_ShouldFollowTheLayersOnlyWhenAskedFor_WhenSomeAreHidden", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  const thumbnails = () => viewer.host.evaluate((element: PdfViewerElement) =>
    Promise.all([element.thumbnail(1, 306), element.thumbnail(1, 306, true)]));
  await thumbnails();

  await setLayers(viewer, ["Ink"], false);

  const [own, asShown] = await thumbnails();
  expect(await blocksIn(viewer, own)).toEqual(["red", "blue", "yellow", "magenta"]);
  expect(await blocksIn(viewer, asShown)).toEqual(["none", "blue", "yellow", "magenta"]);
});

test("print_ShouldLeaveOutWhatTheDocumentDoesAndFollowTheUsersChanges_WhenItHasLayers", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  expect(await printFirstPage(viewer)).toEqual(["red", "blue", "none", "magenta"]);

  await setLayers(viewer, ["Spanish"], true);
  await setLayers(viewer, ["Ink"], false);

  expect(await printFirstPage(viewer)).toEqual(["none", "green", "none", "magenta"]);
});

test("linksAndNotes_ShouldShowOnlyWithTheirLayer_WhenItIsShownOrHidden", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  const english = page.getByRole("link", { name: "Go to page 2" });
  const spanish = page.getByRole("button", { name: "Note" });
  const noLayer = page.getByRole("link", { name: "Link to https://example.com/map" });
  // As an app's own styles for its links and buttons might.
  await page.addStyleTag({ content: "a, button { display: inline-flex; }" });
  await expect(english).toBeVisible();
  await expect(viewer.pageElement(1).locator(".tb-pdf-note")).toBeHidden();

  await setLayers(viewer, ["Spanish"], true);

  await expect(spanish).toBeVisible();
  await expect(english).toBeHidden();
  await expect(noLayer).toBeVisible();

  await viewer.host.evaluate((element: PdfViewerElement) => element.resetLayers());

  await expect(english).toBeVisible();
  await expect(spanish).toBeHidden();
});

test("focus_ShouldMoveToThePage_WhenItsLinkHidesWithItsLayer", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  await page.getByRole("link", { name: "Go to page 2" }).focus();

  await setLayers(viewer, ["English"], false);

  await expect(viewer.pageElement(1)).toBeFocused();
});

test("linksAndNotes_ShouldFollowTheirLayers_WhenTheyAreResetWhileTheViewerIsHidden", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: "fit-width" }, "layers");
  const display = (value: string) => viewer.host.evaluate((element, set) => { element.style.display = set; }, value);
  await setLayers(viewer, ["Spanish"], true);
  await expect(page.getByRole("button", { name: "Note" })).toBeVisible();
  await display("none");
  await expect(viewer.pageElement(1)).toHaveAttribute("data-page-state", "pending");

  // It resolves only once the page is drawn again, so this doesn't wait for it.
  await viewer.host.evaluate((element: PdfViewerElement) => { void element.resetLayers(); });
  await display("");

  await expect(page.getByRole("link", { name: "Go to page 2" })).toBeVisible();
  await expect(viewer.pageElement(1).locator(".tb-pdf-note")).toBeHidden();
});

test("notes_ShouldGoBackUnderTheRegions_WhenAnOpenOneHidesWithItsLayer", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "layers");
  const notes = viewer.pageElement(1).locator(".tb-pdf-notes");
  await setLayers(viewer, ["Spanish"], true);
  await page.getByRole("button", { name: "Note" }).click();
  await expect(notes).toHaveCSS("z-index", "2");

  await setLayers(viewer, ["Spanish"], false);

  await expect(notes).toHaveCSS("z-index", "1");
});
