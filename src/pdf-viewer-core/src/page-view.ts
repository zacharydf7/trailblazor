import { canvasBytes, canvasSize, fitsOneCanvas, maximumCanvasPixels } from "./canvas-budget.js";
import type { ViewerLabels } from "./labels.js";
import { formatLabel } from "./labels.js";
import { hidePageFailure, labelPageFailure, showPageFailure } from "./page-failure.js";
import type { EnginePage, LayerChanges, PageLink, PageNote, RenderHandle, StructureNode, TextRender }
  from "./engine.js";
import { RenderCanceled } from "./engine.js";
import type { PageGeometry, Rect, Rotation, Size } from "./geometry.js";
import { displaySize, pageRectToPercent } from "./geometry.js";
import type { RegionStore } from "./region-store.js";
import { RegionView } from "./region-view.js";
import { windowOf } from "./windows.js";
import type { PageColors } from "./page-colors.js";
import { samePageColors } from "./page-colors.js";
import type { PageMatch } from "./search.js";
import type { ToolPresentation } from "./tool.js";

const maximumPixels = maximumCanvasPixels();
/** Counts notes so each one's text gets a unique id for the note's `aria-describedby`. */
let noteCount = 0;
/** Counts pages, so each one's text runs get ids no other page's share. */
let pageViewCount = 0;

/**
 * The roles of the tags assistive technology knows, as pdf.js's own viewer gives them. Other tags, such as Document,
 * Sect or Span, only group what they hold.
 */
const tagRoles: Record<string, string> = {
  P: "paragraph", H: "heading", H1: "heading", H2: "heading", H3: "heading", H4: "heading", H5: "heading",
  H6: "heading", L: "list", LI: "listitem", Table: "table", THead: "rowgroup", TBody: "rowgroup", TFoot: "rowgroup",
  TR: "row", TH: "columnheader", TD: "cell", Caption: "caption", Figure: "figure", BlockQuote: "blockquote",
  Note: "note", Code: "code",
};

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
  /** The pixel ratio of the window the page shows in, which its canvas is drawn at. */
  pixelRatio: number;
  /** The colors the page is drawn in, or undefined for the document's own. */
  colors?: PageColors | undefined;
  /** The layers the user showed or hid. Each change makes another map. */
  layers?: LayerChanges | undefined;
}

