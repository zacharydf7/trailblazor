import type { BudgetedPage } from "./canvas-budget.js";
import { maximumCanvasPixels, pagesToEvict } from "./canvas-budget.js";
import { DocumentSession } from "./document-session.js";
import type { CanvasOptions, DocumentAttachment, DocumentLayer, DocumentProperties, DocumentSource, EngineDocument,
  EnginePage, OutlineItem, PasswordProvider } from "./engine.js";
import { DocumentError, openDocument } from "./engine.js";
import type { PageInfo, TbPdfEventMap } from "./events.js";
import { errorMessage } from "./events.js";
import type { PageGeometry, Point, Rect, Rotation, Size } from "./geometry.js";
import { displayRectToPage, displaySize, displayToPage, fitScale, moveRect, normalizeRotation, pageToDisplay }
  from "./geometry.js";
import { InteractionController } from "./interaction-controller.js";
import type { NewPageRegion, RegionBatch, RegionPatch, RegionsChanged, RegionStyle, PageRegion,
  SelectionChanged } from "./region-store.js";
import { checkAppDataKeys, RegionStore } from "./region-store.js";
import type { ViewerLabels } from "./labels.js";
import { defaultLabels, formatLabel } from "./labels.js";
import { createPageElement, namePage, PageColumn } from "./page-column.js";
import { hidePageFailure, labelPageFailure, showPageFailure, showsPageFailure } from "./page-failure.js";
import type { PageColors } from "./page-colors.js";
import { isPaperDark, samePageColors } from "./page-colors.js";
import { printPages } from "./print.js";
import type { PageDisplay } from "./page-view.js";
import { canvasBytesAt, PageView, releaseCanvas } from "./page-view.js";
import type { PageAhead } from "./pages-ahead.js";
import { PagesAhead } from "./pages-ahead.js";
import { createSpread, hasPairs, keepAcross, scrollAcrossTo, shareAcross, spreadOf } from "./spreads.js";
import { RenderQueue } from "./render-queue.js";
import type { SearchMatchText, SearchOptions, SearchResult } from "./search.js";
import { createMatcher, describeResult, DocumentSearch, findInPages, noSearch, textAround } from "./search.js";
import type { DrawDefaults, ToolOptions, ViewerTool } from "./tool.js";
import { commitRect } from "./tool.js";
import { applyRegionStyle } from "./region-view.js";
import type { PageColorsMode, ResolvedOptions, ViewerOptions, ZoomSetting } from "./viewer-options.js";
import { windowOf } from "./windows.js";
import { defaultOptions, mergeOptions, needsRepaint, normalizeZoom } from "./viewer-options.js";

/** How long scrolling has to rest on a page before it's announced, in milliseconds. */
const pageAnnouncementDelay = 250;
/** How long Ctrl+wheel has to rest before a zoom gesture counts as finished, in milliseconds. */
const wheelZoomRest = 300;
/** How fast Ctrl+wheel zooms, as a power of the wheel distance. A wheel notch of 100 changes zoom by about 22%. */
const wheelZoomRate = 0.002;
/** How far the gap between two fingers has to change, in CSS pixels, before they zoom rather than only scroll. */
const pinchSlop = 20;
/** How long scrolling has to rest, in milliseconds, before the pages in view are drawn sharper. */
const detailRest = 150;
const stylesUrl = new URL("./tb-pdf-viewer.css", import.meta.url).href;
let stylesLoaded: Promise<void> | undefined;

function loadStyles(): Promise<void> {
  stylesLoaded ??= new Promise((resolve, reject) => {
    const link = document.createElement("link");
    link.rel = "stylesheet";
    link.href = stylesUrl;
    link.onload = () => resolve();
    link.onerror = () => {
      // Forgetting the failure lets the next document try again.
      link.remove();
      stylesLoaded = undefined;
      reject(new Error(`Could not load ${stylesUrl}.`));
    };
    // On the page, whose styles the library copies to any other window a viewer shows in.
    document.head.append(link);
  });
  return stylesLoaded;
}

/**
 * The viewer, as a framework-independent custom element.
 *
 * Its data attributes and events are the public test contract, and they stay in production builds. Host attributes
 * report document state, and each .tb-pdf-page reports its own render, text and region state, so tests can wait on
 * those rather than on timers.
 */
