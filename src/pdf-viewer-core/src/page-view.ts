import { canvasBytes, canvasSize, maximumCanvasPixels } from "./canvas-budget.js";
import type { ViewerLabels } from "./labels.js";
import { formatLabel } from "./labels.js";
import type { EnginePage, PageLink, RenderHandle, TextRender } from "./engine.js";
import { RenderCanceled } from "./engine.js";
import type { PageGeometry, Rotation, Size } from "./geometry.js";
import { displaySize, pageRectToPercent } from "./geometry.js";
import type { RegionStore } from "./region-store.js";
import { RegionView } from "./region-view.js";
import { windowOf } from "./windows.js";
import type { PageMatch } from "./search.js";
import type { ToolPresentation } from "./tool.js";

const maximumPixels = maximumCanvasPixels();

/** The bytes a page's canvas takes when the page is shown at a CSS size in the window `node` shows in. */
export function canvasBytesAt(cssSize: Size, node: Node): number {
  return canvasBytes(canvasSize(cssSize, windowOf(node).devicePixelRatio || 1, maximumPixels));
}

/** The page's render state, as data-page-state shows it. */
type PageState = "pending" | "rendering" | "rendered" | "error";

/** The page's text state, as data-text-state shows it. */
type TextState = "pending" | "ready" | "error";

/** How a page is displayed. */
export interface PageDisplay {
  scale: number;
  /** The rotation added to the page's own. */
  viewRotation: Rotation;
  /** The space the page's regions are measured in. */
  geometry: PageGeometry;
  hideFormFields: boolean;
}

export interface PageViewListener {
  onRendered(scale: number): void;
  onRenderError(error: unknown): void;
  /** The page started or stopped rendering or extracting its text. */
  onBusyChanged(): void;
  /** The user followed a link to another page of the document. */
  onLinkToPage(page: number): void;
  /** The page's canvases changed, and so did the bytes they hold. */
  onCanvasesChanged(): void;
}

/**
 * One mounted page: its canvas, its text and its regions, in the page's element. Its data attributes report render
 * and text state, as the test contract describes. They are written here and never read back.
 */
export class PageView {
  readonly element: HTMLElement;
  readonly regions: RegionView;
  readonly pageNumber: number;
  readonly page: EnginePage;
  readonly #listener: PageViewListener;
  /** How the page is shown now, which its canvas catches up with when it's painted. */
  #display: PageDisplay | undefined;
  /** How the page was shown when its canvas was painted. */
  #paintedDisplay: PageDisplay | undefined;
  #canvas: HTMLCanvasElement | undefined;
  /** The render whose canvas will be shown. A render that finds another here has been replaced or canceled. */
  #canvasRender: { handle: RenderHandle; canvas: HTMLCanvasElement } | undefined;
  #textRender: TextRender | undefined;
  #textReady = false;
  #pageState: PageState | undefined;
  #textState: TextState | undefined;
  /** The search matches on this page, which are highlighted once its text is ready. */
  #matches: readonly PageMatch[] = [];
  /** The text layer's elements that hold highlights. */
  readonly #highlighted = new Set<HTMLElement>();
  /** The page's links, once read, each with where it goes and its rectangle in page units. */
  readonly #links: { element: HTMLAnchorElement; link: PageLink }[] = [];
  #labels: ViewerLabels;
  #disposed = false;

  /**
   * Fills the page's element, which stays in place once the view is disposed. Regions that aren't tied to a page show
   * on it if it's the current page.
   */
  constructor(element: HTMLElement, pageNumber: number, page: EnginePage, geometry: PageGeometry, store: RegionStore,
    presentation: ToolPresentation, current: boolean, labels: ViewerLabels, listener: PageViewListener) {
    this.pageNumber = pageNumber;
    this.page = page;
    this.#listener = listener;
    this.element = element;
    this.#labels = labels;
    element.dataset.mounted = "true";
    this.regions = new RegionView(element, pageNumber, geometry, store, presentation, current, labels);
    void this.#showLinks();
  }

