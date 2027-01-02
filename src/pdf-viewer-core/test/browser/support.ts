import type { Locator, Page } from "@playwright/test";
import { expect } from "@playwright/test";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import type { ViewerBridge } from "../../src/blazor-bridge.js";
import type { TbPdfEventMap } from "../../src/events.js";
import type { ChangeOrigin, NewPageRegion, RegionUpdate, PageRegion } from "../../src/region-store.js";
import type { Rect } from "../../src/geometry.js";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import type { ViewerOptions, ZoomSetting } from "../../src/viewer-options.js";

export const fixturesDirectory =
  join(dirname(fileURLToPath(import.meta.url)), "..", "..", "..", "..", "tests", "PdfViewerFixtures");

export const manifest =
  JSON.parse(readFileSync(join(fixturesDirectory, "manifest.json"), "utf8")) as Record<string, Rect[]>;

/** Opens a fixture in a new viewer with the given options applied first. */
export async function openViewer(page: Page, options: ViewerOptions, fixture = "letter"): Promise<Viewer> {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement, value) => element.configure(value), options);
  await viewer.open(fixture);
  return viewer;
}

export function fixtureUrl(name: string): string {
  return `/tests/PdfViewerFixtures/${name}.pdf`;
}

/** Serves the letter fixture with a second page that can't be loaded. pdf.js stops counting there, at two pages. */
export async function serveDamagedLetter(page: Page): Promise<void> {
  // The same length, so the document's table of offsets stays right: page 2 is now a page's content, not a page.
  const letter = readFileSync(join(fixturesDirectory, "letter.pdf"), "latin1");
  const broken = letter.replace(/(\/Kids \[\d+ 0 R )\d( 0 R)/, `$1${/\/Contents (\d) /.exec(letter)![1]}$2`);
  expect(broken).toHaveLength(letter.length);
  expect(broken).not.toBe(letter);
  await page.route("**/letter.pdf", (route) =>
    route.fulfill({ body: Buffer.from(broken, "latin1"), contentType: "application/pdf" }));
}

export type BridgeWindow = Window & { dotNetCalls: unknown[][]; bridge: ViewerBridge };

/** Attaches a bridge that records its calls to .NET, and a button over the page that asks it for full screen. */
export async function attachWithButton(viewer: Viewer): Promise<void> {
  await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const { attach } = await import("/dist/tb-pdf-viewer.js" as string) as typeof import("../../src/index.js");
    const shared = window as unknown as BridgeWindow;
    shared.dotNetCalls = [];
    shared.bridge = attach(element, {
      invokeMethodAsync: (...call: unknown[]) => { shared.dotNetCalls.push(call); return Promise.resolve(); },
    }, {}, { regions: false, selection: false, drawn: false, deleteRequested: false, wheelZoom: false, password: false });
    const button = document.createElement("button");
    button.textContent = "Fill";
    button.style.cssText = "position: fixed; inset: 0 auto auto 0; z-index: 1000";
    button.onclick = () => shared.bridge.setFullScreen(true);
    document.body.append(button);
  });
}

/** What a bridge from `attachWithButton` has told .NET about full screen. */
export const fullScreenCalls = (viewer: Viewer) => viewer.page.evaluate(() =>
  (window as unknown as BridgeWindow).dotNetCalls.filter(([name]) => String(name).includes("FullScreen")));

/** Drives the viewer through its public element API and test contract only. */
export class Viewer {
  readonly host: Locator;

  constructor(readonly page: Page) {
    this.host = page.locator("tb-pdf-viewer");
  }

  async goto(): Promise<void> {
    await this.page.goto("/test/browser/harness.html");
    await this.page.waitForFunction(() => (window as unknown as { viewerReady?: boolean }).viewerReady === true);
  }

  /** Fails the test if pdf.js could not use its worker, which it reports only as a console warning. */
  failOnFakeWorker(): void {
    this.page.on("console", (message) => {
      if (message.text().includes("fake worker")) {
        throw new Error(`pdf.js fell back to a fake worker: ${message.text()}`);
      }
    });
  }

  async open(fixture: string, initialPage = 1): Promise<void> {
    await this.host.evaluate((element: PdfViewerElement, [url, page]) => {
      void element.open({ kind: "url", url: url as string }, page as number);
    }, [fixtureUrl(fixture), initialPage] as const);
    await expect(this.host).toHaveAttribute("data-document-state", "ready");
    await this.waitForPage(initialPage);
  }

  pageElement(pageNumber = 1): Locator {
    return this.page.locator(`.tb-pdf-page[data-page-number="${pageNumber}"]`);
  }