export class PdfViewerElement extends HTMLElement {
  readonly #store = new RegionStore({
    onChanged: (change) => this.#onRegionsChanged(change),
    onSelectionChanged: (change) => this.#onSelectionChanged(change),
    onDraftAdded: (draft) => this.#onDraftAdded(draft),
    onDraftResolved: (id, committed) => this.#onDraftResolved(id, committed),
  });
  #viewport: HTMLElement | undefined;
  /** Exists once the element is connected, as the viewport does. */
  #controller: InteractionController | undefined;
  #resizeObserver: ResizeObserver | undefined;
  /**
   * The window the resize observer belongs to. An observer from one window hears nothing of an element in another.
   */
  #observedWindow: Window | undefined;
  #session: DocumentSession | undefined;
  /** The mounted pages. The single-page layout mounts only the page or spread it shows. */
  readonly #views = new Map<number, PageView>();
  /** The continuous layout's pages, once the document has opened in it. */
  #column: PageColumn | undefined;
  #labels: ViewerLabels = defaultLabels;
  /** Pages being fetched to mount, each with the bytes its canvas is expected to take and its mounting and painting. */
  readonly #mounting = new Map<number, { bytes: number; done: Promise<void> }>();
  /** In the single-page layout, the pages before and after those shown, fetched and painted ahead. */
  readonly #ahead = new PagesAhead(() => this.#updateCanvasBytes());
  /**
   * The elements of the pages that failed to load since they came near the view, or since the single-page layout turned
   * to them. They're fetched again once they've left the view, once the connection is back, or when the user asks.
   */
  readonly #failedPages = new Map<number, HTMLElement>();
  /** Paints one page at a time, nearest the view first. */
  readonly #paints = new RenderQueue<PageView>();
  /** The page whose size other pages take until their own is known. */
  #fallbackPage = 1;
  /** The frame that will catch up with scrolling. */
  #scrollFrame: number | undefined;
  /**
   * The page that shows the regions not tied to a page: the current page, except while focus is on one of those regions
   * on another page, which keeps them there until focus leaves.
   */
  #unassignedPage = 1;
  /** The timer that announces a page scrolled to, once scrolling has stopped on it. */
  #pageAnnouncement: ReturnType<typeof setTimeout> | undefined;
  #wheelZoomEnd: ReturnType<typeof setTimeout> | undefined;
  /** Waits for scrolling to rest before the pages in view are drawn sharper where their canvases couldn't be. */
  #detailWait: ReturnType<typeof setTimeout> | undefined;
  /**
   * A pinch under way: the page it started on, the point between the fingers as fractions of that page, the zoom when
   * it started, the gap between the fingers that zoom is measured against, and whether it has started zooming.
   */
  #pinch: { element: HTMLElement; fractionX: number; fractionY: number; zoom: number; distance: number;
    zooming: boolean } | undefined;
  /** Stands for the latest open() or close(). An open that finds another here has been replaced. */
  #openAttempt = {};
  /** The latest open(), so commands sent while its document loads can wait for it. close() forgets it. */
  #opening: Promise<void> | undefined;
  /** A page turn asked for while a document loads. The document opens on it instead of its initial page. */
  #requestedPage: number | undefined;
  /** Stands for the latest page turn, in the same way. Zooming or resizing while a page loads doesn't replace it. */
  #navigation: object | undefined;
  #pageNumber = 1;
  #options = defaultOptions;
  #zoom: ZoomSetting = defaultOptions.initialZoom;
  /** The zoom the last tb-pdf-zoom-change reported, so a layout at the same zoom reports nothing. */
  #reportedZoom: string | undefined;
  /** The file name a download of the document takes unless it's given one. */
  #sourceName = "document.pdf";
  /** Asks for a document's password, or undefined to fail a document that needs one. */
  #passwordProvider: PasswordProvider | undefined;
  /** Gives up a password question that's waiting, when its document is replaced or closed. */
  #cancelPassword: (() => void) | undefined;
  /** Each thumbnail drawn for the open document, by page and width. */
  readonly #thumbnails = new Map<string, Promise<string>>();
  /** The print being prepared, which a second print call waits for instead of starting another. */
  #printing: Promise<void> | undefined;
  /** Stops the print being prepared, when its document closes. */
  #printStop: AbortController | undefined;
  /** The zoom being displayed or rendered, as a number: #zoom itself, or the scale a fit mode worked out to. */
  #scale: number | undefined;
  /** Whether the viewer had no size when it was last resized, as in a tab that isn't shown. */
  #hidden = false;
  #rotation: Rotation = 0;
  /** The pixel ratio of the window the viewer shows in, which pages are drawn at. */
  #pixelRatio: number | undefined;
  #tool: ViewerTool = "select";
  #drawDefaults: DrawDefaults = {};
  #readOnly = false;
  #pageColors: PageColorsMode = "original";
  /** The dark colors pages are drawn in now, or undefined while they show the document's own. */
  #colors: PageColors | undefined;
  /** Takes the color scheme around the viewer, and holds an element with the dark pages' colors. */
  #colorProbe: HTMLElement | undefined;
  #regionStyle: Readonly<RegionStyle> | null = null;
  #keyboardScope: Element | null = null;
  /** How many page turns are under way, from fetching or scrolling to the page until it has rendered. */
  #turns = 0;
  /** Where screen readers hear about changes they can't otherwise perceive, such as a region moved with a key. */
  #announcer: HTMLElement | undefined;
  /** The frame that will set a repeated message again, canceled when a newer message arrives first. */
  #pendingAnnouncement: number | undefined;
  /** What removes the document's listener for presses outside the viewer. */
  #outsidePressListener: AbortController | undefined;
  /** What removes the window's listener for the device turning dark or light. */
  #deviceSchemeListener: AbortController | undefined;
  /** What removes the window's listener for a change of its pixel ratio. */
  #pixelRatioListener: AbortController | undefined;
  /** The latest search, once it has found its matches. */
  #search: DocumentSearch | undefined;
  /** Stops the latest search from reading further pages. */
  #searchAbort: AbortController | undefined;
  /** Searches and moves between matches, which run one at a time in the order asked for. */
  #searchQueue: Promise<unknown> = Promise.resolve();
  /** What the latest search resolves to, which is also what any search it replaced resolves to. */
  #latestSearch: Promise<SearchResult> = Promise.resolve(noSearch);
  /** The result the search attributes report. */
  #searchResult: SearchResult | null = null;
  #searchChanges = 0;
  #moved: (() => void) | undefined;
  #recovered: (() => void) | undefined;

  connectedCallback(): void {
    this.#listenForDeviceScheme();
    if (this.#viewport !== undefined) {
      // Coming back after a teardown, which let go of the keyboard scope and stopped listening for outside presses.
      this.#controller!.keyboardScope = this.#keyboardScope;
      this.#listenForOutsidePresses();
      this.#followWindow();
      this.#followPixelRatio();
      this.#updateColors();
      this.#moved?.();
      return;
    }
    this.classList.add("tb-pdf-viewer");
    // The application can name the viewer itself, with aria-label or aria-labelledby.
    if (!this.hasAttribute("role")) {
      this.setAttribute("role", "region");
    }
    if (!this.hasAttribute("aria-label") && !this.hasAttribute("aria-labelledby")) {
      this.setAttribute("aria-label", this.#labels.viewer);
    }
    this.dataset.documentState = "idle";
    this.dataset.tool = this.#tool;
    this.dataset.readonly = String(this.#readOnly);
    this.dataset.regionHitArea = this.#options.regionHitArea;
    this.dataset.wheelZoom = String(this.#options.wheelZoom);
    this.dataset.selectedRegion = "";
    this.dataset.lastChange = "0";
    this.dataset.searchChanges = "0";
    this.dataset.layout = this.#options.layout;
    this.dataset.spread = this.#options.spread;
    this.dataset.canvasBytes = "0";
    this.#viewport = document.createElement("div");
    this.#viewport.className = "tb-pdf-viewport";
    // A tab stop, so keyboard users can scroll through the pages with the arrow keys.
    this.#viewport.tabIndex = 0;
    this.#announcer = document.createElement("div");
    this.#announcer.className = "tb-pdf-announcer";
    this.#announcer.setAttribute("aria-live", "polite");
    this.#colorProbe = document.createElement("div");
    this.#colorProbe.className = "tb-pdf-color-probe";
    this.#colorProbe.append(document.createElement("div"));
    // The stylesheet gives the probe's colors a transition, whose end is the sign of a theme or a color changing.
    this.#colorProbe.addEventListener("transitionend", () => this.#updateColors());
    // No transition runs while the viewer has display: none, but the probe's animation starts once it's shown again.
    this.#colorProbe.addEventListener("animationstart", () => this.#updateColors());
    this.append(this.#viewport, this.#announcer, this.#colorProbe);
    this.dataset.pageColors = "original";
    this.#followWindow();
    this.#followPixelRatio();
    // Not passive, because it has to stop the browser from zooming the whole page.
    this.#viewport.addEventListener("wheel", (event) => this.#onWheel(event), { passive: false });
    // Not passive either, so that a pinch can stop the browser from scrolling or zooming the page.
    for (const type of ["touchstart", "touchmove", "touchend", "touchcancel"] as const) {
      this.#viewport.addEventListener(type, (event) => this.#onTouch(event), { passive: false });
    }
    this.#viewport.addEventListener("scroll", () => this.#onScroll(), { passive: true });
    // Once focus has settled elsewhere, the regions not tied to a page can follow the current page again.
    this.#viewport.addEventListener("focusout", () => setTimeout(() => {
      this.#placeUnassigned(true);
      // The page that held focus may now be one the budget gives up.
      this.#updateMounts();
    }));
    this.#controller = new InteractionController(this.#viewport, this.#store, toolOptions(this.#options), {
      requestDelete: (id) => this.#onDeleteRequested(id),
      announceEdit: (id, rect, resized) => this.#announceEdit(id, rect, resized),
      announcePlacing: () => this.announce(this.#labels.placing),
    });
    this.#controller.keyboardScope = this.#keyboardScope;
    this.#listenForOutsidePresses();
    this.#applyTool();
  }

  /**
   * Applies the options given. Any left out keep their current values. They take effect at once without ending a
   * gesture, except a new layout or spread, which rebuilds the pages, keeping the current page. Pages repaint only for
   * options that change how they're painted or measured. A new initial zoom takes effect at once while no document is
   * open, and otherwise when the next document opens, unless keepZoom is on.
   */
  configure(options: ViewerOptions): void {
    const before = this.#options;
    const after = this.#options = mergeOptions(before, options);
    if (this.#session === undefined && after.initialZoom !== before.initialZoom) {
      this.#zoom = after.initialZoom;
    }
    this.dataset.regionHitArea = after.regionHitArea;
    this.dataset.wheelZoom = String(after.wheelZoom);
    this.dataset.layout = after.layout;
    this.dataset.spread = after.spread;
    if (this.#controller !== undefined) {
      this.#controller.options = toolOptions(after);
    }
    if (after.layout !== before.layout || after.spread !== before.spread) {
      void this.#changeLayout();
    } else if (needsRepaint(before, after)) {
      void this.#relayout();
    } else if (after.canvasBudget !== before.canvasBudget) {
      this.#updateMounts();
      if (this.#views.get(this.#pageNumber)?.painted) {
        this.#prepareNeighbors();
      }
    }
  }

  /** Moving the element in the DOM also disconnects it, so teardown only happens if it stays disconnected. */
  disconnectedCallback(): void {
    queueMicrotask(() => {
      if (!this.isConnected) {
        this.#controller?.dispose();
        this.#outsidePressListener?.abort();
        this.#deviceSchemeListener?.abort();
        this.#pixelRatioListener?.abort();
        void this.close();
      }
    });
  }

  /**
   * An element outside the viewer where the keys that move and resize regions also work, acting on the selected
   * region, for example the part of the application around the viewer. Keys pressed in a field that uses arrow keys
   * itself, such as a text box, are left alone. Null, the default, keeps those keys to the viewer itself.
   */
  get keyboardScope(): Element | null {
    return this.#keyboardScope;
  }

  set keyboardScope(element: Element | null) {
    this.#keyboardScope = element;
    if (this.#controller !== undefined) {
      this.#controller.keyboardScope = element;
    }
  }

  /**
   * The current page, or 0 when no document is open. In the continuous layout, it stays current while all of it is in
   * view, and otherwise the page that takes up most of the view becomes current.
   */
  get currentPage(): number {
    return this.#session === undefined ? 0 : this.#pageNumber;
  }

  /** The zoom being displayed or rendered, with 1 meaning 100%, or undefined until a page has been sized. */
  get zoom(): number | undefined {
    return this.#scale;
  }

  /** The viewing rotation, which is added to any rotation a page already has. */
  get rotation(): Rotation {
    return this.#rotation;
  }

  /**
   * Whether the user is kept from selecting, drawing and editing regions, for example while the application shows a
   * dialog. Regions marked editableWhenReadOnly are the exception: the user can still select and edit those. Regions,
   * the selection and the tool stay as they are, and the tool works again once this is turned off. The application's
   * own calls still change regions and the selection.
   */
  get readOnly(): boolean {
    return this.#readOnly;
  }

  set readOnly(readOnly: boolean) {
    this.#readOnly = readOnly;
    this.dataset.readonly = String(readOnly);
    this.#applyTool();
  }

  /** Which colors pages are drawn in. Printing, downloading and thumbnails for the application never change. */
  get pageColors(): PageColorsMode {
    return this.#pageColors;
  }

  set pageColors(mode: PageColorsMode) {
    this.#pageColors = mode;
    this.#updateColors();
  }

  /** How regions are drawn where their own style leaves something out, or null for the stylesheet's defaults. */
  get regionStyle(): Readonly<RegionStyle> | null {
    return this.#regionStyle;
  }

  set regionStyle(style: Readonly<RegionStyle> | null) {
    this.#regionStyle = style;
    for (const view of this.#views.values()) {
      applyRegionStyle(view.element, style ?? undefined);
    }
  }

  /** The region selected last, or null when nothing is selected. */
  get selectedRegionId(): string | null {
    return this.#store.primarySelectedId;
  }

  /** Every selected region, in the order selected. */
  get selectedRegionIds(): readonly string[] {
    return this.#store.selectedIds;
  }

  /**
   * Opens a document, replacing any open one. An open() or close() before it finishes discards this document.
   * Commands that need a document, sent while this one loads, wait for it and apply to it.
   */
  open(source: DocumentSource, initialPage = 1): Promise<void> {
    this.#requestedPage = undefined;
    this.#sourceName = nameOf(source, this.ownerDocument.baseURI);
    this.#opening = this.#open(source, initialPage);
    return this.#opening;
  }

  async #open(source: DocumentSource, initialPage: number): Promise<void> {
    this.#cancelPassword?.();
    const attempt = this.#openAttempt = {};
    // Set first, so a test waiting for "ready" can't be satisfied by the previous document.
    this.#setDocumentState("loading");
    // Before anything is awaited, so a zoom or rotation set while this document loads applies to it.
    if (!this.#options.keepZoom) {
      this.#zoom = this.#options.initialZoom;
    }
    if (!this.#options.keepRotation) {
      this.#rotation = 0;
    }
    let opened: EngineDocument;
    try {
      // Inside the try, so if the previous document fails to close, this open ends in the error state instead of
      // staying "loading".
      await this.#closeDocument();
      if (attempt !== this.#openAttempt) {
        return;
      }
      await loadStyles();
      opened = await openDocument(source, this.ownerDocument,
        this.#passwordProvider && this.#askPassword(this.#passwordProvider));
    } catch (error) {
      if (attempt === this.#openAttempt) {
        this.#fail(error);
      }
      return;
    }
    if (attempt !== this.#openAttempt) {
      await opened.destroy();
      return;
    }
    // Until its stylesheet has loaded, the viewer can't tell what its colors are.
    this.#updateColors();
    const session = this.#session = new DocumentSession(opened);
    // The viewer may have moved to another window while the document opened.
    session.useDocument(this.ownerDocument);
    session.onRecovered = () => {
      this.#paintFailedPages();
      this.#recovered?.();
    };
    this.dataset.pageCount = String(session.pageCount);
    if (session.readingDirection !== undefined) {
      this.dataset.readingDirection = session.readingDirection;
    }
    const previousPage = this.#pageNumber;
    const firstPage = clampPage(this.#requestedPage ?? initialPage, session.pageCount);
    this.#pageNumber = firstPage;
    this.dataset.currentPage = String(firstPage);
    // The first page's turn counts from here, so the viewer doesn't look idle while listeners hear the document loaded.
    this.#turns++;
    try {
      this.#setDocumentState("ready");
      const navigation = this.#navigation;
      this.#emit("tb-pdf-document-loaded",
        { pageCount: session.pageCount, pageLabels: session.pageLabels, loadedWholeSize: session.loadedWholeSize });
      // A listener may already have navigated or closed the document, and that has to win.
      if (session === this.#session && navigation === this.#navigation) {
        await this.#showPage(session, firstPage, previousPage);
      }
    } finally {
      this.#turns--;
      this.#updateBusy();
    }
  }

  /**
   * Sets what asks for a document's password, such as a prompt, or undefined to fail a document that needs one with
   * password-required. It's told whether the last password was wrong, and resolves to the next one, or null to give
   * up. A question still waiting when the document is replaced or closed is given up.
   */
  setPasswordProvider(provider: PasswordProvider | undefined): void {
    this.#passwordProvider = provider;
  }

  /** Sets what to run when the viewer is back in a page after a move, perhaps in another window. */
  setMoveListener(listener: () => void): void {
    this.#moved = listener;
  }

  /**
   * Sets what to run each time a part of the document that wouldn't load has loaded after all, so what failed for want
   * of it can be asked for again. The viewer paints its own failed pages again itself.
   */
  setRecoveryListener(listener: () => void): void {
    this.#recovered = listener;
  }

  async close(): Promise<void> {
    this.#cancelPassword?.();
    this.#openAttempt = {};
    this.#opening = undefined;
    this.#setDocumentState("idle");
    await this.#closeDocument();
  }

  /**
   * Turns to a page, and resolves once it's shown, with the page beside it in a spread. In the continuous layout, that
   * scrolls its top to just below the viewer's top padding. While a document is opening, it opens on this page instead,
   * and this resolves once that document is shown.
   */
  async goToPage(pageNumber: number): Promise<void> {
    if (this.#session === undefined && this.#opening !== undefined) {
      this.#requestedPage = pageNumber;
      await this.#opening;
    } else if (this.#session !== undefined) {
      const target = clampPage(pageNumber, this.#session.pageCount);
      // Showing the page again would rebuild it and take focus from the region the user is on. While any turn is under
      // way, the request goes ahead and replaces that turn, so the page asked for is the one that ends up shown.
      if (this.#options.layout === "single-page" && this.#views.has(target) && this.#turns === 0) {
        // The other page of the spread shown.
        if (target !== this.#pageNumber) {
          const { element } = this.#views.get(target)!;
          this.#setCurrentPage(target);
          // One out of view shows from its top, as after any other turn.
          if (shareAcross(this.#viewport!, element) < 1) {
            this.#viewport!.scrollTop = 0;
            scrollAcrossTo(this.#viewport!, element);
          }
          this.#pageChanged(target);
        }
        return;
      }
      await this.#showPage(this.#session, target);
    }
  }

  /**
   * Goes to the next page or the one before. In spreads, that passes over the page beside the current one when it's all
   * in view already, except at either end of the document.
   */
  async turnPage(forward: boolean): Promise<void> {
    const session = await this.#openedSession();
    if (session === undefined) {
      return;
    }
    const step = forward ? 1 : -1;
    const next = this.#pageNumber + step;
    // Going to the page a column is already on would scroll back to its top.
    if (this.#column !== undefined && clampPage(next, session.pageCount) === this.#pageNumber) {
      return;
    }
    const beside = this.#spreadWith(next).includes(this.#pageNumber) ? this.#elementOf(next) : undefined;
    const passes = beside !== undefined && shareAcross(this.#viewport!, beside) === 1
      && clampPage(next + step, session.pageCount) === next + step;
    await this.goToPage(passes ? next + step : next);
  }

  /**
   * Announces a message to screen reader users through the viewer's polite live region, which also reports moves and
   * resizes made with the keyboard. Use it for a change the application makes that those users can't otherwise
   * perceive, such as an undo. A message that repeats the current one is cleared and set again on the next frame, so
   * screen readers speak it again.
   */
  announce(message: string): void {
    const announcer = this.#announcer;
    if (announcer === undefined) {
      return;
    }
    if (this.#pendingAnnouncement !== undefined) {
      windowOf(this).cancelAnimationFrame(this.#pendingAnnouncement);
      this.#pendingAnnouncement = undefined;
    }
    // A screen reader may not speak a live region again when its text stays the same, so a repeated message is cleared
    // first and set again on the next frame.
    if (announcer.textContent === message) {
      announcer.textContent = "";
      this.#pendingAnnouncement = windowOf(this).requestAnimationFrame(() => {
        this.#pendingAnnouncement = undefined;
        announcer.textContent = message;
      });
    } else {
      announcer.textContent = message;
    }
  }

  /** The words the viewer shows and says. */
  get labels(): ViewerLabels {
    return this.#labels;
  }

  /** Changes the words the viewer shows and says, at once. Those left out keep their English. */
  set labels(labels: Partial<ViewerLabels>) {
    const ownName = this.#labels.viewer;
    this.#labels = Object.freeze({ ...defaultLabels, ...labels });
    // Only the viewer's own name changes, never one the application gave it since.
    if (!this.hasAttribute("aria-labelledby") && this.getAttribute("aria-label") === ownName) {
      this.setAttribute("aria-label", this.#labels.viewer);
    }
    const pageCount = this.#session?.pageCount ?? 0;
    this.#column?.relabel(this.#labels.page);
    for (const view of this.#views.values()) {
      if (this.#column === undefined) {
        namePage(view.element, view.pageNumber, pageCount, this.#labels.page);
      }
      view.labels = this.#labels;
    }
    for (const [pageNumber, element] of this.#failedPages) {
      namePage(element, pageNumber, pageCount, this.#labels.page);
      labelPageFailure(element, this.#labels);
    }
  }

  /** The search's result, or null while there's no search or while one is still reading the pages. */
  get searchResult(): SearchResult | null {
    return this.#searchResult;
  }

  /**
   * Searches every page for the text, then moves to the first match on or after the current page, or else the first
   * of all, turning or scrolling to it and announcing the result. Resolves with the result once that's done. Whitespace
   * in the query matches any run of whitespace, and an empty or blank query ends the search. A search that a newer one,
   * clearSearch() or closing the document replaces resolves with what replaced it. Waits for a document that's opening,
   * and rejects if none is open.
   */
  search(query: string, options: SearchOptions = {}): Promise<SearchResult> {
    this.#searchAbort?.abort();
    const abort = this.#searchAbort = new AbortController();
    const result = this.#queueSearch(() => this.#runSearch(query, options, abort.signal))
      .then((found) => found ?? this.#latestSearch);
    this.#latestSearch = result;
    return result;
  }

  /**
   * Moves to the next match, wrapping from the last back to the first, once any search under way has finished.
   * Resolves with the result once the match is shown.
   */
  nextMatch(): Promise<SearchResult> {
    return this.#queueSearch(() => this.#moveTo((search) => search.step(1)));
  }

  /** Moves to the previous match, wrapping from the first around to the last, as nextMatch() does. */
  previousMatch(): Promise<SearchResult> {
    return this.#queueSearch(() => this.#moveTo((search) => search.step(-1)));
  }

  /** Focuses the scrolling area, since the element itself takes no focus. */
  override focus(options?: FocusOptions): void {
    this.#viewport?.focus(options);
  }

  /**
   * Moves to the match at position `index`, counting from 1, or stays at the current one if there's no match there.
   * Otherwise works as nextMatch() does.
   */
  goToMatch(index: number): Promise<SearchResult> {
    return this.#queueSearch(() => this.#moveTo((search) => search.goTo(index)));
  }

  /**
   * The search's matches as a list of results shows them: up to `count` from the one at position `start`, counting
   * from 1, each with the text around it. Waits for a search still under way, and gives none without a search.
   */
  getSearchMatches(start: number, count: number): Promise<SearchMatchText[]> {
    return this.#queueSearch(async () => {
      const session = this.#session;
      const matches = this.#search?.matches.slice(start - 1, start - 1 + count) ?? [];
      return session === undefined ? [] : Promise.all(matches.map(async ({ page, parts }, offset) =>
        ({ index: start + offset, page, ...textAround(await session.pageText(page), parts) })));
    });
  }

  /** Ends the search at once, removing its highlights. */
  clearSearch(): void {
    this.#searchAbort?.abort();
    this.#latestSearch = Promise.resolve(noSearch);
    this.#endSearch();
  }

  /**
   * Turns to a region's page if it isn't mounted, or isn't the current one in the single-page layout, then scrolls only
   * as far as it takes to show the region.
   */
  async scrollRegionIntoView(id: string): Promise<void> {
    const region = this.#requireRegion(id);
    if (region.page !== null && this.#needsTurnTo(region.page)) {
      await this.goToPage(region.page);
    }
    this.#viewShowing(id)?.regions.scrollIntoView(id);
  }

  /**
   * Whether showing something on a page starts with going to that page. In the single-page layout, scrolling to the
   * page beside the current one doesn't make it current, so that page needs it too.
   */
  #needsTurnTo(pageNumber: number): boolean {
    return !this.#views.has(pageNumber) || (this.#column === undefined && pageNumber !== this.#pageNumber);
  }

  /**
   * Turns to a link's page and puts focus on the scrolling area, since turning can remove the link that had it and a
   * keyboard user would otherwise start again from the top of the page.
   */
  async #followLink(page: number): Promise<void> {
    await this.goToPage(page);
    this.#viewport?.focus({ preventScroll: true });
  }

  /** Wraps a provider so that replacing or closing the document gives up the question it's waiting on. */
  #askPassword(provider: PasswordProvider): PasswordProvider {
    return (incorrect) => new Promise((resolve, reject) => {
      this.#cancelPassword = () => resolve(null);
      provider(incorrect).then(resolve, reject);
    }).finally(() => {
      this.#cancelPassword = undefined;
    }) as Promise<string | null>;
  }

  /** Sets the zoom. A number that isn't finite is ignored, since there's no page size it could produce. */
  async setZoom(zoom: ZoomSetting): Promise<void> {
    const normalized = normalizeZoom(zoom);
    if (normalized !== undefined) {
      this.#zoom = normalized;
      await this.#relayout();
    }
  }

  /**
   * Sets the viewing rotation, which is added to any rotation the page already has. It lasts until another document
   * opens, unless keepRotation is on.
   */
  async setRotation(degrees: number): Promise<void> {
    this.#rotation = normalizeRotation(degrees);
    await this.#relayout();
  }

  /**
   * Sets the rotation one page ends up with, replacing both its own rotation and the viewing rotation. Pass null to
   * return to its own rotation plus the viewing rotation. The result doesn't depend on any rotation the page already
   * has.
   */
  async setPageRotation(pageNumber: number, degrees: number | null): Promise<void> {
    const rotation = degrees === null ? null : normalizeRotation(degrees);
    (await this.#openedSession())?.setPageRotation(pageNumber, rotation);
    await this.#relayout();
  }

  /** The original document's bytes. For a URL source, this fetches whatever hasn't been fetched yet. */
  async getDocumentData(): Promise<Uint8Array> {
    return (await this.#requireSession()).getData();
  }

  /** The document's outline, its table of contents, empty if it has none. */
  async getOutline(): Promise<OutlineItem[]> {
    return (await this.#requireSession()).getOutline();
  }

  /** What the document says about itself, such as its title and author, and its file's size. */
  async getProperties(): Promise<DocumentProperties> {
    return (await this.#requireSession()).getProperties();
  }

  /**
   * The document's layers as they show now, in the order and under the headings it lists them in, or an empty list if
   * it has none.
   */
  async getLayers(): Promise<DocumentLayer[]> {
    return (await this.#requireSession()).getLayers();
  }

  /**
   * Shows or hides layers by their ids, on screen and in print, until another document opens. Showing a layer hides
   * those the document says it excludes. Rejects, changing none, for an id no layer has.
   */
  async setLayersVisible(ids: readonly string[], visible: boolean): Promise<void> {
    const session = await this.#requireSession();
    if (await session.setLayersVisible(ids, visible)) {
      await this.#followLayers(session);
    }
  }

  /** Puts the layers back to how the document has them. */
  async resetLayers(): Promise<void> {
    const session = await this.#requireSession();
    if (session.resetLayers()) {
      await this.#followLayers(session);
    }
  }

  async #followLayers(session: DocumentSession): Promise<void> {
    if (session === this.#session) {
      this.#emit("tb-pdf-layers-change", null);
      await this.#relayout();
    }
  }

  /**
   * The files attached to the document as a whole, in its order, or an empty list if it has none. Files attached to a
   * single page, which PDF readers mark with a paperclip, aren't included.
   */
  async getAttachments(): Promise<DocumentAttachment[]> {
    return (await this.#requireSession()).getAttachments();
  }

  /** An attached file's bytes. Rejects for an id no attachment has. */
  async getAttachmentData(id: string): Promise<Uint8Array> {
    return (await this.#requireSession()).getAttachmentData(id);
  }

  /** Saves an attached file to the user's device under its own name. Rejects for an id no attachment has. */
  async downloadAttachment(id: string): Promise<void> {
    const session = await this.#requireSession();
    const attachment = (await session.getAttachments()).find((each) => each.id === id);
    // Named as data of no particular type, so the browser saves it and never opens it.
    this.#save(await session.getAttachmentData(id), attachment?.fileName ?? id, "application/octet-stream");
  }

  /**
   * An image of a page, `width` CSS pixels wide, as an object URL that stays valid until the document closes. It shows
   * the page at the rotation set for it, if any, or else as the document has it, never with the viewing rotation. It
   * keeps the document's own colors and layers unless `asShown` gives it those the viewer draws pages with now. Each
   * page is drawn once at each width, rotation and pixel ratio with each of its colors and choices of layers.
   */
  async thumbnail(pageNumber: number, width: number, asShown = false): Promise<string> {
    const session = await this.#requireSession();
    if (!Number.isInteger(pageNumber) || pageNumber < 1 || pageNumber > session.pageCount) {
      throw new RangeError(`There's no page ${pageNumber}: pages run from 1 to ${session.pageCount}.`);
    }
    if (!(width > 0)) {
      throw new RangeError(`A thumbnail's width must be more than 0, not ${width}.`);
    }
    const rotation = session.rotationSetFor(pageNumber);
    const colors = asShown ? this.#colors : undefined;
    const layers = asShown ? session.layerChanges : undefined;
    const key = [pageNumber, width, this.#pixelRatio, rotation ?? "own", colors?.paper, colors?.text,
      ...[...layers ?? []].sort()].join(" ");
    let thumbnail = this.#thumbnails.get(key);
    if (thumbnail === undefined) {
      thumbnail = drawThumbnail(this.ownerDocument, session, pageNumber, width, rotation,
        { maximumPixels: maximumCanvasPixels(), hideFormFields: this.#options.hideFormFields, colors, layers });
      this.#thumbnails.set(key, thumbnail);
      // A failure isn't kept, so asking again tries again.
      thumbnail.catch(() => {
        if (this.#thumbnails.get(key) === thumbnail) {
          this.#thumbnails.delete(key);
        }
      });
    }
    return thumbnail;
  }

  /**
   * Saves the original document to the user's device under the file name given, or else the source's own: the URL's
   * last segment or the chosen file's name. The bytes stay in the browser.
   */
  async download(fileName?: string): Promise<void> {
    this.#save(await this.getDocumentData(), fileName ?? this.#sourceName, "application/pdf");
  }

  #save(data: Uint8Array, fileName: string, type: string): void {
    const url = URL.createObjectURL(new Blob([data as BlobPart], { type }));
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.hidden = true;
    this.append(link);
    link.click();
    link.remove();
    // Revoke once the click has been handled; revoking right away can cancel the download in some browsers.
    setTimeout(() => URL.revokeObjectURL(url), 0);
  }

  /**
   * Watches the viewer's size from the window it shows in, unless it already does. After a move to another window, as
   * when a dock panel pops the viewer out, it also moves the document's fonts and the notes' Escape listeners there,
   * and the new observer's first report lays the viewer out for that window's size.
   */
  #followWindow(): void {
    const view = windowOf(this);
    if (view === this.#observedWindow) {
      return;
    }
    this.#observedWindow = view;
    this.#resizeObserver?.disconnect();
    this.#resizeObserver = new view.ResizeObserver(() => this.#onResize());
    this.#resizeObserver.observe(this.#viewport!);
    this.#session?.useDocument(this.ownerDocument);
    for (const page of this.#views.values()) {
      page.followWindow();
    }
  }

  /**
   * Starts drawing a region from the keyboard, for users who can't drag, and returns whether it started: only with the
   * draw tool chosen, a document open and the viewer not read-only. A rectangle a quarter of the page wide and an
   * eighth of it tall shows in the middle of the current page's visible part, and focus moves to the scrolling area.
   * Arrow keys move it and Shift with them resizes it, with the large-step modifier taking the large step. Enter keeps
   * it, which raises tb-pdf-region-drawn as drawing with the pointer does, and Escape, a press of the pointer or focus
   * leaving the scrolling area cancels it. Each step is announced.
   */
  startKeyboardDraw(): boolean {
    const view = this.#views.get(this.#pageNumber);
    const viewport = this.#viewport;
    if (this.#session === undefined || view === undefined || viewport === undefined || this.#readOnly
      || this.#tool !== "draw-rect") {
      return false;
    }
    const pageBounds = view.element.getBoundingClientRect();
    const viewBounds = viewport.getBoundingClientRect();
    const left = Math.max(pageBounds.left, viewBounds.left);
    const right = Math.min(pageBounds.right, viewBounds.right);
    const top = Math.max(pageBounds.top, viewBounds.top);
    const bottom = Math.min(pageBounds.bottom, viewBounds.bottom);
    const { geometry } = view.regions;
    const size = displaySize(geometry);
    const center = {
      x: ((left + right) / 2 - pageBounds.left) / pageBounds.width * size.width,
      y: ((top + bottom) / 2 - pageBounds.top) / pageBounds.height * size.height,
    };
    const width = size.width / 4;
    const height = size.height / 8;
    const rect = displayRectToPage(geometry, { x: center.x - width / 2, y: center.y - height / 2, width, height });
    viewport.focus({ preventScroll: true });
    const pageNumber = this.#pageNumber;
    const started = this.#controller!.startKeyDraw(view, rect, (step, drawn) => {
      if (step === "moved" || step === "resized") {
        this.#announceRect(this.#labels.newRegion, drawn, step === "resized");
      } else {
        this.announce(step === "kept" ? this.#labels.keyboardDrawKept : this.#labels.keyboardDrawCanceled);
      }
    });
    if (started) {
      this.announce(formatLabel(this.#labels.keyboardDraw, pageNumber));
    }
    return started;
  }

  /**
   * Prints the document through the browser's print dialog, each page as it's displayed, rotation included, and
   * resolves once the dialog closes. Every page is drawn first, so a range-loaded document fetches the parts it hasn't
   * yet. A call while a print is being prepared gets that print, and closing the document stops it without printing.
   */
  print(): Promise<void> {
    this.#printing ??= this.#print().finally(() => {
      this.#printing = undefined;
    });
    return this.#printing;
  }

  async #print(): Promise<void> {
    // Made before anything is awaited, so a close that comes first still stops this print.
    const stop = this.#printStop = new AbortController();
    try {
      const session = await this.#requireSession();
      await printPages(this, session.pageCount, async (pageNumber) => {
        const page = await session.getPage(pageNumber);
        return { page, rotation: session.viewRotation(page, pageNumber, this.#rotation),
          layers: session.layerChanges };
      }, stop.signal);
    } catch (error) {
      // A document closed while its pages were being drawn ends the print, which is no failure.
      if (!stop.signal.aborted) {
        throw error;
      }
    } finally {
      this.#printStop = undefined;
    }
  }

  /** Throws for draw defaults the store would refuse, so the mistake surfaces here rather than when the user draws. */
  setTool(tool: ViewerTool, defaults: DrawDefaults = {}): void {
    if (defaults.appData !== undefined) {
      checkAppDataKeys(defaults.appData);
    }
    this.#tool = tool;
    this.#drawDefaults = defaults;
    this.dataset.tool = tool;
    if (tool === "draw-rect" && defaults.kind !== undefined) {
      this.dataset.toolKind = defaults.kind;
    } else {
      delete this.dataset.toolKind;
    }
    this.#applyTool();
  }

  /** Adds a region. Throws if its id is taken. */
  addRegion(region: NewPageRegion): PageRegion {
    return this.#store.add(region, "api");
  }

  /** Adds a region, or replaces the one with its id. */
  upsertRegion(region: NewPageRegion): PageRegion {
    return this.#store.upsert(region, "api");
  }

  /** Changes the given fields of a region. Throws if it doesn't exist. */
  updateRegion(id: string, patch: RegionPatch): PageRegion {
    return this.#store.update(id, patch, "api");
  }

  /** Removes a region if it exists, and returns whether it did. */
  removeRegion(id: string): boolean {
    return this.#store.remove(id, "api");
  }

  /** Makes these the only regions. Only what differs from the regions already there changes or is reported. */
  setRegions(regions: readonly NewPageRegion[]): void {
    this.#store.replaceAll(regions, "api");
  }

  /**
   * Adds, replaces and removes several regions as one change, raising one tb-pdf-regions-changed event, or none if
   * nothing differs.
   */
  applyRegions(batch: RegionBatch): void {
    this.#store.apply(batch, "api");
  }

  /**
   * Adds a drawn region that a tb-pdf-region-drawn listener kept as a draft, reported as a change the user made.
   * Returns whether there was such a draft.
   */
  commitDraft(id: string): boolean {
    return this.#store.commitDraft(id);
  }

  /**
   * Drops a drawn region that a tb-pdf-region-drawn listener kept as a draft. Returns whether there was such a draft.
   */
  discardDraft(id: string): boolean {
    return this.#store.discardDraft(id);
  }

  /**
   * Moves a region as an arrow key does: by a distance as displayed, so positive x is right and positive y is down
   * on screen at any rotation. The region stays on its page, a locked or hidden region doesn't move, and the move is
   * reported as the user's nudge. Resolves to the region as it is afterward, and rejects if it doesn't exist.
   */
  async moveRegionBy(id: string, deltaX: number, deltaY: number): Promise<PageRegion> {
    const pageOf = (region: PageRegion) => region.page ?? this.#pageNumber;
    const measured = pageOf(this.#requireRegion(id));
    const geometry = await this.#geometryOfPage(measured);
    // Read again, because the region can change or go while its page loads. If it's on another page by now, that
    // page is the one to measure.
    const region = this.#requireRegion(id);
    if (pageOf(region) !== measured) {
      return this.moveRegionBy(id, deltaX, deltaY);
    }
    if (!region.locked && !region.hidden) {
      const moved = moveRect(geometry, region.rect, deltaX, deltaY);
      commitRect(this.#store, id, moved, "nudge", geometry, this.#options.roundCoordinates);
    }
    return this.#requireRegion(id);
  }

  /** Selects one region, or none when given null. */
  selectRegion(id: string | null): void {
    this.#store.select(id === null ? [] : [id], "api");
  }

  /** Selects exactly these regions. Handles appear only when one region is selected. */
  selectRegions(ids: readonly string[]): void {
    this.#store.select(ids, "api");
  }

  /** Reads any region, including those on pages that aren't mounted and so have no element. */
  getRegion(id: string): PageRegion | undefined {
    return this.#store.get(id);
  }

  getRegions(): PageRegion[] {
    return this.#store.all();
  }

  /** A page's label, and its size and rotation in the coordinates regions use, whether or not it's mounted. */
  async getPageInfo(pageNumber: number): Promise<PageInfo> {
    const session = await this.#requireSession();
    if (!Number.isInteger(pageNumber) || pageNumber < 1 || pageNumber > session.pageCount) {
      throw new RangeError(`Page must be from 1 to ${session.pageCount}, but was ${pageNumber}.`);
    }
    const page = await session.getPage(pageNumber);
    try {
      const viewRotation = session.viewRotation(page, pageNumber, this.#rotation);
      const { width, height } = this.#regionGeometry(page, viewRotation);
      const label = session.pageLabels?.[pageNumber - 1] ?? null;
      return { page: pageNumber, label, width, height, rotation: page.geometry(viewRotation).rotation };
    } finally {
      page.release();
    }
  }

  /**
   * Where a point on a mounted page is in the browser viewport, in the coordinates of clientX and clientY. Returns
   * undefined for a page that isn't mounted.
   */
  pageToClient(pageNumber: number, point: Point): Point | undefined {
    const shown = this.#shownPage(pageNumber);
    if (shown === undefined) {
      return undefined;
    }
    const { geometry, size, bounds } = shown;
    const displayed = pageToDisplay(geometry, point);
    return {
      x: bounds.left + (displayed.x / size.width) * bounds.width,
      y: bounds.top + (displayed.y / size.height) * bounds.height,
    };
  }

  /**
   * Where a point in the browser viewport is on a mounted page, in the coordinates regions use. This reverses
   * `pageToClient`. Returns undefined for a page that isn't mounted.
   */
  clientToPage(pageNumber: number, point: Point): Point | undefined {
    const shown = this.#shownPage(pageNumber);
    if (shown === undefined) {
      return undefined;
    }
    const { geometry, size, bounds } = shown;
    return displayToPage(geometry, {
      x: ((point.x - bounds.left) / bounds.width) * size.width,
      y: ((point.y - bounds.top) / bounds.height) * size.height,
    });
  }

  /** A mounted page's geometry and where it is on screen, or undefined for a page that isn't mounted. */
  #shownPage(pageNumber: number): { geometry: PageGeometry; size: Size; bounds: DOMRect } | undefined {
    const view = this.#views.get(pageNumber);
    if (view === undefined || this.#session === undefined) {
      return undefined;
    }
    const geometry = this.#viewGeometry(this.#session, view);
    return { geometry, size: displaySize(geometry), bounds: view.element.getBoundingClientRect() };
  }

  /** Counts the turn as busy until its page has rendered, or the turn has failed or been replaced. */
  async #showPage(session: DocumentSession, pageNumber: number, previousPage = this.#pageNumber): Promise<void> {
    this.#turns++;
    this.#updateBusy();
    try {
      await this.#turnTo(session, pageNumber, previousPage);
    } finally {
      this.#turns--;
      this.#updateBusy();
    }
  }

  /** Whether any pages of a document show side by side. */
  #paired(session: DocumentSession): boolean {
    return hasPairs(session.pageCount, this.#options.spread);
  }

  /** The pages that show together with a page of the open document: those of its spread, or it alone. */
  #spreadWith(pageNumber: number): number[] {
    return spreadOf(pageNumber, this.#session!.pageCount, this.#options.spread);
  }

  /** The element of a page that's mounted or failed to load. */
  #elementOf(pageNumber: number): HTMLElement | undefined {
    return this.#views.get(pageNumber)?.element ?? this.#failedPages.get(pageNumber);
  }

  /** A page's size at zoom 1 or, until that's known, another page's. Undefined while no page has loaded. */
  #sizeOf(session: DocumentSession, pageNumber: number): Size | undefined {
    return session.displaySize(pageNumber, this.#rotation) ?? session.displaySize(this.#fallbackPage, this.#rotation);
  }

  async #turnTo(session: DocumentSession, pageNumber: number, previousPage: number): Promise<void> {
    const navigation = this.#navigation = {};
    if (!Number.isInteger(pageNumber)) {
      await this.#onPageFailed(new RangeError(`Page must be a whole number, but was ${pageNumber}.`));
      return;
    }
    const continuous = this.#options.layout === "continuous";
    if (continuous && this.#column !== undefined) {
      this.#column.scrollToPage(pageNumber);
      await this.#arriveAt(pageNumber, previousPage);
      return;
    }
    const shown = this.#spreadWith(pageNumber);
    const fetched = await Promise.allSettled(shown.map(async (each): Promise<PageAhead> =>
      await this.#ahead.take(each) ?? { page: await session.getPage(each), painted: undefined }));
    const replaced = navigation !== this.#navigation || session !== this.#session;
    const asked = fetched[shown.indexOf(pageNumber)]!;
    const loaded = shown.filter((_, index) => fetched[index]!.status === "fulfilled");
    if (!replaced && loaded.length > 0) {
      this.#fallbackPage = loaded.includes(pageNumber) ? pageNumber : loaded[0]!;
    }
    // A page that failed says so in its place, unless no page has loaded to take a size from.
    if (replaced || (asked.status === "rejected" && this.#sizeOf(session, pageNumber) === undefined)) {
      for (const each of fetched) {
        if (each.status === "fulfilled") {
          each.value.page.release();
          releaseCanvas(each.value.painted?.canvas);
        }
      }
      if (!replaced && asked.status === "rejected") {
        await this.#onPageFailed(asked.reason);
      }
      return;
    }
    this.#clearPages();
    this.#setCurrentPage(pageNumber);
    if (continuous) {
      const column = this.#column = new PageColumn(this.#viewport!, session.pageCount, this.#labels.page,
        this.#options.spread);
      this.#viewport!.replaceChildren(column.element);
      for (const [index, each] of fetched.entries()) {
        // One that couldn't be fetched is tried again with the other pages near the view.
        if (each.status === "fulfilled") {
          this.#mountView(column.pageElement(shown[index]!), each.value.page);
        }
      }
      // Before the layout, which scrolls there, or once the viewer is laid out if it's hidden.
      column.scrollToPage(pageNumber);
      this.#applyLayout();
      await this.#arriveAt(pageNumber, previousPage);
      return;
    }
    const elements = shown.map((each) => createPageElement(each, session.pageCount, this.#labels.page));
    this.#viewport!.replaceChildren(...this.#paired(session) ? [createSpread(elements)] : elements);
    for (const [index, each] of fetched.entries()) {
      if (each.status === "rejected") {
        this.#markFailed(elements[index]!);
        continue;
      }
      const { page, painted } = each.value;
      const view = this.#mountView(elements[index]!, page);
      if (painted !== undefined) {
        view.offer(painted.canvas, painted.display);
      }
    }
    // Another page starts at its top left, rather than where the last one was scrolled to. A new document already does,
    // because closing the last one emptied the viewport.
    if (previousPage !== pageNumber) {
      this.#viewport!.scrollTop = 0;
      this.#viewport!.scrollLeft = 0;
    }
    const rendered = this.#relayout();
    // Listeners hear about the page before it finishes painting, so they can replace its regions without waiting.
    if (previousPage !== pageNumber) {
      this.#pageChanged(pageNumber);
    }
    for (const [index, each] of fetched.entries()) {
      if (each.status === "rejected") {
        this.#announceFailed(shown[index]!);
        this.#emitError("page", each.reason);
      }
    }
    await rendered;
  }

  /**
   * Makes a page of the continuous layout the current one once the view has scrolled to it, and resolves once its
   * spread has painted. Listeners hear about the page before it finishes painting, so they can replace its regions
   * without waiting.
   */
  async #arriveAt(pageNumber: number, previousPage: number): Promise<void> {
    this.#setCurrentPage(pageNumber);
    this.#updateMounts();
    if (previousPage !== pageNumber) {
      this.#pageChanged(pageNumber);
    }
    await this.#whenSpreadPainted();
  }

  /**
   * Makes a page the current one, which is the page that shows the regions not tied to a page. When the user scrolled
   * there, those regions stay where they are while one of them has focus.
   */
  #setCurrentPage(pageNumber: number, scrolled = false): void {
    this.#pageNumber = pageNumber;
    this.dataset.currentPage = String(pageNumber);
    this.#placeUnassigned(scrolled);
  }

  /**
   * Moves the regions not tied to a page to the current page, unless asked to keep them while one of them has focus on
   * the page they're on, since moving it would take focus away.
   */
  #placeUnassigned(keepFocused: boolean): void {
    const holder = this.#views.get(this.#unassignedPage);
    const current = this.#views.get(this.#pageNumber);
    if (holder === current) {
      this.#unassignedPage = this.#pageNumber;
      return;
    }
    const focused = keepFocused ? holder?.regions.targetOf(this.ownerDocument.activeElement) : undefined;
    if (focused?.kind === "region" && this.#store.get(focused.id)?.page === null) {
      return;
    }
    if (holder !== undefined) {
      holder.regions.showsUnassigned = false;
    }
    this.#unassignedPage = this.#pageNumber;
    if (current !== undefined) {
      current.regions.showsUnassigned = true;
    }
  }

  /**
   * Tells listeners that the current page has changed, and screen reader users too. A page the user scrolls to is
   * announced only once scrolling has rested on it, so dragging the scrollbar across many pages announces one.
   */
  #pageChanged(pageNumber: number, scrolled = false): void {
    this.#emit("tb-pdf-page-change", { page: pageNumber });
    clearTimeout(this.#pageAnnouncement);
    const announcePage = () => {
      const element = this.#elementOf(this.#pageNumber);
      if (element !== undefined && showsPageFailure(element)) {
        this.#announceFailed(this.#pageNumber);
      } else {
        this.announce(formatLabel(this.#labels.page, this.#pageNumber, this.#session!.pageCount));
      }
    };
    if (scrolled) {
      this.#pageAnnouncement = setTimeout(announcePage, pageAnnouncementDelay);
    } else {
      announcePage();
    }
  }

  /** Whether any page is showing, even if only to say that it couldn't be loaded. */
  get #showsPages(): boolean {
    return this.#views.size > 0 || this.#failedPages.size > 0 || this.#column !== undefined;
  }

  /** A document that can't show its first page has failed and closes. Otherwise the pages already on screen stay. */
  async #onPageFailed(error: unknown): Promise<void> {
    if (this.#showsPages) {
      this.#emitError("page", error);
      return;
    }
    const attempt = this.#openAttempt;
    await this.#closeDocument();
    if (attempt === this.#openAttempt) {
      this.#fail(error);
    }
  }

  /** Firefox can skip the color probe's transition when the device turns dark or light, so its window tells too. */
  #listenForDeviceScheme(): void {
    this.#deviceSchemeListener?.abort();
    this.#deviceSchemeListener = new AbortController();
    const darkScheme = windowOf(this).matchMedia("(prefers-color-scheme: dark)");
    darkScheme.addEventListener("change", () => this.#updateColors(), { signal: this.#deviceSchemeListener.signal });
  }

  /**
   * Draws the pages again when the window's pixel ratio changes, as when the window moves to a sharper monitor or the
   * browser zooms, and when the viewer moves to a window with a different ratio. A media query matches only one ratio,
   * so each change needs a new query.
   */
  #followPixelRatio(): void {
    const view = windowOf(this);
    const ratio = view.devicePixelRatio || 1;
    this.#pixelRatioListener?.abort();
    this.#pixelRatioListener = new AbortController();
    const sameRatio = view.matchMedia(`(resolution: ${ratio}dppx)`);
    sameRatio.addEventListener("change", () => this.#followPixelRatio(), { signal: this.#pixelRatioListener.signal });
    const changed = this.#pixelRatio !== undefined && ratio !== this.#pixelRatio;
    this.#pixelRatio = ratio;
    if (changed) {
      void this.#relayout();
      this.#emit("tb-pdf-pixel-ratio-change", null);
    }
  }

  /** Works out the colors to draw pages in, and draws the pages again if they've changed. */
  #updateColors(): void {
    const probe = this.#colorProbe;
    if (probe === undefined) {
      return;
    }
    const { getComputedStyle } = windowOf(this);
    // The stylesheet makes the probe's own text white in a dark color scheme.
    const dark = this.#pageColors === "dark"
      || (this.#pageColors === "theme" && getComputedStyle(probe).color === "rgb(255, 255, 255)");
    const shown = getComputedStyle(probe.firstElementChild!);
    const colors = dark ? { paper: shown.backgroundColor, text: shown.color } : undefined;
    if (samePageColors(colors, this.#colors)) {
      return;
    }
    this.#colors = colors;
    this.dataset.pageColors = dark ? "dark" : "original";
    this.toggleAttribute("data-light-paper", colors !== undefined && !isPaperDark(colors, this.ownerDocument));
    void this.#relayout();
    this.#emit("tb-pdf-page-colors-change", { dark });
  }

  /** Mounts a fetched page in its element. The caller shows and paints it once the layout has a zoom for it. */
  #mountView(element: HTMLElement, page: EnginePage): PageView {
    const session = this.#session!;
    const pageNumber = Number(element.dataset.pageNumber);
    const geometry = this.#regionGeometry(page, session.viewRotation(page, pageNumber, this.#rotation));
    const view = new PageView(element, pageNumber, page, geometry, this.#store, this.#controller!.presentation,
      pageNumber === this.#unassignedPage, this.#labels, {
        onRendered: (scale) => {
          this.#emit("tb-pdf-page-rendered", { page: pageNumber, scale });
          // At once, so the viewer stays busy until the page is sharp.
          this.#showDetails();
        },
        onRenderError: (error) => this.#emitError("render", error),
        onBlank: () => this.#announceFailed(pageNumber),
        onRetry: () => {
          session.retryParts();
          this.#paintAgain(view);
        },
        onBusyChanged: () => this.#updateBusy(),
        onCanvasesChanged: () => this.#updateCanvasBytes(),
        onLinkToPage: (target) => void this.#followLink(target),
      });
    this.#views.set(pageNumber, view);
    applyRegionStyle(element, this.#regionStyle ?? undefined);
    this.#controller!.attach(view);
    view.showMatches(this.#search?.matchesOn(pageNumber) ?? []);
    return view;
  }

  /**
   * Fetches a page and mounts it in its element, then shows and paints it. A page that has left the view by the time
   * it's fetched isn't mounted.
   */
  #mount(session: DocumentSession, pageNumber: number, element: HTMLElement, bytes = 0): void {
    const entry = { bytes, done: Promise.resolve() };
    this.#mounting.set(pageNumber, entry);
    entry.done = this.#fetchAndMount(session, pageNumber, element, entry);
  }

  async #fetchAndMount(session: DocumentSession, pageNumber: number, element: HTMLElement, entry: object):
    Promise<void> {
    let page: EnginePage;
    try {
      page = await session.getPage(pageNumber);
    } catch (error) {
      if (this.#mounting.get(pageNumber) === entry) {
        this.#mounting.delete(pageNumber);
        this.#markFailed(element);
        this.#updateBusy();
        this.#announceFailed(pageNumber);
        this.#emitError("page", error);
      }
      return;
    }
    if (this.#mounting.get(pageNumber) !== entry || session !== this.#session) {
      page.release();
      return;
    }
    this.#mounting.delete(pageNumber);
    this.#failedPages.delete(pageNumber);
    this.#column?.setSize(pageNumber, session.displaySize(pageNumber, this.#rotation)!);
    const view = this.#mountView(element, page);
    if (this.#column === undefined) {
      // A fit zoom fits the page's own size, now that it's known.
      await this.#relayout();
      return;
    }
    if (this.#scale !== undefined) {
      view.show(this.#display(view, this.#scale));
    }
    // Only once the page shows it's rendering, so the viewer never looks idle in between.
    this.#updateBusy();
    await this.#schedulePaint(view);
  }

  /** Says in its element that a page couldn't be loaded. */
  #markFailed(element: HTMLElement): void {
    const pageNumber = Number(element.dataset.pageNumber);
    this.#failedPages.set(pageNumber, element);
    element.dataset.pageState = "error";
    showPageFailure(element, this.#labels, () => {
      this.#session!.retryParts();
      this.#loadAgain([pageNumber]);
    });
  }

  /** Fetches or paints again each page that failed, now that the connection is back. */
  #paintFailedPages(): void {
    for (const view of this.#views.values()) {
      if (view.failed) {
        this.#paintAgain(view);
      }
    }
    this.#loadAgain([...this.#failedPages.keys()]);
  }

  #paintAgain(view: PageView): void {
    view.tryAgain();
    void this.#schedulePaint(view);
  }

  /** Fetches again the pages that failed to load. */
  #loadAgain(pageNumbers: readonly number[]): void {
    for (const pageNumber of pageNumbers) {
      const element = this.#failedPages.get(pageNumber)!;
      hidePageFailure(element);
      delete element.dataset.pageState;
      if (this.#column !== undefined) {
        this.#failedPages.delete(pageNumber);
      } else if (!this.#mounting.has(pageNumber)) {
        // The element stays among the failed ones until the page has loaded, so a zoom meanwhile still sizes it.
        this.#mount(this.#session!, pageNumber, element);
      }
    }
    this.#updateMounts();
    this.#updateBusy();
  }

  /** Lets go of a mounted page, or one being fetched, leaving its element as a placeholder. */
  #unmount(pageNumber: number): void {
    this.#mounting.delete(pageNumber);
    const view = this.#views.get(pageNumber);
    if (view !== undefined) {
      this.#views.delete(pageNumber);
      this.#controller!.detach(view);
      this.#paints.drop(view);
      view.dispose();
    }
  }

  /** Unmounts every page and empties the viewport, ending any gesture. Focus in a page moves to the viewport. */
  #clearPages(): void {
    const focused = this.ownerDocument.activeElement;
    if (focused !== this.#viewport && this.#viewport?.contains(focused)) {
      this.#viewport.focus({ preventScroll: true });
    }
    for (const pageNumber of [...this.#views.keys(), ...this.#mounting.keys()]) {
      this.#unmount(pageNumber);
    }
    this.#failedPages.clear();
    this.#column = undefined;
    this.#viewport?.replaceChildren();
    this.#updateCanvasBytes();
    this.#updateBusy();
  }

  /** Rebuilds the pages in the layout now chosen, keeping the current page. */
  async #changeLayout(): Promise<void> {
    const session = this.#session;
    if (session !== undefined && this.#showsPages) {
      this.#clearPages();
      this.#ahead.keepOnly([]);
      await this.#showPage(session, this.#pageNumber);
    }
  }

  /**
   * In the continuous layout, mounts the pages within a view's height of the view, nearest first, as far as the canvas
   * budget allows, and unmounts the rest. Pages in view, and one holding focus, always stay.
   */
  #updateMounts(): void {
    const column = this.#column;
    const session = this.#session;
    // While the viewer is hidden, nothing is laid out to measure, and every page keeps the state it had.
    if (column === undefined || session === undefined || this.#scale === undefined || !column.place()) {
      return;
    }
    const near = new Set(column.pagesInView(this.#viewport!.clientHeight).map(({ page }) => page));
    for (const pageNumber of [...this.#views.keys(), ...this.#mounting.keys()]) {
      if (!near.has(pageNumber) && !this.#holdsFocus(pageNumber)) {
        this.#unmount(pageNumber);
      }
    }
    for (const [pageNumber, element] of this.#failedPages) {
      if (!near.has(pageNumber) && !this.#holdsFocus(pageNumber)) {
        this.#failedPages.delete(pageNumber);
        hidePageFailure(element);
        delete element.dataset.pageState;
      }
    }
    // A zoom or a smaller budget can leave the pages out of view taking more than it allows.
    this.#makeRoom(0, -1, 0);
    const byDistance = [...near].map((pageNumber) => ({ pageNumber, distance: column.distanceFromView(pageNumber) }))
      .sort((first, second) => first.distance - second.distance);
    for (const { pageNumber, distance } of byDistance) {
      const view = this.#views.get(pageNumber);
      if (view !== undefined) {
        this.#paints.reprioritize(view, distance);
      } else if (!this.#mounting.has(pageNumber) && !this.#failedPages.has(pageNumber)) {
        const size = this.#sizeOf(session, pageNumber)!;
        const bytes = canvasBytesAt({ width: size.width * this.#scale, height: size.height * this.#scale }, this);
        if (this.#makeRoom(pageNumber, distance, bytes)) {
          this.#mount(session, pageNumber, column.pageElement(pageNumber), bytes);
        }
      }
    }
    this.#updateCanvasBytes();
    this.#updateBusy();
  }

  /**
   * Unmounts pages farther from the view than `distance`, farthest first, until a canvas of `needed` bytes fits the
   * canvas budget beside the rest. Returns false, unmounting nothing, when it can't fit and its page could be given up,
   * as a page out of view can. The single-page layout has only the pages it shows, which always get their canvases.
   */
  #makeRoom(pageNumber: number, distance: number, needed: number): boolean {
    const column = this.#column;
    if (column === undefined) {
      return true;
    }
    const pages: BudgetedPage[] = [];
    for (const view of this.#views.values()) {
      // A page's own canvas on show stays until the new one replaces it.
      const bytes = view.pageNumber === pageNumber ? view.canvasBytes : view.expectedCanvasBytes;
      pages.push(this.#budgeted(column, view.pageNumber, bytes));
    }
    for (const [mounting, { bytes }] of this.#mounting) {
      pages.push(this.#budgeted(column, mounting, bytes));
    }
    const { evict, fits } = pagesToEvict(pages, needed, distance, this.#options.canvasBudget);
    if (!fits && distance > 0 && !this.#holdsFocus(pageNumber)) {
      return false;
    }
    for (const evicted of evict) {
      this.#unmount(evicted);
    }
    return true;
  }

  #budgeted(column: PageColumn, pageNumber: number, bytes: number): BudgetedPage {
    const distance = column.distanceFromView(pageNumber);
    return { page: pageNumber, bytes, distance, kept: distance === 0 || this.#holdsFocus(pageNumber) };
  }

  /** Whether focus is on a page, or in it, which keeps the page mounted so keyboard users don't lose their place. */
  #holdsFocus(pageNumber: number): boolean {
    return this.#elementOf(pageNumber)?.contains(this.ownerDocument.activeElement) ?? false;
  }

  /**
   * Paints a page once the pages nearer the view have painted, making room for its canvas in the budget first. A page
   * out of view that can't fit is unmounted instead.
   */
  #schedulePaint(view: PageView): Promise<void> {
    const priority = this.#column?.distanceFromView(view.pageNumber) ?? 0;
    return this.#paints.schedule(view, priority, async () => {
      if (this.#views.get(view.pageNumber) !== view || view.painted || view.failed) {
        return;
      }
      try {
        const distance = this.#column?.distanceFromView(view.pageNumber) ?? 0;
        if (!this.#makeRoom(view.pageNumber, distance, view.nextCanvasBytes)) {
          this.#unmount(view.pageNumber);
          return;
        }
        this.#updateCanvasBytes();
        await view.paint();
      } catch (error) {
        // A failure that isn't the render's own, such as a canvas the browser refuses, fails the page the same way.
        if (this.#views.get(view.pageNumber) === view) {
          view.failPaint(error);
        } else {
          this.#emitError("render", error);
        }
      } finally {
        this.#updateCanvasBytes();
        this.#updateBusy();
      }
    });
  }

  /** Resolves once a page has painted, or once it can't, because it was unmounted or isn't being mounted. */
  #whenPainted(pageNumber: number): Promise<void> {
    const view = this.#views.get(pageNumber);
    if (view !== undefined) {
      return view.painted ? Promise.resolve() : this.#schedulePaint(view);
    }
    return this.#mounting.get(pageNumber)?.done ?? Promise.resolve();
  }

  /** Resolves once the current page, and the one beside it in a spread, have painted or can't. */
  async #whenSpreadPainted(): Promise<void> {
    await Promise.all(this.#spreadWith(this.#pageNumber).map((page) => this.#whenPainted(page)));
  }

  /** The page under a point, if it belongs to this viewer. */
  #pageAt(target: EventTarget | null): HTMLElement | undefined {
    const page = target instanceof windowOf(this).Element ? target.closest<HTMLElement>(".tb-pdf-page") : null;
    return page !== null && this.contains(page) ? page : undefined;
  }

  /** The space region rectangles are measured in. Display space is just a page that isn't rotated any further. */
  #regionGeometry(page: EnginePage, viewRotation: Rotation): PageGeometry {
    return this.#options.coordinates === "display"
      ? { ...page.cssSize(1, viewRotation), rotation: 0 }
      : page.geometry(viewRotation);
  }

  #viewGeometry(session: DocumentSession, view: PageView): PageGeometry {
    return this.#regionGeometry(view.page, session.viewRotation(view.page, view.pageNumber, this.#rotation));
  }

  /** How a mounted page is displayed at a zoom. */
  #display(view: PageView, scale: number): PageDisplay {
    return this.#displayOf(view.page, view.pageNumber, scale);
  }

  /** How a page is displayed at a zoom, whether or not it's mounted. */
  #displayOf(page: EnginePage, pageNumber: number, scale: number): PageDisplay {
    const session = this.#session!;
    const viewRotation = session.viewRotation(page, pageNumber, this.#rotation);
    const geometry = this.#regionGeometry(page, viewRotation);
    return { scale, viewRotation, geometry, pixelRatio: this.#pixelRatio!, hideFormFields: this.#options.hideFormFields,
      colors: this.#colors, layers: session.layerChanges };
  }

  /** The space regions on a page are measured in, whether or not the page is mounted. */
  async #geometryOfPage(pageNumber: number): Promise<PageGeometry> {
    const view = this.#views.get(pageNumber);
    if (view !== undefined) {
      return view.regions.geometry;
    }
    const session = await this.#requireSession();
    const page = await session.getPage(pageNumber);
    try {
      return this.#regionGeometry(page, session.viewRotation(page, pageNumber, this.#rotation));
    } finally {
      page.release();
    }
  }

  #requireRegion(id: string): PageRegion {
    const region = this.#store.get(id);
    if (region === undefined) {
      throw new Error(`No region with id "${id}" exists.`);
    }
    return region;
  }

  /** The mounted page that shows a region, if any does. */
  #viewShowing(id: string): PageView | undefined {
    for (const view of this.#views.values()) {
      if (view.regions.shows(id)) {
        return view;
      }
    }
    return undefined;
  }

  /**
   * Sets data-busy while a document is loading, a page turn is under way, a page is being fetched to mount or is
   * rendering or extracting its text, or a search is reading the pages, so it's absent exactly when the viewer is idle.
   */
  #updateBusy(): void {
    let busy = this.dataset.documentState === "loading" || this.#turns > 0 || this.#mounting.size > 0
      || this.dataset.searchState === "pending";
    for (const view of this.#views.values()) {
      busy ||= view.busy;
    }
    this.toggleAttribute("data-busy", busy);
  }

  #updateCanvasBytes(): void {
    this.dataset.canvasBytes = String(this.#viewCanvasBytes() + this.#ahead.canvasBytes);
    const ahead = this.#ahead.painted;
    if (ahead.length > 0) {
      this.dataset.pagesAhead = ahead.join(" ");
    } else {
      delete this.dataset.pagesAhead;
    }
  }

  /** The bytes the mounted pages' canvases hold. */
  #viewCanvasBytes(): number {
    let bytes = 0;
    for (const view of this.#views.values()) {
      bytes += view.canvasBytes;
    }
    return bytes;
  }

  /** The chosen tool is kept while the viewer is read-only, for when that ends. */
  #applyTool(): void {
    this.#controller?.setTool(this.#tool, this.#drawDefaults, this.#readOnly);
  }

  /** Lays the pages out again, and resolves once the current page or spread has painted. */
  async #relayout(): Promise<void> {
    if (this.#applyLayout()) {
      this.#updateMounts();
      await this.#whenSpreadPainted();
      // Only once the page shown has painted, since a turn meanwhile replaces it and paints ahead for its own page.
      if (this.#views.get(this.#pageNumber)?.painted) {
        this.#prepareNeighbors();
      }
    }
  }

  /**
   * In the single-page layout, fetches the pages or spreads before and after the one shown and paints them off screen,
   * as far as the canvas budget allows, so a turn to either shows at once.
   */
  #prepareNeighbors(): void {
    const session = this.#session;
    if (session === undefined || this.#options.layout !== "single-page") {
      this.#ahead.keepOnly([]);
      return;
    }
    const shown = this.#spreadWith(this.#pageNumber);
    const neighbors = [shown[0]! - 1, shown.at(-1)! + 1].filter((pageNumber) => pageNumber >= 1
      && pageNumber <= session.pageCount).flatMap((pageNumber) => this.#spreadWith(pageNumber));
    this.#ahead.keepOnly(neighbors);
    for (const pageNumber of neighbors) {
      this.#ahead.prepare(pageNumber, () => session.getPage(pageNumber), this.ownerDocument, (page) => {
        const scale = session === this.#session ? this.#resolveScale(this.#sizeToFit(session, pageNumber)) : undefined;
        if (scale === undefined) {
          return undefined;
        }
        const display = this.#displayOf(page, pageNumber, scale);
        const bytes = canvasBytesAt(page.cssSize(scale, display.viewRotation), this);
        const held = this.#viewCanvasBytes() + this.#ahead.canvasBytesBesides(pageNumber);
        return held + bytes <= this.#options.canvasBudget ? display : undefined;
      });
    }
  }

  /**
   * Works out the zoom from the current page, sizes every page at it, and shows each mounted page at it, scheduling
   * those that changed to paint. Returns false when there's no size to fit yet.
   */
  #applyLayout(): boolean {
    const session = this.#session;
    if (session === undefined || !this.#showsPages) {
      return false;
    }
    const scale = this.#resolveScale(this.#sizeToFit(session, this.#pageNumber));
    if (scale === undefined) {
      // There's no size to fit yet, usually because the viewer is hidden, so the resize observer renders it once there
      // is. Observing again forgets the last size, because hiding and showing within one frame would otherwise look
      // like no change. That only works at no size at all: anything else would count as a change and fire again every
      // frame.
      for (const view of this.#views.values()) {
        view.markPending();
      }
      if (this.#viewport!.clientWidth === 0 && this.#viewport!.clientHeight === 0) {
        this.#resizeObserver!.unobserve(this.#viewport!);
        this.#resizeObserver!.observe(this.#viewport!);
      }
      return false;
    }
    this.#scale = scale;
    this.dataset.zoom = String(scale);
    const mode = typeof this.#zoom === "string" ? this.#zoom : null;
    if (this.#reportedZoom !== `${scale} ${mode}`) {
      this.#reportedZoom = `${scale} ${mode}`;
      this.#emit("tb-pdf-zoom-change", { zoom: scale, mode });
    }
    const resize = () => {
      if (this.#column !== undefined) {
        const sizes = Array.from({ length: session.pageCount },
          (_, index) => session.displaySize(index + 1, this.#rotation));
        this.#column.layout(scale, sizes, session.displaySize(this.#fallbackPage, this.#rotation)!);
      } else {
        for (const [pageNumber, element] of this.#failedPages) {
          const { width, height } = this.#sizeOf(session, pageNumber)!;
          Object.assign(element.style, { width: `${width * scale}px`, height: `${height * scale}px` });
        }
      }
      for (const view of this.#views.values()) {
        view.show(this.#display(view, scale));
      }
    };
    const current = this.#column?.pageElement(this.#pageNumber) ?? this.#elementOf(this.#pageNumber);
    if (current !== undefined && this.#paired(session)) {
      keepAcross(this.#viewport!, current, resize);
    } else {
      resize();
    }
    for (const view of this.#views.values()) {
      if (!view.painted) {
        void this.#schedulePaint(view);
      }
    }
    return true;
  }

  /**
   * The size at zoom 1 that a fit zoom fits for a page: its own, or its spread's. One with no page beside it counts as
   * half a spread, so a cover is as big as the pages after it.
   */
  #sizeToFit(session: DocumentSession, pageNumber: number): Size {
    const own = this.#sizeOf(session, pageNumber)!;
    if (!this.#paired(session)) {
      return own;
    }
    const other = this.#spreadWith(pageNumber).find((each) => each !== pageNumber);
    const beside = other === undefined ? own : session.displaySize(other, this.#rotation) ?? own;
    return { width: own.width + beside.width, height: Math.max(own.height, beside.height) };
  }

  /** Returns undefined if the pages should fit a size the viewer doesn't have yet, which usually means it's hidden. */
  #resolveScale(pageSize: Size): number | undefined {
    if (typeof this.#zoom === "number") {
      return this.#zoom;
    }
    const viewport = this.#viewport!;
    const style = getComputedStyle(viewport);
    const spread = viewport.querySelector(".tb-pdf-spread");
    const gap = spread === null ? 0 : parseFloat(getComputedStyle(spread).columnGap);
    const width = viewport.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight) - gap;
    const height = viewport.clientHeight - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom);
    if (width <= 0 || (this.#zoom === "fit-page" && height <= 0)) {
      return undefined;
    }
    return fitScale(this.#zoom, pageSize, { width, height });
  }

  #onResize(): void {
    // While the viewer was hidden, the color probe ran no transition.
    this.#updateColors();
    // Hiding the viewer resets its scrolling, so the column notes it's out of place, to go back once it's shown. The
    // single-page layout only goes back to the current page of the pair.
    this.#column?.place();
    const hidden = this.#viewport!.clientWidth === 0;
    const current = this.#elementOf(this.#pageNumber);
    if (this.#hidden && !hidden && this.#column === undefined && current !== undefined) {
      scrollAcrossTo(this.#viewport!, current);
    }
    this.#hidden = hidden;
    if (typeof this.#zoom !== "number") {
      void this.#relayout();
    } else {
      this.#updateMounts();
    }
    this.#showDetailsLater();
  }

  /** Once scrolling has rested, gives the pages the parts of them in view, as #showDetails does. */
  #showDetailsLater(): void {
    clearTimeout(this.#detailWait);
    this.#detailWait = setTimeout(() => this.#showDetails(), detailRest);
  }

  /** Gives each mounted page the part of it in view, for a sharper canvas there. */
  #showDetails(): void {
    const view = this.#viewport!.getBoundingClientRect();
    for (const page of this.#views.values()) {
      const box = page.element.getBoundingClientRect();
      const left = Math.max(view.left, box.left);
      const top = Math.max(view.top, box.top);
      const right = Math.min(view.right, box.right);
      const bottom = Math.min(view.bottom, box.bottom);
      void page.showDetail(right > left && bottom > top
        ? { x: left - box.left, y: top - box.top, width: right - left, height: bottom - top } : undefined);
    }
  }

  #onScroll(): void {
    this.#showDetailsLater();
    if (this.#column !== undefined && this.#scrollFrame === undefined) {
      this.#scrollFrame = windowOf(this).requestAnimationFrame(() => this.#onScrollFrame());
    }
  }

  #onScrollFrame(): void {
    this.#scrollFrame = undefined;
    this.#followScroll(true);
  }

  /**
   * Catches up with scrolling: the current page becomes the one taking up most of the view, unless it's still all in
   * view, and pages mount and unmount. A page that becomes current is announced at once, or with announceLater, once
   * scrolling has rested on it.
   */
  #followScroll(announceLater: boolean): void {
    const column = this.#column;
    // Scrolling that a hidden viewer resets isn't the user's.
    if (column === undefined || !column.place()) {
      return;
    }
    column.remember();
    const inView = column.pagesInView();
    const current = inView.find(({ page }) => page === this.#pageNumber);
    if (inView.length > 0 && !current?.whole) {
      const most = inView.reduce((first, other) => other.visibleHeight > first.visibleHeight ? other : first);
      // The pages of a spread often take up equal room, so the current one stays unless another takes up more.
      if (most.visibleHeight > (current?.visibleHeight ?? -1)) {
        this.#setCurrentPage(most.page, true);
        this.#pageChanged(most.page, announceLater);
      }
    }
    this.#updateMounts();
  }

  /** Zooms around the pointer, so whatever is under it stays there. */
  #onWheel(event: WheelEvent): void {
    const element = this.#pageAt(event.target) ?? this.#elementOf(this.#pageNumber);
    if (!event.ctrlKey || !this.#options.wheelZoom || element === undefined) {
      return;
    }
    event.preventDefault();
    if (this.#scale === undefined) {
      return;
    }
    const { x, y } = fractionsOf(element, event.clientX, event.clientY);
    const zoom = this.#scale * Math.exp(-event.deltaY * wheelZoomRate);
    this.#zoomHolding(element, x, y, event.clientX, event.clientY, zoom);
    // One turn of the wheel sends many events, so a gesture is reported once, when the wheel rests.
    clearTimeout(this.#wheelZoomEnd);
    this.#wheelZoomEnd = setTimeout(() => this.#emit("tb-pdf-wheel-zoom", { zoom: this.#scale! }), wheelZoomRest);
  }

  /**
   * Two fingers zoom by pinching, around the point between them, and scroll as that point moves, so what they touched
   * stays under them. A pinch ends once the screen no longer has exactly two fingers on it, and if it zoomed, it's
   * reported as the wheel's zoom is; two fingers on it again start a new pinch.
   */
  #onTouch(event: TouchEvent): void {
    const [first, second] = event.touches;
    if (event.touches.length !== 2 || !this.#options.wheelZoom || this.#scale === undefined) {
      // Only a pinch that zoomed is reported, not one whose fingers only scrolled.
      if (this.#pinch !== undefined && this.#scale !== undefined && this.#scale !== this.#pinch.zoom) {
        this.#emit("tb-pdf-wheel-zoom", { zoom: this.#scale });
      }
      this.#pinch = undefined;
      return;
    }
    event.preventDefault();
    const x = (first!.clientX + second!.clientX) / 2;
    const y = (first!.clientY + second!.clientY) / 2;
    const distance = Math.hypot(first!.clientX - second!.clientX, first!.clientY - second!.clientY);
    if (this.#pinch === undefined || event.type === "touchstart") {
      const element = this.#pageAt(first!.target) ?? this.#elementOf(this.#pageNumber);
      if (element !== undefined && distance > 0) {
        // A press the first finger started gives way to the pinch.
        this.#controller?.cancelPress();
        const fractions = fractionsOf(element, x, y);
        this.#pinch = { element, fractionX: fractions.x, fractionY: fractions.y, zoom: this.#scale, distance,
          zooming: false };
      }
      return;
    }
    const pinch = this.#pinch;
    // Fingers never keep quite the same gap, so a change under `pinchSlop` only scrolls. Past it, zoom is measured
    // from the slop's edge, so it doesn't jump.
    if (!pinch.zooming && Math.abs(distance - pinch.distance) > pinchSlop) {
      pinch.zooming = true;
      pinch.distance += Math.sign(distance - pinch.distance) * pinchSlop;
    }
    const zoom = pinch.zooming ? pinch.zoom * distance / pinch.distance : pinch.zoom;
    this.#zoomHolding(pinch.element, pinch.fractionX, pinch.fractionY, x, y, zoom);
  }

  /** Zooms, then scrolls so that the point of the page at the fractions of its size comes to the client position. */
  #zoomHolding(element: HTMLElement, fractionX: number, fractionY: number, clientX: number, clientY: number,
    zoom: number): void {
    void this.setZoom(zoom);
    const after = element.getBoundingClientRect();
    this.#viewport!.scrollLeft += after.left + fractionX * after.width - clientX;
    this.#viewport!.scrollTop += after.top + fractionY * after.height - clientY;
  }

  /** Brings the mounted pages up to date before listeners hear of the change. */
  #onRegionsChanged(change: RegionsChanged): void {
    this.dataset.lastChange = String(change.sequence);
    const changed = [...change.added, ...change.removed, ...change.updated.map((update) => update.region)];
    const ids = changed.map(({ id }) => id);
    for (const view of this.#views.values()) {
      view.regions.syncRegions(ids);
    }
    this.#controller?.regionsChanged();
    this.#emit("tb-pdf-regions-changed", change);
  }

  #onSelectionChanged(change: SelectionChanged): void {
    this.dataset.selectedRegion = change.primaryId ?? "";
    for (const view of this.#views.values()) {
      view.regions.syncSelection();
    }
    this.#emit("tb-pdf-selection-change", change);
  }

  /**
   * Asks listeners whether the user may delete a region. One that cancels the event takes the decision over, and
   * removes the region itself if it agrees. Otherwise the region is removed at once, as the user's change.
   */
  #onDeleteRequested(id: string): void {
    if (this.#emit("tb-pdf-delete-requested", { region: this.#requireRegion(id) }, true)) {
      this.#store.remove(id, "user");
    }
  }

  /**
   * Shows the draft, then asks listeners what becomes of it. One that cancels the event keeps it as a draft, and
   * commits or discards it later. Otherwise it's committed at once.
   */
  #onDraftAdded(draft: PageRegion): void {
    this.#syncDrafts();
    if (this.#emit("tb-pdf-region-drawn", { region: draft }, true)) {
      this.#store.commitDraft(draft.id);
    }
  }

  /** Listens on the document, so a press anywhere outside the viewer can clear the selection. */
  #listenForOutsidePresses(): void {
    this.#outsidePressListener?.abort();
    this.#outsidePressListener = new AbortController();
    this.ownerDocument.addEventListener("pointerdown", (event) => {
      if (this.#options.clearSelectionOnOutsidePress && !this.#readOnly && event.button === 0
        && !event.composedPath().includes(this)) {
        this.#store.select([], "user");
      }
    }, { signal: this.#outsidePressListener.signal });
  }

  /**
   * Updates the shown drafts, and selects a committed draft when selectOnCreate is on. The application may have
   * committed it as hidden or unselectable, and then it isn't selected.
   */
  #onDraftResolved(id: string, committed: boolean): void {
    this.#syncDrafts();
    const region = this.#store.get(id);
    if (committed && this.#options.selectOnCreate && region?.selectable && !region.hidden && !region.decorative) {
      this.#store.select([id], "user");
    }
  }

  #syncDrafts(): void {
    for (const view of this.#views.values()) {
      view.regions.syncDrafts();
    }
  }

  /** Runs searches and moves between matches one at a time, so each finds the one before it done. */
  #queueSearch<Result>(work: () => Promise<Result>): Promise<Result> {
    const run = this.#searchQueue.then(work);
    this.#searchQueue = run.catch(() => {});
    return run;
  }

  /** Resolves with undefined if the search is replaced or ended before it finishes. */
  async #runSearch(query: string, options: SearchOptions, signal: AbortSignal): Promise<SearchResult | undefined> {
    const matcher = createMatcher(query, options);
    if (matcher === undefined) {
      this.#endSearch();
      return noSearch;
    }
    const session = await this.#openedSession();
    // The document may have closed while this waited, which also ended the search.
    if (signal.aborted) {
      return undefined;
    }
    if (session === undefined) {
      throw new Error("No document is open.");
    }
    this.#resetSearch();
    this.dataset.searchState = "pending";
    this.#updateBusy();
    const matches = await findInPages(session.pageCount, (page) => session.pageText(page), matcher, signal,
      (error) => this.#emitError("page", error));
    if (matches === undefined) {
      return undefined;
    }
    const search = this.#search = new DocumentSearch(query, matches);
    search.startAt(this.#pageNumber);
    return await this.#showMatch(session, search, signal) ? this.#searchResult! : undefined;
  }

  async #moveTo(change: (search: DocumentSearch) => void): Promise<SearchResult> {
    const search = this.#search;
    const session = this.#session;
    if (search !== undefined && session !== undefined) {
      change(search);
      await this.#showMatch(session, search);
    }
    return this.#searchResult ?? noSearch;
  }

  /**
   * Highlights the matches on the mounted pages, then turns or scrolls to the current one, and reports and announces
   * the result. Returns false if the search was ended or replaced meanwhile.
   */
  async #showMatch(session: DocumentSession, search: DocumentSearch, signal?: AbortSignal): Promise<boolean> {
    this.#highlightMatches();
    const match = search.current;
    if (match !== undefined) {
      if (this.#needsTurnTo(match.page)) {
        await this.goToPage(match.page);
      }
      if (search === this.#search) {
        await this.#whenPainted(match.page);
        await this.#views.get(match.page)?.whenTextSettled();
      }
      if (search !== this.#search || session !== this.#session || signal?.aborted) {
        return false;
      }
      const mark = this.#views.get(match.page)?.element.querySelector(".tb-pdf-match[data-current]");
      if (mark != null) {
        this.#reveal(mark);
      }
    }
    const result = this.#searchResult = search.result;
    this.dataset.searchState = "ready";
    this.dataset.searchIndex = String(result.index);
    this.dataset.searchTotal = String(result.total);
    this.#updateBusy();
    this.#emitSearchChange(result);
    this.announce(describeResult(result, this.#labels));
    return true;
  }

  #emitSearchChange(result: SearchResult): void {
    this.dataset.searchChanges = String(++this.#searchChanges);
    this.#emit("tb-pdf-search-change", result);
  }

  #highlightMatches(): void {
    for (const view of this.#views.values()) {
      view.showMatches(this.#search?.matchesOn(view.pageNumber) ?? []);
    }
  }

  /** Scrolls the viewport alone, leaving the application's page where it is, to center an element not all in view. */
  #reveal(element: Element): void {
    const viewport = this.#viewport!;
    const view = viewport.getBoundingClientRect();
    const box = element.getBoundingClientRect();
    const right = view.left + viewport.clientWidth;
    const bottom = view.top + viewport.clientHeight;
    if (box.left < view.left || box.right > right) {
      viewport.scrollLeft += (box.left + box.right - view.left - right) / 2;
    }
    if (box.top < view.top || box.bottom > bottom) {
      viewport.scrollTop += (box.top + box.bottom - view.top - bottom) / 2;
    }
    // The page that becomes current is announced now, so the match's announcement replaces it rather than following it.
    this.#followScroll(false);
  }

  /** Forgets the search and removes its highlights. Returns whether there was a search. */
  #resetSearch(): boolean {
    const searching = this.dataset.searchState !== undefined;
    this.#search = undefined;
    this.#searchResult = null;
    delete this.dataset.searchState;
    delete this.dataset.searchIndex;
    delete this.dataset.searchTotal;
    this.#highlightMatches();
    this.#updateBusy();
    return searching;
  }

  /** Ends the search, and tells listeners if there was one. */
  #endSearch(): void {
    if (this.#resetSearch()) {
      this.#emitSearchChange(noSearch);
    }
  }

  async #closeDocument(): Promise<void> {
    this.#navigation = undefined;
    this.#searchAbort?.abort();
    this.#latestSearch = Promise.resolve(noSearch);
    this.#endSearch();
    clearTimeout(this.#pageAnnouncement);
    clearTimeout(this.#wheelZoomEnd);
    clearTimeout(this.#detailWait);
    this.#pinch = undefined;
    if (this.#scrollFrame !== undefined) {
      windowOf(this).cancelAnimationFrame(this.#scrollFrame);
      this.#scrollFrame = undefined;
    }
    this.#clearPages();
    this.#ahead.keepOnly([]);
    this.#store.clear("api");
    this.#printStop?.abort();
    for (const thumbnail of this.#thumbnails.values()) {
      thumbnail.then(URL.revokeObjectURL, () => {});
    }
    this.#thumbnails.clear();
    const closing = this.#session;
    this.#session = undefined;
    this.#scale = undefined;
    this.#reportedZoom = undefined;
    delete this.dataset.pageCount;
    delete this.dataset.readingDirection;
    delete this.dataset.currentPage;
    delete this.dataset.zoom;
    await closing?.destroy();
  }

  /** The open document, after waiting for one being opened, so a command sent while it loads applies to it. */
  async #openedSession(): Promise<DocumentSession | undefined> {
    if (this.#session === undefined) {
      await this.#opening;
    }
    return this.#session;
  }

  async #requireSession(): Promise<DocumentSession> {
    const session = await this.#openedSession();
    if (session === undefined) {
      throw new Error("No document is open.");
    }
    return session;
  }

  #setDocumentState(state: "idle" | "loading" | "ready" | "error"): void {
    this.dataset.documentState = state;
    if (state !== "error") {
      delete this.dataset.errorCode;
    }
    this.#updateBusy();
  }

  #fail(error: unknown): void {
    const code = error instanceof DocumentError ? error.code : "unknown";
    this.#setDocumentState("error");
    this.dataset.errorCode = code;
    this.#emit("tb-pdf-error", { code, message: errorMessage(error), documentFailed: true });
  }

  /** Tells screen reader users that a page couldn't be shown, if it's the current one. */
  #announceFailed(pageNumber: number): void {
    if (pageNumber === this.#pageNumber) {
      this.announce(formatLabel(this.#labels.pageFailed, pageNumber));
    }
  }

  #emitError(code: "render" | "page", error: unknown): void {
    this.#emit("tb-pdf-error", { code, message: errorMessage(error), documentFailed: false });
  }

  /**
   * Tells screen readers where a key moved a region, or what size it resized it to, in the coordinates the viewer is
   * set to use.
   */
  #announceEdit(id: string, rect: Rect, resized: boolean): void {
    this.#announceRect(this.#viewShowing(id)?.regions.nameOf(id) ?? id, rect, resized);
  }

  #announceRect(name: string, { x, y, width, height }: Rect, resized: boolean): void {
    this.announce(resized
      ? formatLabel(this.#labels.regionResized, name, formatNumber(width), formatNumber(height))
      : formatLabel(this.#labels.regionMoved, name, formatNumber(x), formatNumber(y)));
  }

  /** Returns false if the event could be canceled and a listener canceled it. */
  #emit<Type extends keyof TbPdfEventMap>(type: Type, detail: TbPdfEventMap[Type], cancelable = false): boolean {
    return this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, cancelable }));
  }
}

