import type { Size } from "./geometry.js";
import { formatLabel } from "./labels.js";
import type { PageSpread } from "./spreads.js";
import { createSpread, hasPairs, keepAcross, scrollAcrossTo, shareAcross, spreadOf } from "./spreads.js";

/**
 * A page's element: a group named for its place in the document, as screen readers announce it. The label has the
 * page's number for {0} and the number of pages for {1}.
 */
export function createPageElement(pageNumber: number, pageCount: number, label: string): HTMLElement {
  const element = document.createElement("div");
  element.className = "tb-pdf-page";
  element.dataset.pageNumber = String(pageNumber);
  element.dataset.mounted = "false";
  element.setAttribute("role", "group");
  namePage(element, pageNumber, pageCount, label);
  return element;
}

export function namePage(element: HTMLElement, pageNumber: number, pageCount: number, label: string): void {
  element.setAttribute("aria-label", formatLabel(label, pageNumber, pageCount));
}

/**
 * A place in the document: a page, and how far down it the view starts, as a fraction of its height. The fraction is
 * negative when the view starts in the gap above the page.
 */
interface Position {
  page: number;
  fraction: number;
}

/** Part of a page in the scrolling area, in CSS pixels. */
export interface VisiblePage {
  page: number;
  /** How much of the scrolling area's height the page takes up, times the share in view of a paired page's width. */
  visibleHeight: number;
  /** Whether all of the page's height is in view, and for a paired page, all of its width. */
  whole: boolean;
}

/** One page, or the pages of a spread, side by side. */
interface Row {
  element: HTMLElement;
  pages: readonly number[];
}

/**
 * Every page of a document in one scrolling column, alone or in spreads, for the continuous layout. Each page has an
 * element of its displayed size from the start, which holds its canvas, text and regions only while it's mounted. A
 * page's size is known once it has been loaded; until then it takes the size of the page the document opened on, as
 * most documents' pages are all one size.
 *
 * Browsers lay nothing out in a hidden viewer, and forget where it was scrolled. The column remembers the place in the
 * document instead, and goes back to it once the viewer is laid out again.
 */
export class PageColumn {
  readonly element: HTMLElement;
  readonly #viewport: HTMLElement;
  readonly #pages: HTMLElement[];
  readonly #rows: Row[];
  readonly #paired: boolean;
  /** Each page's displayed size at zoom 1, once known. */
  readonly #sizes: (Size | undefined)[];
  #fallback: Size = { width: 0, height: 0 };
  #scale = 1;
  /** Whether the pages have been given sizes, which the first layout does. */
  #sized = false;
  /** Where the view is, or is to be once the viewer is laid out. */
  #position: Position = { page: 1, fraction: 0 };
  /** Whether the view has yet to be scrolled to #position, because the viewer hasn't been laid out since. */
  #unplaced = true;