  region(id: string): Locator {
    return this.page.locator(`[data-region-id="${id}"]`);
  }

  handle(name: string): Locator {
    return this.page.locator(`[data-handle="${name}"]`);
  }

  /** The drawn regions that are still drafts, on the displayed page. */
  get drafts(): Locator {
    return this.page.locator("[data-draft-id]");
  }

  /** Makes every drawn region stay a draft, as a listener that decides its fate later does. */
  async keepDrawnRegionsAsDrafts(): Promise<void> {
    await this.host.evaluate((element) =>
      element.addEventListener("tb-pdf-region-drawn", (event) => event.preventDefault()));
  }

  /**
   * Draws a rectangle with the real mouse and returns the id of the draft it leaves. Something must already keep
   * drawn regions as drafts.
   */
  async drawDraft(): Promise<string> {
    await this.setTool("draw-rect");
    await this.drag(await this.pagePoint(0.2, 0.2), await this.pagePoint(0.4, 0.3));
    return (await this.drafts.getAttribute("data-draft-id"))!;
  }

  async waitForPage(pageNumber = 1): Promise<void> {
    const page = this.pageElement(pageNumber);
    await expect(page).toHaveAttribute("data-page-state", "rendered");
    await expect(page).toHaveAttribute("data-text-state", "ready");
  }

  async goToPage(pageNumber: number): Promise<void> {
    await this.host.evaluate((element: PdfViewerElement, value) => element.goToPage(value), pageNumber);
  }

  /** The numbers of the pages the viewer has mounted, once it's idle. */
  async mountedPages(): Promise<number[]> {
    await expect(this.host).not.toHaveAttribute("data-busy");
    return this.host.evaluate((element) => [...element.querySelectorAll<HTMLElement>(".tb-pdf-page")]
      .filter((page) => page.dataset.mounted === "true").map((page) => Number(page.dataset.pageNumber)));
  }

  async setZoom(zoom: ZoomSetting): Promise<void> {
    await this.host.evaluate((element: PdfViewerElement, value) => element.setZoom(value), zoom);
    await this.waitForPage(Number(await this.host.getAttribute("data-current-page")));
  }

  async setRotation(degrees: number): Promise<void> {
    await this.host.evaluate((element: PdfViewerElement, value) => element.setRotation(value), degrees);
    await this.waitForPage(Number(await this.host.getAttribute("data-current-page")));
  }

  async setTool(tool: "select" | "draw-rect" | "none"): Promise<void> {
    await this.host.evaluate((element: PdfViewerElement, value) => element.setTool(value), tool);
  }

  async addRegion(region: NewPageRegion): Promise<void> {
    await this.host.evaluate((element: PdfViewerElement, value) => void element.addRegion(value), region);
  }

  async getRegion(id: string): Promise<PageRegion | undefined> {
    return this.host.evaluate((element: PdfViewerElement, value) => element.getRegion(value), id);
  }

  async getRegions(): Promise<PageRegion[]> {
    return this.host.evaluate((element: PdfViewerElement) => element.getRegions());
  }

  /** Records viewer events so a test can assert on them later. */
  async recordEvents<Type extends keyof TbPdfEventMap>(type: Type): Promise<() => Promise<TbPdfEventMap[Type][]>> {
    const key = `events_${type.replaceAll("-", "_")}`;
    await this.page.evaluate(([name, property]) => {
      const store = window as unknown as Record<string, unknown[]>;
      store[property!] = [];
      const host = document.querySelector("tb-pdf-viewer")!;
      host.addEventListener(name!, (event) => store[property!]!.push((event as CustomEvent).detail));
    }, [type, key]);
    return () => this.page.evaluate((property) => (window as unknown as Record<string, unknown[]>)[property]!, key) as
      Promise<TbPdfEventMap[Type][]>;
  }

  /** Records each region the viewer reports as added, with the origin of the change that added it. */
  async recordAdded(): Promise<() => Promise<{ origin: ChangeOrigin; region: PageRegion }[]>> {
    const changes = await this.recordEvents("tb-pdf-regions-changed");
    return async () => (await changes()).flatMap(({ origin, added }) => added.map((region) => ({ origin, region })));
  }

  /** Records each update the viewer reports, with the origin of its change. */
  async recordUpdated(): Promise<() => Promise<(RegionUpdate & { origin: ChangeOrigin })[]>> {
    const changes = await this.recordEvents("tb-pdf-regions-changed");
    return async () => (await changes())
      .flatMap(({ origin, updated }) => updated.map((update) => ({ origin, ...update })));
  }