export interface PageViewListener {
  onRendered(scale: number): void;
  onRenderError(error: unknown): void;
  /** The page couldn't be painted, and says so because it has nothing else to show. */
  onBlank(): void;
  /** The user asked for the page to be painted again after that. */
  onRetry(): void;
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
  /** A canvas painted ahead, which the next painting shows instead of rendering if it's for the same display. */
  #offered: { canvas: HTMLCanvasElement; display: PageDisplay } | undefined;
  /** The render whose canvas will be shown. A render that finds another here has been replaced or canceled. */
  #canvasRender: { handle: RenderHandle; canvas: HTMLCanvasElement } | undefined;
  /**
   * A sharper canvas over part of the page, for a page whose own canvas can't be sharp, and that part in CSS pixels of
   * the page as painted.
   */
  #detail: Detail | undefined;
  /** The render whose canvas will be the detail, like #canvasRender. */
  #detailRender: Detail & { handle: RenderHandle } | undefined;
  #textRender: TextRender | undefined;
  /** Settles once the text being laid out is on the page with its highlights, or has failed or been canceled. */
  #textSettled: Promise<void> | undefined;
  #textReady = false;
  #pageState: PageState | undefined;
  #textState: TextState | undefined;
  /** The search matches on this page, which are highlighted once its text is ready. */
  #matches: readonly PageMatch[] = [];
  /** The text layer's elements that hold highlights. */
  readonly #highlighted = new Set<HTMLElement>();
  /** The page's links, once read, each with where it goes and its rectangle in page units. */
  readonly #links: { element: HTMLAnchorElement; link: PageLink }[] = [];
  /** The page's notes, once read, each with its text and its rectangle in page units. */
  readonly #notes: { element: HTMLButtonElement; note: PageNote }[] = [];
  /** Starts the ids of this page's text runs, which a tagged document's structure points to. */
  readonly #runIdPrefix = `tb-pdf-run-${++pageViewCount}-`;
  /** Removes the notes' Escape listener from its window when the page is disposed or moves to another window. */
  #notesListener: AbortController | undefined;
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
    void this.#showNotes();
  }

  /** Names the page's regions, links and notes again, with new wording. */
  set labels(labels: ViewerLabels) {
    this.#labels = labels;
    labelPageFailure(this.element, labels);
    this.regions.labels = labels;
    for (const { element, link } of this.#links) {
      this.#nameLink(element, link);
    }
    for (const { element, note } of this.#notes) {
      this.#nameNote(element, note);
    }
  }

  /** Whether the page is rendering, drawing its detail canvas or extracting its text. */
  get busy(): boolean {
    return this.#pageState === "rendering" || this.#textState === "pending" || this.#detailRender !== undefined;
  }

  /** Whether the canvas shows the page as it's displayed now. */
  get painted(): boolean {
    return this.#display !== undefined && this.#display === this.#paintedDisplay;
  }

  /** Whether painting the page as it's shown has failed, which holds until it's shown another way or tried again. */
  get failed(): boolean {
    return this.#pageState === "error";
  }

  /** The bytes held by the canvases on show, offered and being painted. */
  get canvasBytes(): number {
    return [this.#canvas, this.#offered?.canvas, this.#canvasRender?.canvas, this.#detail?.canvas,
      this.#detailRender?.canvas]
      .reduce((total, canvas) => total + (canvas === undefined ? 0 : canvasBytes(canvas)), 0);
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
    if (this.#display !== undefined && sameDisplay(this.#display, display)) {
      return;
    }
    this.#cancelCanvasRender();
    this.#clearDetail();
    const layersChanged = this.#display === undefined || this.#display.layers !== display.layers;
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
    this.#placeNotes();
    if (layersChanged) {
      void this.#followLayers();
    }
    if (this.#textReady) {
      this.#textRender!.update(scale, viewRotation);
    }
    this.#setPageState("rendering");
  }

  /** Gives the page a canvas painted ahead for a display, which its next painting shows if it's for that display. */
  offer(canvas: HTMLCanvasElement, display: PageDisplay): void {
    releaseCanvas(this.#offered?.canvas);
    this.#offered = { canvas, display };
    this.#listener.onCanvasesChanged();
  }

  /**
   * Paints the canvas for the display shown, or shows the canvas offered for it, and starts laying out the text if it
   * isn't ready. Resolves when this painting finishes or fails, or when it's canceled or replaced.
   */
  async paint(): Promise<void> {
    const display = this.#display;
    if (display === undefined) {
      return;
    }
    this.#cancelCanvasRender();
    const { scale, viewRotation } = display;
    const offered = this.#offered;
    this.#offered = undefined;
    if (offered !== undefined && sameDisplay(offered.display, display)) {
      // Shown a step later, as a render's canvas is, so a page turn reports the new page before it's painted.
      await Promise.resolve();
      if (this.#display !== display || this.#disposed) {
        releaseCanvas(offered.canvas);
        return;
      }
      this.#showCanvas(offered.canvas, display);
      if (!this.#textReady) {
        this.#renderText(scale, viewRotation);
      }
      return;
    }
    releaseCanvas(offered?.canvas);
    const { canvas, handle } = renderPageCanvas(this.page, this.element.ownerDocument, display);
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
      this.#showCanvas(canvas, display);
    }
  }

  #showCanvas(canvas: HTMLCanvasElement, display: PageDisplay): void {
    releaseCanvas(this.#canvas);
    this.#canvas = canvas;
    this.element.prepend(canvas);
    this.#paintedDisplay = display;
    this.element.dataset.renderScale = String(display.scale);
    this.#setPageState("rendered");
    this.#listener.onCanvasesChanged();
    this.#listener.onRendered(display.scale);
  }

  /**
   * Draws the part of the page in view, given in CSS pixels of the page, at the screen's pixel ratio when the page's
   * canvas couldn't be that sharp because of the canvas size limit. A margin around it is drawn too, and the part is
   * drawn again once the view moves past it. Passing undefined, for a page out of view, removes the detail.
   */
  async showDetail(visible: Rect | undefined): Promise<void> {
    const display = this.#paintedDisplay;
    if (visible === undefined || display === undefined || this.#canvas === undefined || display !== this.#display) {
      this.#clearDetail();
      return;
    }
    const size = this.page.cssSize(display.scale, display.viewRotation);
    if (fitsOneCanvas(size, windowOf(this.element).devicePixelRatio || 1, maximumPixels)) {
      this.#clearDetail();
      return;
    }
    const covering = this.#detailRender ?? this.#detail;
    if (covering !== undefined && contains(covering.area, visible)) {
      return;
    }
    this.#cancelDetailRender();
    const detail = this.element.ownerDocument.createElement("canvas");
    detail.className = "tb-pdf-detail";
    detail.setAttribute("role", "presentation");
    // The page's size as displayed, which may be fractional, as the part in view is.
    const area = around(visible, Math.ceil(size.width), Math.ceil(size.height));
    const handle = this.page.renderArea(detail, display.scale, display.viewRotation, area,
      { maximumPixels, hideFormFields: display.hideFormFields, colors: display.colors, layers: display.layers });
    const render = this.#detailRender = { canvas: detail, area, handle };
    this.#listener.onCanvasesChanged();
    this.#listener.onBusyChanged();
    try {
      await handle.done;
    } catch (error) {
      if (!(error instanceof RenderCanceled) && render === this.#detailRender) {
        this.#cancelDetailRender();
        this.#listener.onRenderError(error);
      }
      return;
    }
    if (render === this.#detailRender) {
      this.#detailRender = undefined;
      releaseCanvas(this.#detail?.canvas);
      Object.assign(detail.style, { left: `${area.x}px`, top: `${area.y}px`, width: `${area.width}px`,
        height: `${area.height}px` });
      this.#canvas!.after(detail);
      this.#detail = { canvas: detail, area };
      this.#listener.onCanvasesChanged();
      this.#listener.onBusyChanged();
    }
  }

  /** Resolves once the text layer is ready, or once laying it out has failed or been canceled. */
  async whenTextSettled(): Promise<void> {
    // Painting again before the text is ready lays it out again, so this waits until no newer layout has started.
    let settled: Promise<void> | undefined;
    do {
      settled = this.#textSettled;
      await settled?.catch(() => {});
    } while (settled !== this.#textSettled);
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

  /** Marks a page that failed to paint as due for painting again. */
  tryAgain(): void {
    this.#setPageState("rendering");
  }

  /**
   * Marks the page as failed to paint, dropping any canvas being painted, and reports the error. A page with nothing
   * painted yet says so, as it would otherwise look like a blank one.
   */
  failPaint(error: unknown): void {
    this.#cancelCanvasRender();
    this.#setPageState("error");
    if (this.#canvas === undefined) {
      showPageFailure(this.element, this.#labels, () => this.#listener.onRetry());
      this.#listener.onBlank();
    }
    this.#listener.onRenderError(error);
  }

  /** Empties the page's element, leaving it as a placeholder of the same size, and lets go of the page. */
  dispose(): void {
    this.#disposed = true;
    this.#notesListener?.abort();
    this.#cancelCanvasRender();
    this.#clearDetail();
    releaseCanvas(this.#canvas);
    this.#canvas = undefined;
    releaseCanvas(this.#offered?.canvas);
    this.#offered = undefined;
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
    await this.#followLayers();
    if (this.#disposed) {
      return;
    }
    // Before the notes, which may have been read first.
    (this.element.querySelector(".tb-pdf-notes") ?? this.regions.element).before(layer);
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
    for (const { element, link } of this.#links) {
      this.#placeOnPage(element, link.rect);
    }
  }

  /**
   * Lays the page's notes over it as buttons, with the links, each showing its text while it's hovered or focused, or
   * once it's pressed, until it's pressed again or Escape hides it. Screen readers read the text as the note's
   * description. A page whose notes can't be read has none.
   */
  async #showNotes(): Promise<void> {
    let notes: PageNote[];
    try {
      notes = await this.page.notes();
    } catch (error) {
      if (!this.#disposed) {
        this.#listener.onRenderError(error);
      }
      return;
    }
    if (this.#disposed || notes.length === 0) {
      return;
    }
    const layer = document.createElement("div");
    layer.className = "tb-pdf-notes";
    for (const note of notes) {
      const element = document.createElement("button");
      element.type = "button";
      element.className = "tb-pdf-note";
      element.toggleAttribute("data-icon", note.icon);
      const text = document.createElement("span");
      text.className = "tb-pdf-note__text";
      text.id = `tb-pdf-note-${++noteCount}`;
      text.textContent = note.text;
      element.setAttribute("aria-describedby", text.id);
      element.append(text);
      element.addEventListener("click", () => {
        element.toggleAttribute("data-open");
        delete element.dataset.dismissed;
      });
      // Escape hides the text until the pointer and focus have both left the note.
      const showAgain = () => {
        if (!element.matches(":hover, :focus")) {
          delete element.dataset.dismissed;
        }
      };
      element.addEventListener("pointerleave", showAgain);
      element.addEventListener("blur", showAgain);
      this.#nameNote(element, note);
      this.#notes.push({ element, note });
      layer.append(element);
    }
    this.#placeNotes();
    await this.#followLayers();
    if (this.#disposed) {
      return;
    }
    this.regions.element.before(layer);
    this.#listenForNoteKeys();
  }

  /** Shows or hides each link and note that has a layer to match it. Focus on one that hides moves to the page. */
  async #followLayers(): Promise<void> {
    const layered = [...this.#links.map(({ element, link }) => ({ element, layer: link.layer })),
      ...this.#notes.map(({ element, note }) => ({ element, layer: note.layer }))]
      .filter(({ layer }) => layer !== undefined);
    if (layered.length === 0) {
      return;
    }
    const layers = this.#display?.layers;
    const shows = await this.page.layerFilter(layers);
    if (this.#disposed || this.#display?.layers !== layers) {
      return;
    }
    for (const { element, layer } of layered) {
      const focused = element === element.ownerDocument.activeElement;
      element.hidden = !shows(layer);
      if (focused && element.hidden) {
        this.element.tabIndex = -1;
        this.element.focus({ preventScroll: true });
      }
    }
  }

  /** Moves the notes' Escape listener to the window the page shows in now, after the viewer moved there. */
  followWindow(): void {
    if (this.#notesListener !== undefined) {
      this.#listenForNoteKeys();
    }
  }

  /**
   * Escape hides the text of the notes the pointer or focus is on, wherever focus is, since the pointer may be what
   * shows it. A note pressed open and then left stays open. A key pressed on a note whose text shows is used up, so a
   * dialog around the viewer stays open.
   */
  #listenForNoteKeys(): void {
    this.#notesListener?.abort();
    this.#notesListener = new AbortController();
    windowOf(this.element).addEventListener("keydown", (event) => {
      if (event.key !== "Escape") {
        return;
      }
      const current = this.#notes.filter(({ element }) => element.dataset.dismissed === undefined
        && element.matches(":hover, :focus-visible, :focus[data-open]"));
      for (const { element } of current) {
        delete element.dataset.open;
        element.dataset.dismissed = "";
      }
      if (current.some(({ element }) => element === event.target)) {
        event.preventDefault();
      }
    }, { signal: this.#notesListener.signal, capture: true });
  }

  #nameNote(element: HTMLButtonElement, note: PageNote): void {
    element.setAttribute("aria-label", note.author === "" ? this.#labels.note
      : formatLabel(this.#labels.noteBy, note.author));
  }

  /** Positions the notes as the links, with each one's text opening toward the middle of the page. */
  #placeNotes(): void {
    for (const { element, note } of this.#notes) {
      const percent = this.#placeOnPage(element, note.rect);
      if (percent !== undefined) {
        element.toggleAttribute("data-text-left", percent.x + percent.width / 2 > 50);
        element.toggleAttribute("data-text-above", percent.y + percent.height / 2 > 50);
      }
    }
  }

  /** Places an element over a rectangle of the page, in percent of it, and returns where. */
  #placeOnPage(element: HTMLElement, rect: Rect): Rect | undefined {
    if (this.#display === undefined) {
      return undefined;
    }
    const percent = pageRectToPercent(this.page.geometry(this.#display.viewRotation), rect);
    element.style.left = `${percent.x}%`;
    element.style.top = `${percent.y}%`;
    element.style.width = `${percent.width}%`;
    element.style.height = `${percent.height}%`;
    return percent;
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
    this.#textSettled = render.done.then(async () => {
      const reading = this.#structureOf(container);
      let structure: HTMLElement | undefined;
      try {
        structure = await this.page.loading(reading);
      } catch (error) {
        // The text shows without its tags rather than not at all, and gets them once they load.
        reading.then((late) => late !== undefined && container.after(late), () => {});
        if (render === this.#textRender) {
          this.#listener.onRenderError(error);
        }
      }
      if (render === this.#textRender) {
        this.regions.element.before(container);
        if (structure !== undefined) {
          container.after(structure);
        }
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
   * Builds the element that gives a tagged document's headings, lists, tables and figures to assistive technology, or
   * returns undefined for a page of a document without tags, whose text reads in the order the page draws it. Each
   * part becomes an element with the tag's role that owns the part's text-layer runs through aria-owns, so the runs
   * keep their place on the page.
   */
  async #structureOf(textLayer: HTMLElement): Promise<HTMLElement | undefined> {
    // pdf.js names the runs after the document's objects, whose numbers another viewer's document can share.
    for (const run of textLayer.querySelectorAll(".markedContent[id]")) {
      run.id = this.#runIdPrefix + run.id;
    }
    let tree: StructureNode | null;
    try {
      tree = await this.page.structure();
    } catch (error) {
      if (!this.#disposed) {
        this.#listener.onRenderError(error);
      }
      return undefined;
    }
    if (this.#disposed || tree === null) {
      return undefined;
    }
    const runIds = new Set([...textLayer.querySelectorAll(".markedContent[id]")].map(({ id }) => id));
    const root = structureElement(tree, {
      idOf: (id) => runIds.has(this.#runIdPrefix + id) ? this.#runIdPrefix + id : undefined,
      hide(ids) {
        for (const id of ids) {
          textLayer.querySelector(`#${CSS.escape(id)}`)!.setAttribute("aria-hidden", "true");
        }
      },
    }, textLayer.ownerDocument);
    root.classList.add("tb-pdf-structure");
    return root;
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
    hidePageFailure(this.element);
    this.#pageState = state;
    this.element.dataset.pageState = state;
    this.#listener.onBusyChanged();
  }

  #setTextState(state: TextState): void {
    this.#textState = state;
    this.element.dataset.textState = state;
    this.#listener.onBusyChanged();
  }

  #cancelDetailRender(): void {
    const render = this.#detailRender;
    if (render !== undefined) {
      this.#detailRender = undefined;
      render.handle.cancel();
      releaseCanvas(render.canvas);
      this.#listener.onCanvasesChanged();
      this.#listener.onBusyChanged();
    }
  }

  #clearDetail(): void {
    this.#cancelDetailRender();
    if (this.#detail !== undefined) {
      releaseCanvas(this.#detail.canvas);
      this.#detail = undefined;
      this.#listener.onCanvasesChanged();
    }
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

/** The text layer's runs, as the structure finds them: idOf gives a run's id, or undefined for content without one. */
interface Runs {
  idOf(id: string): string | undefined;
  /** Hides the runs from assistive technology, for a part that's read as its alternate text instead. */
  hide(ids: string[]): void;
}

/**
 * The element for a part of the structure, with its role, and the parts it holds as elements of their own. It owns the
 * runs of its text that the text layer has.
 */
function structureElement(node: StructureNode, runs: Runs, owner: Document): HTMLElement {
  const element = owner.createElement("div");
  if (node.lang) {
    element.lang = node.lang;
  }
  // A figure or formula with alternate text is read as that text, in place of the text it holds.
  if (node.alt && (node.role === "Figure" || node.role === "Formula")) {
    element.setAttribute("role", "img");
    element.setAttribute("aria-label", node.alt);
    runs.hide(runsOf(node, runs));
    return element;
  }
  const role = node.role === "TH" && node.scope === "Row" ? "rowheader" : tagRoles[node.role];
  if (role !== undefined) {
    element.setAttribute("role", role);
  }
  const level = /^H([1-6])$/.exec(node.role)?.[1];
  if (level !== undefined) {
    element.setAttribute("aria-level", level);
  }
  if (node.rowSpan !== undefined) {
    element.setAttribute("aria-rowspan", String(node.rowSpan));
  }
  if (node.colSpan !== undefined) {
    element.setAttribute("aria-colspan", String(node.colSpan));
  }
  const owned: string[] = [];
  for (const child of node.children) {
    if ("role" in child) {
      element.append(structureElement(child, runs, owner));
    } else if (child.type === "content") {
      const id = runs.idOf(child.id);
      if (id !== undefined) {
        owned.push(id);
      }
    }
  }
  if (owned.length > 0) {
    element.setAttribute("aria-owns", owned.join(" "));
  }
  return element;
}

/** The ids of all the runs a part of the structure holds, its parts' included. */
function runsOf(node: StructureNode, runs: Runs): string[] {
  return node.children.flatMap((child) => "role" in child ? runsOf(child, runs)
    : child.type === "content" ? [runs.idOf(child.id)].filter((id): id is string => id !== undefined) : []);
}

/** A detail canvas and the part of the page it draws. */
interface Detail {
  canvas: HTMLCanvasElement;
  area: Rect;
}

/** The part of the page a detail draws for what's in view: that, and a quarter of its size more on each side. */
function around(visible: Rect, pageWidth: number, pageHeight: number): Rect {
  const x = Math.max(0, Math.floor(visible.x - visible.width / 4));
  const y = Math.max(0, Math.floor(visible.y - visible.height / 4));
  const right = Math.min(pageWidth, Math.ceil(visible.x + visible.width * 1.25));
  const bottom = Math.min(pageHeight, Math.ceil(visible.y + visible.height * 1.25));
  return { x, y, width: right - x, height: bottom - y };
}

function contains(outer: Rect, inner: Rect): boolean {
  return inner.x >= outer.x && inner.y >= outer.y && inner.x + inner.width <= outer.x + outer.width
    && inner.y + inner.height <= outer.y + outer.height;
}

function sameGeometry(first: PageGeometry, second: PageGeometry): boolean {
  return first.width === second.width && first.height === second.height && first.rotation === second.rotation;
}

/** Whether a canvas painted for one display shows the page as the other displays it. */
export function sameDisplay(first: PageDisplay, second: PageDisplay): boolean {
  return first.scale === second.scale && first.viewRotation === second.viewRotation
    && first.pixelRatio === second.pixelRatio
    && first.hideFormFields === second.hideFormFields && samePageColors(first.colors, second.colors)
    && first.layers === second.layers
    && sameGeometry(first.geometry, second.geometry);
}

/**
 * Starts painting a page's canvas for a display. The canvas is made in the document it will show in, so it's drawn at
 * the pixel ratio of that window.
 */
export function renderPageCanvas(page: EnginePage, ownerDocument: Document, display: PageDisplay)
  : { canvas: HTMLCanvasElement; handle: RenderHandle } {
  const canvas = ownerDocument.createElement("canvas");
  canvas.className = "tb-pdf-canvas";
  canvas.setAttribute("role", "presentation");
  const { scale, viewRotation, hideFormFields, colors, layers } = display;
  return { canvas,
    handle: page.renderCanvas(canvas, scale, viewRotation, { maximumPixels, hideFormFields, colors, layers }) };
}

/** Shrinks a canvas that's no longer needed, since WebKit holds on to its memory until then, even once it's gone. */
export function releaseCanvas(canvas: HTMLCanvasElement | undefined): void {
  if (canvas !== undefined) {
    canvas.remove();
    canvas.width = 0;
    canvas.height = 0;
  }
}