  /** Names the page's regions and links again, with new wording. */
  set labels(labels: ViewerLabels) {
    this.#labels = labels;
    this.regions.labels = labels;
    for (const { element, link } of this.#links) {
      this.#nameLink(element, link);
    }
  }

  /** Whether the page is rendering or extracting its text. */
  get busy(): boolean {
    return this.#pageState === "rendering" || this.#textState === "pending";
  }

  /** Whether the canvas shows the page as it's displayed now. */
  get painted(): boolean {
    return this.#display !== undefined && this.#display === this.#paintedDisplay;
  }

  /** Whether painting the page as it's shown has failed, which holds until it's shown another way. */
  get failed(): boolean {
    return this.#pageState === "error";
  }

  /** The bytes held by the canvas on show and by the one being painted. */
  get canvasBytes(): number {
    return (this.#canvas === undefined ? 0 : canvasBytes(this.#canvas))
      + (this.#canvasRender === undefined ? 0 : canvasBytes(this.#canvasRender.canvas));
  }

  /** The bytes the next painting's canvas will hold. */
  get nextCanvasBytes(): number {
    if (this.#display === undefined) {
      return 0;
    }
    const { scale, viewRotation } = this.#display;
    return canvasBytesAt(this.page.cssSize(scale, viewRotation), this.element);
  }

  /** The bytes its canvases hold, plus the next painting's when one is due and hasn't started. */
  get expectedCanvasBytes(): number {
    return this.canvasBytes
      + (this.painted || this.failed || this.#canvasRender !== undefined ? 0 : this.nextCanvasBytes);
  }

  /** Marks the page as waiting for a size to fit, which cancels any render under way. */
  markPending(): void {
    this.#cancelCanvasRender();
    this.#display = undefined;
    this.#setPageState("pending");
  }

  /**
   * Sizes the page at once, so regions and text follow a zoom or rotation immediately, and cancels any painting of an
   * earlier display. The old canvas stays visible until the next painting finishes, and data-render-scale changes only
   * then, so a test can't mistake a stretched page for a finished render. Does nothing if the display hasn't changed.
   */
  show(display: PageDisplay): void {
    const shown = this.#display;
    if (shown !== undefined && shown.scale === display.scale && shown.viewRotation === display.viewRotation
      && shown.hideFormFields === display.hideFormFields && sameGeometry(shown.geometry, display.geometry)) {
      return;
    }
    this.#cancelCanvasRender();
    this.#display = display;
    const { element, page } = this;
    const { scale, viewRotation, geometry } = display;
    const size = page.cssSize(scale, viewRotation);
    element.style.width = `${size.width}px`;
    element.style.height = `${size.height}px`;
    element.style.setProperty("--total-scale-factor", String(page.totalScale(scale)));
    // How many CSS pixels one unit of the regions' coordinates takes at this zoom, for borders given in page units.
    element.style.setProperty("--tb-pdf-unit", `${size.width / displaySize(geometry).width}px`);
    element.dataset.rotation = String(page.geometry(viewRotation).rotation);
    element.dataset.pageWidth = String(geometry.width);
    element.dataset.pageHeight = String(geometry.height);
    this.regions.geometry = geometry;
    this.#placeLinks();
    if (this.#textReady) {
      this.#textRender!.update(scale, viewRotation);
    }
    this.#setPageState("rendering");
  }

  /**
   * Paints the canvas for the display shown, and starts laying out the text if it isn't ready. Resolves when this
   * painting finishes or fails, or when it's canceled or replaced.
   */
  async paint(): Promise<void> {
    const display = this.#display;
    if (display === undefined) {
      return;
    }
    this.#cancelCanvasRender();
    const { scale, viewRotation, hideFormFields } = display;
    // Made in the page element's document, so it's drawn at the pixel ratio of the window it shows in.
    const canvas = this.element.ownerDocument.createElement("canvas");
    canvas.className = "tb-pdf-canvas";
    canvas.setAttribute("role", "presentation");
    const handle = this.page.renderCanvas(canvas, scale, viewRotation, { maximumPixels, hideFormFields });
    const render = this.#canvasRender = { handle, canvas };
    this.#listener.onCanvasesChanged();
    if (!this.#textReady) {
      this.#renderText(scale, viewRotation);
    }

    try {
      await handle.done;
    } catch (error) {
      if (!(error instanceof RenderCanceled) && render === this.#canvasRender) {
        this.failPaint(error);
      }
      return;
    }
    if (render === this.#canvasRender) {
      this.#canvasRender = undefined;
      releaseCanvas(this.#canvas);
      this.#canvas = canvas;
      this.element.prepend(canvas);
      this.#paintedDisplay = display;
      this.element.dataset.renderScale = String(scale);
      this.#setPageState("rendered");
      this.#listener.onCanvasesChanged();
      this.#listener.onRendered(scale);
    }
  }

  /** Resolves once the text layer is ready, or once laying it out has failed or been canceled. */
  async whenTextSettled(): Promise<void> {
    await this.#textRender?.done.catch(() => {});
  }

  /** Highlights a search's matches on this page, replacing any highlighted before. */
  showMatches(matches: readonly PageMatch[]): void {
    if (matches.length === 0 && this.#matches.length === 0) {
      return;
    }
    this.#matches = matches;
    if (this.#textReady) {
      this.#highlight();
    }
  }

  /** Marks the page as failed to paint, dropping any canvas being painted, and reports the error. */
  failPaint(error: unknown): void {
    this.#cancelCanvasRender();
    this.#setPageState("error");
    this.#listener.onRenderError(error);
  }

  /** Empties the page's element, leaving it as a placeholder of the same size, and lets go of the page. */
  dispose(): void {
    this.#disposed = true;
    this.#cancelCanvasRender();
    releaseCanvas(this.#canvas);
    this.#canvas = undefined;
    this.#textRender?.cancel();
    this.#textRender = undefined;
    const { element } = this;
    element.replaceChildren();
    element.removeAttribute("tabindex");
    element.style.removeProperty("--total-scale-factor");
    element.style.removeProperty("--tb-pdf-unit");
    for (const name of ["pageState", "textState", "renderScale", "rotation", "pageWidth", "pageHeight",
      "regionCount"]) {
      delete element.dataset[name];
    }
    element.dataset.mounted = "false";
    this.page.release();
  }

  /**
   * Lays the page's links over it as real links, above its text and below its regions, so a link is followed with a
   * click or the keyboard and a region drawn over one still wins. A page whose links can't be read has none.
   */
  async #showLinks(): Promise<void> {
    let links: PageLink[];
    try {
      links = await this.page.links();
    } catch (error) {
      if (!this.#disposed) {
        this.#listener.onRenderError(error);
      }
      return;
    }
    if (this.#disposed || links.length === 0) {
      return;
    }
    const layer = document.createElement("div");
    layer.className = "tb-pdf-links";
    for (const link of links) {
      const element = document.createElement("a");
      element.className = "tb-pdf-link";
      if ("url" in link) {
        element.href = link.url;
        element.target = "_blank";
        element.rel = "noopener noreferrer";
        element.dataset.linkUrl = link.url;
      } else {
        element.href = "#";
        element.dataset.linkPage = String(link.page);
        element.addEventListener("click", (event) => {
          event.preventDefault();
          this.#listener.onLinkToPage(link.page);
        });
      }
      this.#nameLink(element, link);
      this.#links.push({ element, link });
      layer.append(element);
    }
    this.#placeLinks();
    this.regions.element.before(layer);
  }

  #nameLink(element: HTMLAnchorElement, link: PageLink): void {
    element.setAttribute("aria-label", "url" in link ? formatLabel(this.#labels.link, link.url)
      : formatLabel(this.#labels.pageLink, link.page));
  }

  /**
   * Positions the links in percent of the page, so they follow a zoom without being moved. They're placed in the page's
   * own units and rotation, whatever coordinates regions use.
   */
  #placeLinks(): void {
    if (this.#display === undefined) {
      return;
    }
    const geometry = this.page.geometry(this.#display.viewRotation);
    for (const { element, link } of this.#links) {
      const percent = pageRectToPercent(geometry, link.rect);
      element.style.left = `${percent.x}%`;
      element.style.top = `${percent.y}%`;
      element.style.width = `${percent.width}%`;
      element.style.height = `${percent.height}%`;
    }
  }

  /**
   * Keeps text off the rendering path, because extraction can take seconds on some documents, and nothing else should
   * wait for it. A finished layer just moves to a new zoom or rotation when the page is shown.
   */
  #renderText(scale: number, viewRotation: Rotation): void {
    this.#textRender?.cancel();
    this.#setTextState("pending");
    const container = document.createElement("div");
    container.className = "textLayer";
    const render = this.page.renderText(container, scale, viewRotation);
    this.#textRender = render;
    render.done.then(() => {
      if (render === this.#textRender) {
        this.regions.element.before(container);
        this.#textReady = true;
        this.#highlight();
        this.#setTextState("ready");
        // The page may have been shown at another zoom while its text was laid out.
        const { scale: shownScale, viewRotation: shownRotation } = this.#display ?? { scale, viewRotation };
        if (shownScale !== scale || shownRotation !== viewRotation) {
          render.update(shownScale, shownRotation);
        }
      }
    }, (error: unknown) => {
      if (render === this.#textRender && !(error instanceof RenderCanceled)) {
        this.#setTextState("error");
        this.#listener.onRenderError(error);
      }
    });
  }

  /**
   * Wraps each part of a match in a mark inside its run's element. The marks are inline, so they move with the text
   * at any zoom or rotation.
   */
  #highlight(): void {
    for (const element of this.#highlighted) {
      // Setting the text it already has puts back a single text node.
      element.textContent = element.textContent;
    }
    this.#highlighted.clear();
    const elements = this.#textRender!.runElements;
    const partsByRun = new Map<number, { start: number; end: number; match: PageMatch }[]>();
    for (const match of this.#matches) {
      for (const { run, start, end } of match.parts) {
        const parts = partsByRun.get(run) ?? [];
        parts.push({ start, end, match });
        partsByRun.set(run, parts);
      }
    }
    for (const [run, parts] of partsByRun) {
      const element = elements[run];
      if (element === undefined) {
        continue;
      }
      const text = element.textContent ?? "";
      const nodes: (Node | string)[] = [];
      let at = 0;
      for (const { start, end, match } of parts.sort((first, second) => first.start - second.start)) {
        // Two matches can end in one ligature, and its characters are highlighted only once.
        if (end <= at) {
          continue;
        }
        nodes.push(text.slice(at, start));
        const mark = document.createElement("mark");
        mark.className = "tb-pdf-match";
        mark.dataset.matchIndex = String(match.index);
        if (match.current) {
          mark.dataset.current = "true";
        }
        mark.textContent = text.slice(Math.max(start, at), end);
        nodes.push(mark);
        at = end;
      }
      nodes.push(text.slice(at));
      element.replaceChildren(...nodes.filter((node) => node !== ""));
      this.#highlighted.add(element);
    }
  }

  #setPageState(state: PageState): void {
    this.#pageState = state;
    this.element.dataset.pageState = state;
    this.#listener.onBusyChanged();
  }

  #setTextState(state: TextState): void {
    this.#textState = state;
    this.element.dataset.textState = state;
    this.#listener.onBusyChanged();
  }

  #cancelCanvasRender(): void {
    const render = this.#canvasRender;
    if (render !== undefined) {
      this.#canvasRender = undefined;
      render.handle.cancel();
      releaseCanvas(render.canvas);
      this.#listener.onCanvasesChanged();
    }
  }
}

function sameGeometry(first: PageGeometry, second: PageGeometry): boolean {
  return first.width === second.width && first.height === second.height && first.rotation === second.rotation;
}

/** Shrinks a canvas that's no longer needed, since WebKit holds on to its memory until then, even once it's gone. */
function releaseCanvas(canvas: HTMLCanvasElement | undefined): void {
  if (canvas !== undefined) {
    canvas.remove();
    canvas.width = 0;
    canvas.height = 0;
  }
}