  /** The pages have no size until the first layout. */
  constructor(viewport: HTMLElement, pageCount: number, label: string, spread: PageSpread) {
    this.#viewport = viewport;
    this.#sizes = new Array<Size | undefined>(pageCount).fill(undefined);
    this.element = document.createElement("div");
    this.element.className = "tb-pdf-pages";
    this.#pages = Array.from({ length: pageCount }, (_, index) => createPageElement(index + 1, pageCount, label));
    this.#paired = hasPairs(pageCount, spread);
    this.#rows = [];
    for (let page = 1; page <= pageCount; page = this.#rows.at(-1)!.pages.at(-1)! + 1) {
      const pages = spreadOf(page, pageCount, spread);
      const elements = pages.map((number) => this.#pages[number - 1]!);
      this.#rows.push({ element: this.#paired ? createSpread(elements) : elements[0]!, pages });
    }
    this.element.append(...this.#rows.map(({ element }) => element));
  }

  get pageCount(): number {
    return this.#pages.length;
  }

  /** Names every page again, with the page label's new wording. */
  relabel(label: string): void {
    this.#pages.forEach((page, index) => namePage(page, index + 1, this.#pages.length, label));
  }

  pageElement(pageNumber: number): HTMLElement {
    return this.#pages[pageNumber - 1]!;
  }

  /**
   * Returns whether the view is at its place in the document, scrolling there first if the viewer has been hidden or
   * not laid out since. While nothing is laid out it can't be, and the place is kept for when the viewer is shown.
   */
  place(): boolean {
    if (!this.#laidOut()) {
      this.#unplaced = true;
      return false;
    }
    if (this.#unplaced) {
      this.#scrollTo(this.#position);
    }
    return true;
  }

  /** Remembers where the view is now, once it's in place. */
  remember(): void {
    if (this.place()) {
      this.#position = this.#anchor();
    }
  }

  /**
   * Sizes every page at a zoom, given the sizes now known and the size the others take, and scrolls so the page just
   * below the top padding stays there, as far down it as before. A view that isn't in place yet goes to its place.
   */
  layout(scale: number, sizes: readonly (Size | undefined)[], fallback: Size): void {
    const position = this.#currentPosition();
    this.#scale = scale;
    this.#fallback = fallback;
    this.#sized = true;
    sizes.forEach((size, index) => this.#sizes[index] = size);
    this.#pages.forEach((element, index) => this.#applySize(element, index));
    this.#scrollTo(position);
  }

  /** Gives one page the size it turned out to have, keeping the view where it was. */
  setSize(pageNumber: number, size: Size): void {
    const current = this.#sizes[pageNumber - 1];
    if (current?.width === size.width && current.height === size.height) {
      return;
    }
    const position = this.#currentPosition();
    this.#sizes[pageNumber - 1] = size;
    const resize = () => this.#applySize(this.#pages[pageNumber - 1]!, pageNumber - 1);
    // A wider page moves the one beside it, and every row above and below, sideways.
    if (this.#paired) {
      keepAcross(this.#viewport, this.pageElement(position.page), resize);
    } else {
      resize();
    }
    this.#scrollTo(position);
  }

  /**
   * Scrolls the page's top to just below the viewer's top padding, at once or once the viewer is laid out, and sideways
   * to a paired page that isn't all in view.
   */
  scrollToPage(pageNumber: number): void {
    this.#unplaced = true;
    this.#scrollTo({ page: pageNumber, fraction: 0 });
  }

  /**
   * The pages in the rows that overlap the view, extended by `margin` above and below, with how much of the view each
   * takes up. A view with no height still has the row at its top in it. Found by bisection, so it costs the same in a
   * document of any length.
   */
  pagesInView(margin = 0): VisiblePage[] {
    const viewport = this.#viewport;
    const top = viewport.scrollTop - margin;
    const bottom = viewport.scrollTop + viewport.clientHeight + margin;
    const pages: VisiblePage[] = [];
    const first = this.#firstEndingAfter(top);
    for (let index = first; index < this.#rows.length; index++) {
      const row = this.#rows[index]!;
      if (row.element.offsetTop >= bottom && index > first) {
        break;
      }
      for (const page of row.pages) {
        const element = this.pageElement(page);
        const { offsetTop, offsetHeight } = element;
        const share = this.#paired ? shareAcross(viewport, element) : 1;
        const visibleHeight = share * Math.max(0, Math.min(offsetTop + offsetHeight,
          viewport.scrollTop + viewport.clientHeight) - Math.max(offsetTop, viewport.scrollTop));
        pages.push({ page, visibleHeight, whole: visibleHeight >= offsetHeight });
      }
    }
    return pages;
  }

  /**
   * How far a page is from the view, in CSS pixels, or 0 when any of it is in view. A page that only touches the view,
   * like the one above a page turned to, counts as out of view and 1 pixel away, matching `pagesInView`.
   */
  distanceFromView(pageNumber: number): number {
    const viewport = this.#viewport;
    const { offsetTop: top, offsetHeight } = this.pageElement(pageNumber);
    const bottom = top + offsetHeight;
    const away = Math.max(top - (viewport.scrollTop + viewport.clientHeight), viewport.scrollTop - bottom);
    return away < 0 ? 0 : Math.max(away, 1);
  }

  #applySize(element: HTMLElement, index: number): void {
    const size = this.#sizes[index] ?? this.#fallback;
    element.style.width = `${size.width * this.#scale}px`;
    element.style.height = `${size.height * this.#scale}px`;
  }

  /** The index of the first row whose bottom is below this offset, or one past the last row's if there's none. */
  #firstEndingAfter(offset: number): number {
    let low = 0;
    let high = this.#rows.length;
    while (low < high) {
      const middle = (low + high) >> 1;
      const { element } = this.#rows[middle]!;
      if (element.offsetTop + element.offsetHeight > offset) {
        high = middle;
      } else {
        low = middle + 1;
      }
    }
    return low;
  }

  /** The viewer's top padding, the space a page scrolled to keeps above it, as the first page does. */
  #padding(): number {
    return parseFloat(getComputedStyle(this.#viewport).paddingTop);
  }

  /** Whether the pages are laid out, which they aren't while the viewer is hidden or before the first layout. */
  #laidOut(): boolean {
    return this.#sized && this.element.offsetHeight > 0;
  }

  /** Where the view is: where it has been scrolled if it's in place, and otherwise where it's to go. */
  #currentPosition(): Position {
    return this.#unplaced || !this.#laidOut() ? this.#position : this.#anchor();
  }

  /**
   * Scrolls to a place in the document, or once the viewer is laid out if it isn't. A view that wasn't in place is
   * scrolled sideways to a paired page too.
   */
  #scrollTo(position: Position): void {
    const arriving = this.#unplaced;
    this.#position = position;
    this.#unplaced = !this.#laidOut();
    if (!this.#unplaced) {
      const element = this.#pages[position.page - 1]!;
      this.#viewport.scrollTop = element.offsetTop + position.fraction * element.offsetHeight - this.#padding();
      if (arriving && this.#paired) {
        scrollAcrossTo(this.#viewport, element);
      }
    }
  }

  /**
   * The place just below the viewer's top padding, where a page scrolled to starts, on the page of a spread with more
   * of its width in view. Only called while the pages are laid out.
   */
  #anchor(): Position {
    const top = this.#viewport.scrollTop + this.#padding();
    const share = (page: number) => shareAcross(this.#viewport, this.pageElement(page));
    const page = (this.#rows[this.#firstEndingAfter(top)] ?? this.#rows.at(-1)!).pages
      .reduce((most, other) => share(other) > share(most) ? other : most);
    const element = this.pageElement(page);
    return { page, fraction: (top - element.offsetTop) / element.offsetHeight };
  }
}
