/**
 * The words the viewer shows and says. Placeholders such as {0} are filled in as each one describes, so a translation
 * can put them where its language needs them.
 */
export interface ViewerLabels {
  /** Names the viewer, unless the application gives it aria-label or aria-labelledby. */
  viewer: string;
  /** Names a page and announces a change of page: {0} is its number and {1} the number of pages. */
  page: string;
  /** Shown in place of a page that couldn't be loaded or painted, and announced: {0} is the page's number. */
  pageFailed: string;
  /** The button that tries again to show a page that failed. */
  retry: string;
  /** Names the list of regions on a page: {0} is the page's number. */
  regions: string;
  /** Names a region that has no label of its own: {0} is its number on its page and {1} the page's number. */
  region: string;
  /** Announces where a key moved a region: {0} is its name, and {1} and {2} its new x and y. */
  regionMoved: string;
  /** Announces what size a key resized a region to: {0} is its name, and {1} and {2} its new width and height. */
  regionResized: string;
  /** Announces a search's result: {0} is the current match's position and {1} the number of matches. */
  searchResult: string;
  /** Announces a search that found nothing. */
  noMatches: string;
  /** Names a link to a web page: {0} is its address. */
  link: string;
  /** Names a link to a page of the document: {0} is the page's number. */
  pageLink: string;
  /** Names a note that has no author. */
  note: string;
  /** Names a note by its author: {0} is the author. */
  noteBy: string;
  /** Announces drawing a region from the keyboard, and the keys for it: {0} is the page's number. */
  keyboardDraw: string;
  /** Names the rectangle being drawn from the keyboard, in the announcements of where it moved or what size it is. */
  newRegion: string;
  /** Announces that drawing a region from the keyboard was canceled. */
  keyboardDrawCanceled: string;
  /** Announces that a region drawn from the keyboard was kept. */
  keyboardDrawKept: string;
  /** Announces that a click picked up a region, a handle or a rectangle's first corner, to put down with another. */
  placing: string;
  /** Announces that the viewer fills the screen. */
  fullScreenOn: string;
  /** Announces that the viewer is back on the page after filling the screen. */
  fullScreenOff: string;
}

export const defaultLabels: Readonly<ViewerLabels> = Object.freeze({
  viewer: "PDF viewer",
  page: "Page {0} of {1}",
  pageFailed: "Page {0} couldn't be shown.",
  retry: "Retry",
  regions: "Regions on page {0}",
  region: "Region {0} on page {1}",
  regionMoved: "{0} moved to {1}, {2}",
  regionResized: "{0} resized to {1} by {2}",
  searchResult: "{0} of {1}",
  noMatches: "No matches",
  link: "Link to {0}",
  pageLink: "Go to page {0}",
  note: "Note",
  noteBy: "Note by {0}",
  keyboardDraw: "Drawing a region on page {0}. Arrow keys move it, Shift with arrow keys resizes it, Enter keeps it "
    + "and Escape cancels.",
  newRegion: "New region",
  keyboardDrawCanceled: "Drawing canceled",
  keyboardDrawKept: "Region drawn",
  placing: "Click where it goes, or press Escape to cancel.",
  fullScreenOn: "Full screen on",
  fullScreenOff: "Full screen off",
});

/** Fills a label's placeholders, leaving any it has no value for as they are. */
export function formatLabel(label: string, ...values: readonly (string | number)[]): string {
  return label.replace(/\{(\d+)\}/g, (placeholder, index: string) => String(values[Number(index)] ?? placeholder));
}