  /** Records each region the viewer reports as removed, with the origin of the change that removed it. */
  async recordRemoved(): Promise<() => Promise<{ origin: ChangeOrigin; region: PageRegion }[]>> {
    const changes = await this.recordEvents("tb-pdf-regions-changed");
    return async () => (await changes())
      .flatMap(({ origin, removed }) => removed.map((region) => ({ origin, region })));
  }

  /** The screen position of a point given as a fraction of the displayed page. */
  async pagePoint(fractionX: number, fractionY: number, pageNumber = 1): Promise<{ x: number; y: number }> {
    const box = (await this.pageElement(pageNumber).boundingBox())!;
    return { x: box.x + box.width * fractionX, y: box.y + box.height * fractionY };
  }

  async drag(from: { x: number; y: number }, to: { x: number; y: number }, steps = 5): Promise<void> {
    await this.page.mouse.move(from.x, from.y);
    await this.page.mouse.down();
    await this.page.mouse.move(to.x, to.y, { steps });
    await this.page.mouse.up();
  }

  async center(locator: Locator): Promise<{ x: number; y: number }> {
    const box = (await locator.boundingBox())!;
    return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
  }

  /**
   * Finds the rendered red ink's bounds in CSS pixels, relative to the page element, by reading canvas pixels. This
   * is independent of the region layer, so comparing the two tests the coordinate transforms against real rendering.
   */
  async inkBounds(pageNumber = 1): Promise<Rect> {
    return this.pageElement(pageNumber).evaluate((page) => {
      const canvas = page.querySelector("canvas")!;
      const { data, width, height } = canvas.getContext("2d")!.getImageData(0, 0, canvas.width, canvas.height);
      let left = width;
      let top = height;
      let right = -1;
      let bottom = -1;
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          const offset = (y * width + x) * 4;
          if (data[offset]! > 200 && data[offset + 1]! < 60 && data[offset + 2]! < 60) {
            left = Math.min(left, x);
            right = Math.max(right, x);
            top = Math.min(top, y);
            bottom = Math.max(bottom, y);
          }
        }
      }
      const bounds = canvas.getBoundingClientRect();
      const scaleX = bounds.width / width;
      const scaleY = bounds.height / height;
      const inkWidth = (right - left + 1) * scaleX;
      const inkHeight = (bottom - top + 1) * scaleY;
      return { x: left * scaleX, y: top * scaleY, width: inkWidth, height: inkHeight };
    });
  }

  /** An element's bounds in CSS pixels, relative to the page element. */
  async boundsOnPage(locator: Locator, pageNumber = 1): Promise<Rect> {
    const page = (await this.pageElement(pageNumber).boundingBox())!;
    const box = (await locator.boundingBox())!;
    return { x: box.x - page.x, y: box.y - page.y, width: box.width, height: box.height };
  }
}

export type Color = [red: number, green: number, blue: number];

/** The color of a page's canvas at a point, in CSS pixels of the page. */
export function colorAt(viewer: Viewer, x: number, y: number, pageNumber = 1): Promise<Color> {
  // Found from the page each time, since painting again replaces the canvas.
  return viewer.pageElement(pageNumber).evaluate((element, [left, top]) => {
    const canvas = element.querySelector<HTMLCanvasElement>(".tb-pdf-canvas")!;
    const ratio = canvas.width / canvas.clientWidth;
    const { data } = canvas.getContext("2d")!.getImageData(left! * ratio, top! * ratio, 1, 1);
    return [data[0]!, data[1]!, data[2]!] as Color;
  }, [x, y]);
}

/** Compares each edge, since anti-aliasing at both edges can add up to more than the tolerance on a size. */
export function expectRectsClose(actual: Rect, expected: Rect, tolerance: number): void {
  const edges = ({ x, y, width, height }: Rect) => ({ left: x, top: y, right: x + width, bottom: y + height });
  const actualEdges = edges(actual);
  const expectedEdges = edges(expected);
  for (const edge of ["left", "top", "right", "bottom"] as const) {
    const message = `${edge}: ${actualEdges[edge]} vs ${expectedEdges[edge]}`;
    expect(Math.abs(actualEdges[edge] - expectedEdges[edge]), message).toBeLessThanOrEqual(tolerance);
  }
}

export function parseRect(value: string | null): Rect {
  const [x, y, width, height] = (value ?? "").split(",").map(Number) as [number, number, number, number];
  return { x, y, width, height };
}
