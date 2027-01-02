import { formatLabel } from "./labels.js";
import type { ViewerLabels } from "./labels.js";

/** Says in a page's element that the page couldn't be shown, with a button that runs `retry`. */
export function showPageFailure(page: HTMLElement, labels: ViewerLabels, retry: () => void): void {
  const note = document.createElement("div");
  note.className = "tb-pdf-page-failed";
  note.dataset.part = "page-failed";
  const button = document.createElement("button");
  button.type = "button";
  button.className = "tb-pdf-retry";
  button.dataset.part = "retry";
  button.addEventListener("click", retry);
  // A press here belongs to the button, not to the tool that draws on the page under it.
  note.addEventListener("pointerdown", (event) => event.stopPropagation());
  note.append(document.createElement("span"), button);
  page.append(note);
  labelPageFailure(page, labels);
}

export function showsPageFailure(page: HTMLElement): boolean {
  return noteOf(page) !== undefined;
}

/** Takes the message away, and hands its focus to the scrolling area, so keyboard users don't lose their place. */
export function hidePageFailure(page: HTMLElement): void {
  const note = noteOf(page);
  if (note?.contains(note.ownerDocument.activeElement)) {
    note.closest<HTMLElement>(".tb-pdf-viewport")?.focus({ preventScroll: true });
  }
  note?.remove();
}

/** Words the message, if the page shows one. */
export function labelPageFailure(page: HTMLElement, labels: ViewerLabels): void {
  const note = noteOf(page);
  if (note !== undefined) {
    note.firstElementChild!.textContent = formatLabel(labels.pageFailed, page.dataset.pageNumber!);
    note.lastElementChild!.textContent = labels.retry;
  }
}

function noteOf(page: HTMLElement): HTMLElement | undefined {
  return page.querySelector<HTMLElement>(":scope > .tb-pdf-page-failed") ?? undefined;
}