function toolOptions({ keyboardEditing, keyboardStep, keyboardLargeStep, keyboardMoveModifier,
  keyboardLargeStepModifier, selectOnFocus, roundCoordinates, drawOverRegions, clickEditing }: ResolvedOptions):
  ToolOptions {
  return { keyboardEditing, keyboardStep, keyboardLargeStep, keyboardMoveModifier, keyboardLargeStepModifier,
    selectOnFocus, roundCoordinates, drawOverRegions, clickEditing };
}

/** A coordinate as a screen reader should read it: to one decimal place at most. */
function formatNumber(value: number): string {
  return String(Math.round(value * 10) / 10);
}

/** Where a client position is on an element, as fractions of its width and height. */
function fractionsOf(element: Element, clientX: number, clientY: number): { x: number; y: number } {
  const { left, top, width, height } = element.getBoundingClientRect();
  return { x: (clientX - left) / width, y: (clientY - top) / height };
}

function clampPage(page: number, pageCount: number): number {
  return Math.min(Math.max(Math.trunc(page), 1), pageCount);
}

/** A document's own file name: the one its source gives, a URL's last segment or a chosen file's name, ending in .pdf. */
function nameOf(source: DocumentSource, baseUri: string): string {
  if (source.kind === "url" && source.fileName) {
    return source.fileName;
  }
  let name = "";
  try {
    const url = source.kind === "url" ? new URL(source.url, baseUri) : undefined;
    name = url !== undefined && /^https?:$/.test(url.protocol)
      ? decodeURIComponent(url.pathname.split("/").pop() ?? "")
      : source.kind === "file" && source.file instanceof File ? source.file.name : "";
  } catch {
    // A URL that doesn't parse, or has a malformed escape, keeps the default name; opening it reports the problem.
  }
  return name === "" ? "document.pdf" : /\.pdf$/i.test(name) ? name : `${name}.pdf`;
}

/**
 * Draws a page at a width and at the rotation set for it, or else as the document has it, sharp at the screen's pixel
 * ratio, and returns it as an object URL. The canvas is made in the viewer's document, so the ratio is that of the
 * viewer's window.
 */
async function drawThumbnail(owner: Document, session: DocumentSession, pageNumber: number, width: number,
  setRotation: Rotation | null, options: CanvasOptions): Promise<string> {
  const page = await session.getPage(pageNumber);
  const canvas = owner.createElement("canvas");
  try {
    const rotation = setRotation === null ? 0 : normalizeRotation(setRotation - page.geometry(0).rotation);
    const scale = width / page.cssSize(1, rotation).width;
    await page.renderCanvas(canvas, scale, rotation, options).done;
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve));
    if (blob === null) {
      throw new Error(`The browser couldn't make an image of page ${pageNumber}.`);
    }
    return URL.createObjectURL(blob);
  } finally {
    page.release();
    canvas.width = 0;
    canvas.height = 0;
  }
}
