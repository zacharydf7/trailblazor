/**
 * Which pages show side by side. "pairs" puts pages 1 and 2 together, then 3 and 4. "pairs-with-cover" shows page 1
 * alone, as a book's cover, then pages 2 and 3, and 4 and 5.
 */
export type PageSpread = "none" | "pairs" | "pairs-with-cover";

/** Whether a document is long enough for any of its pages to show side by side. */
export function hasPairs(pageCount: number, spread: PageSpread): boolean {
  return spread === "pairs" ? pageCount > 1 : spread === "pairs-with-cover" && pageCount > 2;
}

/** The pages that show together with a page, in reading order: it and the one beside it, or it alone. */
export function spreadOf(pageNumber: number, pageCount: number, spread: PageSpread): number[] {
  if (!hasPairs(pageCount, spread)) {
    return [pageNumber];
  }
  const startsPair = (pageNumber % 2 === 1) === (spread === "pairs");
  const first = startsPair ? pageNumber : pageNumber - 1;
  return [first, first + 1].filter((page) => page >= 1 && page <= pageCount);
}

/** The element that holds the pages of a spread side by side. */
export function createSpread(pages: readonly HTMLElement[]): HTMLElement {
  const element = document.createElement("div");
  element.className = "tb-pdf-spread";
  element.append(...pages);
  return element;
}

/** How much of a page's width is in view, from 0 to 1. Zoomed in, the view may have room for one page of a pair. */
export function shareAcross(viewport: HTMLElement, page: HTMLElement): number {
  const { left, width } = page.getBoundingClientRect();
  const viewLeft = viewport.getBoundingClientRect().left;
  const inView = Math.min(left + width, viewLeft + viewport.clientWidth) - Math.max(left, viewLeft);
  // Zoomed widths are rarely whole pixels, so a page with less than a pixel out of view counts as all in view.
  return inView > width - 1 ? 1 : Math.max(0, inView) / width;
}

/** Scrolls sideways to a page's left edge, inside the viewer's padding, unless all of its width is in view. */
export function scrollAcrossTo(viewport: HTMLElement, page: HTMLElement): void {
  if (shareAcross(viewport, page) < 1) {
    viewport.scrollLeft = page.offsetLeft - leftPadding(viewport);
  }
}

function leftPadding(viewport: HTMLElement): number {
  return parseFloat(getComputedStyle(viewport).paddingLeft);
}

/**
 * Gives the pages new sizes, then scrolls sideways so the view stays on one page of a spread. A page that had no size
 * yet, or was all in view, is scrolled to if it's no longer all in view. Otherwise the view stays as far across it as
 * before.
 */
export function keepAcross(viewport: HTMLElement, page: HTMLElement, resize: () => void): void {
  const scrollsThere = page.style.width === "" || shareAcross(viewport, page) === 1;
  const across = (viewport.scrollLeft + leftPadding(viewport) - page.offsetLeft) / page.offsetWidth;
  resize();
  if (scrollsThere) {
    scrollAcrossTo(viewport, page);
  } else {
    viewport.scrollLeft = page.offsetLeft + across * page.offsetWidth - leftPadding(viewport);
  }
}
