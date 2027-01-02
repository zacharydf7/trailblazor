import type { DocumentSource } from "./engine.js";
import type { RegionDrawn, PageInfo, TbPdfEventMap } from "./events.js";
import { errorMessage } from "./events.js";
import type { ChangeOrigin, RegionBatch, RegionStyle, RegionUpdate, PageRegion } from "./region-store.js";
import type { SearchOptions, SearchResult } from "./search.js";
import type { DrawDefaults, ViewerTool } from "./tool.js";
import type { PdfViewerElement } from "./viewer-element.js";
import type { ViewerLabels } from "./labels.js";
import type { PageSpread } from "./spreads.js";
import type { PageColorsMode, PageLayout, ViewerOptions, ZoomSetting } from "./viewer-options.js";

/** The part of Blazor's DotNetObjectReference this module needs. */
interface DotNetReference {
  invokeMethodAsync(method: string, ...args: unknown[]): Promise<unknown>;
}

/** Blazor's InputFile keeps each chosen file on its input, under the name and size it reports to .NET. */
type BlazorFileInput = HTMLInputElement & {
  _blazorFilesById?: Record<string, { name: string; size: number; blob: File }>;
};

type BlazorSource =
  | DocumentSource
  | { kind: "file-input"; input: HTMLInputElement }
  | { kind: "browser-file"; input: BlazorFileInput; name: string; size: number; lastModified: number };

/**
 * Which frequent notifications .NET has handlers for. Each region change is one message, so an application that
 * replaces its regions one at a time, for example on every page turn, would otherwise fill the circuit with messages
 * nothing reads. .NET sends them again whenever its handlers change.
 */
export interface ViewerSubscriptions {
  regions: boolean;
  selection: boolean;
  /** Whether .NET decides what becomes of each region the user draws. Without that, a drawn region is added at once. */
  drawn: boolean;
  /** Whether .NET decides on each region the user asks to delete. Without that, the region is removed at once. */
  deleteRequested: boolean;
  /** Whether .NET counts each zoom the user makes with Ctrl and the wheel. */
  wheelZoom: boolean;
  /** Whether .NET asks for a document's password. Without that, a document that needs one fails. */
  password: boolean;
}

/**
 * What .NET hears of in one message: the region changes the user made since the last message, and the selection as it
 * now stands. The sequence is that of the latest change either part reports.
 */
interface ChangesNotification {
  sequence: number;
  regions: { added: PageRegion[]; updated: RegionUpdate[]; removed: PageRegion[] } | null;
  selection: { origin: ChangeOrigin; primaryId: string | null; count: number } | null;
}

/**
 * A value as UTF-8 JSON, which .NET reads as a stream. Sent as an ordinary answer, one whose size depends on the
 * document, such as its outline, could exceed the hub's message size limit and close the circuit.
 */
const toJsonBytes = (value: unknown): Uint8Array => new TextEncoder().encode(JSON.stringify(value));

/** The .NET side of a viewer. Only state and commands pass through, except when .NET asks for the document's bytes. */
export class ViewerBridge {
  readonly #host: PdfViewerElement;
  /** The file each input last gave, for opening its source again once the input is cleared. */
  readonly #filesRead = new WeakMap<HTMLInputElement, File>();
  /** What fills the screen: the whole component, with its toolbar and side panel. */
  readonly #root: Element;
  /** Answers the password question .NET is showing, once the user does. */
  #passwordAnswer: ((password: string | null) => void) | undefined;
  readonly #dotNet: DotNetReference;
  readonly #abort = new AbortController();
  #subscriptions: ViewerSubscriptions;
  /** Changes waiting to go to .NET together, once the task that made them has finished. */
  #pending: ChangesNotification | undefined;
  /** The drafts whose handlers .NET is still running. */
  readonly #heldDrafts = new Set<string>();
  /**
   * The sequence of the latest selection change, whether or not .NET subscribed to it, so .NET can tell which reports
   * came before a selection it asked for.
   */
  #selectionSequence = 0;

