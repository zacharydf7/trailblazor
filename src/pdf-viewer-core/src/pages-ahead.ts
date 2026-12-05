import { canvasBytes } from "./canvas-budget.js";
import type { EnginePage, RenderHandle } from "./engine.js";
import type { PageDisplay } from "./page-view.js";
import { releaseCanvas, renderPageCanvas, sameDisplay } from "./page-view.js";

/** A page fetched ahead, with its canvas if it was painted ahead too. */
export interface PageAhead {
  page: EnginePage;
  painted: Painting | undefined;
}

interface Painting {
  canvas: HTMLCanvasElement;
  display: PageDisplay;
}

interface Entry {
  /** The page, or undefined if it couldn't be fetched. */
  readonly page: Promise<EnginePage | undefined>;
  /** Settles once the latest painting asked for has finished, failed or been canceled. */
  ready: Promise<void>;
  painted?: Painting;
  render?: Painting & { handle: RenderHandle };
  dropped?: boolean;
}

/**
 * The pages beside the one the single-page layout shows, fetched and painted off screen, so a turn to one of them
 * shows it at once. Each is let go once it's no longer beside the page shown.
 */
export class PagesAhead {
  readonly #entries = new Map<number, Entry>();
  readonly #onChanged: () => void;

  /** onChanged hears whenever a canvas is added or let go. */
  constructor(onChanged: () => void) {
    this.#onChanged = onChanged;
  }

  /** The pages painted ahead, in page order. */
  get painted(): number[] {
    return [...this.#entries].filter(([, entry]) => entry.painted !== undefined).map(([pageNumber]) => pageNumber)
      .sort((first, second) => first - second);
  }

  /** The bytes held by the canvases painted ahead and by those being painted. */
  get canvasBytes(): number {
    return [...this.#entries.keys()].reduce((total, pageNumber) => total + this.#bytesOf(pageNumber), 0);
  }

  /** The bytes held by the canvases of every page ahead but this one. */
  canvasBytesBesides(pageNumber: number): number {
    return this.canvasBytes - this.#bytesOf(pageNumber);
  }

  /** Lets go of every page but these. */
  keepOnly(pageNumbers: readonly number[]): void {
    for (const [pageNumber, entry] of this.#entries) {
      if (!pageNumbers.includes(pageNumber)) {
        this.#entries.delete(pageNumber);
        entry.dropped = true;
        this.#cancelRender(entry);
        releaseCanvas(entry.painted?.canvas);
        entry.painted = undefined;
        void entry.page.then((page) => page?.release());
        this.#onChanged();
      }
    }
  }

  /**
   * Fetches a page if it isn't fetched yet, then paints it for the display that displayFor gives, unless that's
   * undefined, such as when the canvas budget has no room. A painting for another display, or one past the budget, is
   * let go.
   */
  prepare(pageNumber: number, getPage: () => Promise<EnginePage>, ownerDocument: Document,
    displayFor: (page: EnginePage) => PageDisplay | undefined): void {
    let entry = this.#entries.get(pageNumber);
    if (entry === undefined) {
      // A page that can't be fetched now is fetched again on a turn to it, which reports the failure.
      entry = { page: getPage().catch(() => undefined), ready: Promise.resolve() };
      this.#entries.set(pageNumber, entry);
    }
    entry.ready = this.#paint(entry, ownerDocument, displayFor);
  }

  /**
   * Hands over a page fetched ahead, once any painting under way for it has finished, or returns undefined if it isn't
   * ahead or couldn't be fetched. The caller lets go of the page and the canvas.
   */
  async take(pageNumber: number): Promise<PageAhead | undefined> {
    const entry = this.#entries.get(pageNumber);
    if (entry === undefined) {
      return undefined;
    }
    this.#entries.delete(pageNumber);
    await entry.ready;
    this.#onChanged();
    const page = await entry.page;
    if (page === undefined) {
      releaseCanvas(entry.painted?.canvas);
      return undefined;
    }
    return { page, painted: entry.painted };
  }

  async #paint(entry: Entry, ownerDocument: Document, displayFor: (page: EnginePage) => PageDisplay | undefined)
    : Promise<void> {
    const page = await entry.page;
    if (page === undefined || entry.dropped) {
      return;
    }
    const display = displayFor(page);
    if (display !== undefined && entry.painted !== undefined && sameDisplay(entry.painted.display, display)) {
      return;
    }
    if (display !== undefined && entry.render !== undefined && sameDisplay(entry.render.display, display)) {
      return entry.render.handle.done.catch(() => {});
    }
    // A painting for another display can't be shown, and one past the budget mustn't be kept.
    this.#cancelRender(entry);
    releaseCanvas(entry.painted?.canvas);
    entry.painted = undefined;
    this.#onChanged();
    if (display === undefined) {
      return;
    }
    const { canvas, handle } = renderPageCanvas(page, ownerDocument, display);
    const render = entry.render = { canvas, display, handle };
    this.#onChanged();
    try {
      await handle.done;
    } catch {
      if (entry.render === render) {
        entry.render = undefined;
        releaseCanvas(canvas);
        this.#onChanged();
      }
      return;
    }
    if (entry.render === render) {
      entry.render = undefined;
      entry.painted = { canvas, display };
      this.#onChanged();
    }
  }

  #cancelRender(entry: Entry): void {
    const render = entry.render;
    if (render !== undefined) {
      entry.render = undefined;
      render.handle.cancel();
      releaseCanvas(render.canvas);
    }
  }

  #bytesOf(pageNumber: number): number {
    const entry = this.#entries.get(pageNumber);
    return [entry?.painted?.canvas, entry?.render?.canvas]
      .reduce((total, canvas) => total + (canvas === undefined ? 0 : canvasBytes(canvas)), 0);
  }
}