  constructor(host: PdfViewerElement, dotNet: DotNetReference, subscriptions: ViewerSubscriptions) {
    this.#host = host;
    this.#root = host.closest(".tb-pdf-root") ?? host;
    this.#dotNet = dotNet;
    this.#subscriptions = subscriptions;
    this.#providePasswords(subscriptions.password);
    const { signal } = this.#abort;
    // Each event's detail goes to .NET unchanged, as the one argument of the method named here.
    const forward = (type: keyof TbPdfEventMap, method: string) =>
      host.addEventListener(type, (event) => this.#notify(method, event.detail), { signal });

    // This one goes without its page labels, which in a long document could exceed the hub's message size limit. .NET
    // asks for a page's label with getPageInfo. It carries the page shown first, so .NET needn't work it out.
    host.addEventListener("tb-pdf-document-loaded", ({ detail: { pageCount, loadedWholeSize } }) =>
      this.#notify("NotifyDocumentLoaded", { pageCount, page: host.currentPage, loadedWholeSize }), { signal });
    forward("tb-pdf-page-change", "NotifyPageChanged");
    host.addEventListener("tb-pdf-page-change", ({ detail: { page } }) => this.#showInPagesTab(page), { signal });
    forward("tb-pdf-error", "NotifyError");
    forward("tb-pdf-search-change", "NotifySearchChanged");
    forward("tb-pdf-zoom-change", "NotifyZoomChanged");
    forward("tb-pdf-page-colors-change", "NotifyPageColorsChanged");
    host.addEventListener("tb-pdf-pixel-ratio-change", () => this.#notify("NotifyPixelRatioChanged"), { signal });
    host.addEventListener("tb-pdf-layers-change", () => this.#notify("NotifyLayersChanged"), { signal });
    host.dataset.fullScreen = "false";
    this.#root.addEventListener("fullscreenchange", (event) => {
      // The event bubbles, so it can be about an element inside the viewer.
      if (event.target === this.#root) {
        this.#followFullScreen();
      }
    }, { signal });
    // An element that leaves its window stops filling the screen without hearing of it.
    host.setMoveListener(() => this.#followFullScreen());
    host.setRecoveryListener(() => void this.#notify("NotifyRecovered"));
    // Safari on iPhone fills the screen with videos only, and a page can forbid it in its frames.
    if (!host.ownerDocument.fullscreenEnabled) {
      void this.#notify("NotifyFullScreenUnavailable");
    }
    host.addEventListener("tb-pdf-wheel-zoom", () => {
      if (this.#subscriptions.wheelZoom) {
        void this.#notify("NotifyWheelZoom");
      }
    }, { signal });
    host.addEventListener("tb-pdf-region-drawn", (event) => {
      if (this.#subscriptions.drawn) {
        event.preventDefault();
        this.#hold(event.detail);
      }
    }, { signal });
    host.addEventListener("tb-pdf-delete-requested", (event) => {
      if (this.#subscriptions.deleteRequested) {
        event.preventDefault();
        void this.#notify("NotifyDeleteRequested", event.detail);
      }
    }, { signal });
    // .NET hears only of the region changes the user made. It made the others itself, and a whole document's regions
    // could exceed the hub's message size limit.
    host.addEventListener("tb-pdf-regions-changed", ({ detail: { sequence, origin, added, updated, removed } }) => {
      if (origin === "user" && this.#subscriptions.regions) {
        const regions = this.#pendingChanges(sequence).regions ??= { added: [], updated: [], removed: [] };
        regions.added.push(...added);
        regions.updated.push(...updated);
        regions.removed.push(...removed);
      }
    }, { signal });
    // The ids are left out for the same reason as the page labels: any number of regions can be selected. .NET gets
    // their count, and asks for the ids with getSelectedRegionIds.
    host.addEventListener("tb-pdf-selection-change", ({ detail: { sequence, origin, primaryId, ids } }) => {
      this.#selectionSequence = sequence;
      if (this.#subscriptions.selection) {
        this.#pendingChanges(sequence).selection = { origin, primaryId, count: ids.length };
      }
    }, { signal });
  }

  /**
   * Scrolls the Pages tab's list until a page's thumbnail is fully in view, unless the pointer or keyboard focus is on
   * the list. The list draws only the rows near its view, but every row is the same height, so the position of any row
   * can be worked out from one of them.
   */
  #showInPagesTab(page: number): void {
    const thumbnail = this.#root.querySelector<HTMLElement>("[data-part=side-panel] [data-part=thumbnail]");
    const list = thumbnail?.closest("[role=feed]");
    if (thumbnail === null || list == null || list.matches(":hover, :has(:focus-visible)")) {
      return;
    }
    const view = list.getBoundingClientRect();
    const row = thumbnail.closest("[data-part=item]")!.getBoundingClientRect();
    const top = row.top + (page - Number(thumbnail.dataset.pageNumber)) * row.height;
    if (top < view.top) {
      list.scrollTop += top - view.top;
    } else if (top + row.height > view.bottom) {
      list.scrollTop += top + row.height - view.bottom;
    }
  }

  subscribe = (subscriptions: ViewerSubscriptions): void => {
    this.#subscriptions = subscriptions;
    this.#providePasswords(subscriptions.password);
  };

  /** Tries a password for the document that asked for one. */
  submitPassword = (password: string): void => this.#answerPassword(password);

  /** Gives up the document that asked for a password, which then fails with password-required. */
  cancelPassword = (): void => this.#answerPassword(null);

  /** Applies options at once, without ending a gesture in progress. */
  configure = (options: ViewerOptions): void => this.#host.configure(options);

  /** Changes the words the viewer shows and says. */
  setLabels = (labels: Partial<ViewerLabels>): void => {
    this.#host.labels = labels;
  };
  /** Rebuilds the pages in another layout, keeping the current page. */
  setLayout = (layout: PageLayout): void => this.#host.configure({ layout });
  /** Rebuilds the pages as setLayout does. */
  setSpread = (spread: PageSpread): void => this.#host.configure({ spread });
  setPageColors = (mode: PageColorsMode): void => {
    this.#host.pageColors = mode;
  };
  /** Sets how regions are drawn where their own style leaves something out, or null for the stylesheet's defaults. */
  setRegionStyle = (style: RegionStyle | null): void => {
    this.#host.regionStyle = style;
  };

  /**
   * Most commands return as soon as they are accepted, because a large document can outlast the interop call timeout.
   * Results and failures arrive as events. A local file is read in the browser, so opening it sends no bytes over the
   * circuit.
   */
  open(source: BlazorSource, initialPage: number): void {
    if (source.kind === "browser-file") {
      const chosen = Object.values(source.input._blazorFilesById ?? {}).find(entry => entry.name === source.name
        && entry.size === source.size && entry.blob.lastModified === source.lastModified);
      // A file the field no longer holds fails to open as an unreadable one would, so the app hears of it.
      const gone = new Blob();
      gone.arrayBuffer = () => Promise.reject(new Error(`The field no longer holds ${source.name}.`));
      this.#run(this.#host.open({ kind: "file", file: chosen?.blob ?? gone }, initialPage));
      return;
    }
    if (source.kind !== "file-input") {
      this.#run(this.#host.open(source, initialPage));
      return;
    }
    const file = source.input.files?.[0] ?? this.#filesRead.get(source.input);
    if (file === undefined) {
      this.#run(this.#host.close());
      return;
    }
    this.#filesRead.set(source.input, file);
    // Clearing the input lets the user pick the same file again and still get a change event.
    source.input.value = "";
    this.#run(this.#host.open({ kind: "file", file }, initialPage));
  }

  /** Returned to .NET as a stream, which arrives in chunks and so isn't limited by the hub's message size. */
  getDocumentData = (): Promise<Uint8Array> => this.#host.getDocumentData();
  getOutline = async (): Promise<Uint8Array> => toJsonBytes(await this.#host.getOutline());
  getProperties = async (): Promise<Uint8Array> => toJsonBytes(await this.#host.getProperties());
  getLayers = async (): Promise<Uint8Array> => toJsonBytes(await this.#host.getLayers());
  /** Resolves once the page shown has the layers, so .NET can await it. A failure goes to tb-pdf-error. */
  setLayersVisible = (ids: readonly string[], visible: boolean): Promise<void> =>
    this.#host.setLayersVisible(ids, visible).catch((error: unknown) => this.#reportFailure(error));
  /** As setLayersVisible does. */
  resetLayers = (): Promise<void> =>
    this.#host.resetLayers().catch((error: unknown) => this.#reportFailure(error));
  getAttachments = async (): Promise<Uint8Array> => toJsonBytes(await this.#host.getAttachments());
  getAttachmentData = (id: string): Promise<Uint8Array> => this.#host.getAttachmentData(id);
  downloadAttachment = (id: string): void => this.#run(this.#host.downloadAttachment(id));
  thumbnail = (page: number, width: number, asShown: boolean): Promise<string> =>
    this.#host.thumbnail(page, width, asShown);

  close = (): void => this.#run(this.#host.close());
  /** Resolves once the page is shown, or the turn has failed or been replaced by another, so .NET can await it. */
  goToPage = (page: number): Promise<void> => this.#host.goToPage(page);
  turnPage = (forward: boolean): Promise<void> => this.#host.turnPage(forward);
  /** Resolves once the print dialog closes, so .NET can await the whole print. A failure goes to tb-pdf-error. */
  print = (): Promise<void> => this.#host.print().catch((error: unknown) => this.#reportFailure(error));
  /** Fills the screen with the viewer, which browsers allow only soon after a click or key press, or brings it back. */
  setFullScreen = (on: boolean): void => this.#run(this.#setFullScreen(on));
  startKeyboardDraw = (): boolean => this.#host.startKeyboardDraw();
  /** Resolves once the region is in view, turning to its page first if it isn't displayed. */
  scrollRegionIntoView = (id: string): Promise<void> => this.#host.scrollRegionIntoView(id);
  announce = (message: string): void => this.#host.announce(message);
  setZoom = (zoom: ZoomSetting): void => this.#run(this.#host.setZoom(zoom));
  download = (fileName: string | null): void => this.#run(this.#host.download(fileName ?? undefined));
  /** Opens the browser's file picker on the toolbar's hidden input, which only script can click. */
  chooseFile = (input: HTMLInputElement): void => input.click();
  /** Does nothing until a page has been sized, because until then there's no zoom to multiply. */
  zoomBy = (factor: number): void => {
    if (this.#host.zoom !== undefined) {
      this.#run(this.#host.setZoom(this.#host.zoom * factor));
    }
  };
  setRotation = (degrees: number): void => this.#run(this.#host.setRotation(degrees));
  /** Adds to the viewing rotation the element has now, so .NET needn't keep its own copy. */
  rotateBy = (degrees: number): void => this.#run(this.#host.setRotation(this.#host.rotation + degrees));
  setPageRotation = (page: number, degrees: number | null): void => this.#run(this.#host.setPageRotation(page, degrees));
  setTool = (tool: ViewerTool, defaults: DrawDefaults | null): void => this.#host.setTool(tool, defaults ?? {});
  /** Every region .NET sends is whole, so one it changed replaces the stored region, clearing whatever it left out. */
  applyRegions = (batch: RegionBatch): void => this.#host.applyRegions(batch);
  setReadOnly = (readOnly: boolean): void => {
    this.#host.readOnly = readOnly;
  };
  setKeyboardScope = (element: Element | null): void => {
    this.#host.keyboardScope = element;
  };
  /** Resolves once the move has been applied, which waits for its page if that isn't displayed. */
  moveRegionBy = async (id: string, deltaX: number, deltaY: number): Promise<void> => {
    await this.#host.moveRegionBy(id, deltaX, deltaY);
  };
  commitDraft = (id: string): boolean => this.#host.commitDraft(id);
  discardDraft = (id: string): boolean => this.#host.discardDraft(id);
  selectRegions = (ids: string[]): void => this.#host.selectRegions(ids);
  /**
   * Selects one region, or nothing when given null or an id with no region, and returns whether it selected what was
   * asked, with the sequence of the selection that is now current. .NET sends its selection parameter with this, and
   * the user can delete the region it names while the call is on its way.
   */
  selectRegionIfPresent = (id: string | null): { present: boolean; sequence: number } => {
    const present = id === null || this.#host.getRegion(id) !== undefined;
    this.#host.selectRegion(present ? id : null);
    return { present, sequence: this.#selectionSequence };
  };
  getSelectedRegionIds = (): Uint8Array => toJsonBytes(this.#host.selectedRegionIds);
  getPageInfo = (page: number): Promise<PageInfo> => this.#host.getPageInfo(page);
  /** Resolves once every page has been searched and the first match is shown, so .NET can await the result. */
  search = (query: string, options: SearchOptions | null): Promise<SearchResult> =>
    this.#host.search(query, options ?? {});
  nextMatch = (): Promise<SearchResult> => this.#host.nextMatch();
  previousMatch = (): Promise<SearchResult> => this.#host.previousMatch();
  goToMatch = (index: number): Promise<SearchResult> => this.#host.goToMatch(index);
  getSearchMatches = async (start: number, count: number): Promise<Uint8Array> =>
    toJsonBytes(await this.#host.getSearchMatches(start, count));
  clearSearch = (): void => this.#host.clearSearch();

  /** Discards the drafts .NET was still deciding on, since nothing will answer for them now. */
  dispose(): void {
    this.#providePasswords(false);
    this.#abort.abort();
    this.#pending = undefined;
    for (const id of this.#heldDrafts) {
      this.#host.discardDraft(id);
    }
    this.#heldDrafts.clear();
  }

  /**
   * Keeps a drawn region as a draft until .NET's handler has finished, however long that takes. A handler that wants
   * the region commits the draft before it finishes, by adding a region with its id or with commitDraft, so a draft
   * still there afterward is discarded. So is one whose handler failed, or whose notification found the circuit gone.
   * A circuit that closes while the handler is running leaves the notification unanswered, so that draft stays until
   * the circuit reconnects and answers, or the page reloads.
   */
  #hold({ region }: RegionDrawn): void {
    this.#heldDrafts.add(region.id);
    void this.#notify("NotifyRegionDrawn", { region }).then(() => {
      if (this.#heldDrafts.delete(region.id)) {
        this.#host.discardDraft(region.id);
      }
    });
  }

  /**
   * The message that will carry the changes made in this task. One gesture often makes several, such as drawing an
   * region and selecting it, and together they cost one message over the circuit.
   */
  #pendingChanges(sequence: number): ChangesNotification {
    if (this.#pending === undefined) {
      queueMicrotask(() => {
        const pending = this.#pending;
        this.#pending = undefined;
        if (pending !== undefined) {
          this.#notify("NotifyChanges", pending);
        }
      });
    }
    this.#pending ??= { sequence, regions: null, selection: null };
    this.#pending.sequence = sequence;
    return this.#pending;
  }

  async #setFullScreen(on: boolean): Promise<void> {
    if (on !== this.#fillsScreen) {
      await (on ? this.#root.requestFullscreen() : this.#root.ownerDocument.exitFullscreen());
    }
  }

  get #fillsScreen(): boolean {
    return this.#root.ownerDocument.fullscreenElement === this.#root;
  }

  #followFullScreen(): void {
    const on = this.#fillsScreen;
    if (this.#host.dataset.fullScreen === String(on)) {
      return;
    }
    this.#host.dataset.fullScreen = String(on);
    this.#host.announce(on ? this.#host.labels.fullScreenOn : this.#host.labels.fullScreenOff);
    void this.#notify("NotifyFullScreenChanged", { on });
  }

  /** Commands aren't awaited by .NET, so a command that fails has to report itself. */
  #run(command: Promise<unknown>): void {
    command.catch((error: unknown) => this.#reportFailure(error));
  }

  /** Answers the password question that's waiting, if there is one. */
  #answerPassword(password: string | null): void {
    const answer = this.#passwordAnswer;
    this.#passwordAnswer = undefined;
    answer?.(password);
  }

  /** Has the element ask .NET for passwords, or stop asking and give up a question that's waiting. */
  #providePasswords(on: boolean): void {
    if (!on) {
      this.#answerPassword(null);
      this.#host.setPasswordProvider(undefined);
      return;
    }
    this.#host.setPasswordProvider((incorrect) => new Promise((resolve) => {
      this.#answerPassword(null);
      // .NET may have stopped asking since this document started opening.
      if (!this.#subscriptions.password) {
        resolve(null);
        return;
      }
      this.#passwordAnswer = resolve;
      // A question .NET never got is given up, so the document fails rather than waits. .NET gives up one whose
      // handler failed.
      this.#dotNet.invokeMethodAsync("NotifyPasswordRequired", { incorrect }).catch((error: unknown) => {
        console.warn("The viewer's NotifyPasswordRequired notification failed.", error);
        if (this.#passwordAnswer === resolve) {
          this.#answerPassword(null);
        }
      });
    }));
  }

  /** Reports a command that failed, as tb-pdf-error with the code command. */
  #reportFailure(error: unknown): void {
    const detail: TbPdfEventMap["tb-pdf-error"] =
      { code: "command", message: errorMessage(error), documentFailed: false };
    this.#host.dispatchEvent(new CustomEvent("tb-pdf-error", { detail, bubbles: true }));
  }

  /** Resolves once .NET has finished handling the notification, whether or not that worked. */
  #notify(method: string, ...args: unknown[]): Promise<void> {
    // Warn rather than rethrow: a lost circuit ends up here, and the element keeps working without it. An app
    // handler's failure doesn't reach here, since .NET hands it to the renderer.
    return this.#dotNet.invokeMethodAsync(method, ...args).then(() => {}, (error: unknown) => {
      console.warn(`The viewer's ${method} notification failed.`, error);
    });
  }
}

export function attach(host: PdfViewerElement, dotNet: DotNetReference, options: ViewerOptions,
  subscriptions: ViewerSubscriptions): ViewerBridge {
  host.configure(options);
  return new ViewerBridge(host, dotNet, subscriptions);
}
