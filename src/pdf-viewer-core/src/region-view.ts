import type { PageGeometry, Point, Rect, ResizeHandle, Rotation } from "./geometry.js";
import { compareReadingOrder, pageRectToDisplay, pageRectToPercent, pageToDisplay } from "./geometry.js";
import type { RegionGuide, RegionStore, RegionStyle, PageRegion } from "./region-store.js";
import type { DrawDefaults, PointerTarget, Preview, ToolPresentation } from "./tool.js";
import { respondsToUser } from "./tool.js";
import type { ViewerLabels } from "./labels.js";
import { formatLabel } from "./labels.js";

const handles: readonly ResizeHandle[] = ["nw", "n", "ne", "e", "se", "s", "sw", "w"];
const appDataPrefix = "data-app-";

/**
 * Displays one page's regions as real DOM elements, along with the selected region's handles and any gesture's
 * preview. It takes no input: the interaction controller does, and asks it what an element stands for.
 *
 * Geometry is percent-based inside a page that CSS scales, so zooming writes no per-region styles. The page space
 * rectangle in the store is the source of truth, and on-screen values are only ever derived from it.
 */
export class RegionView {
  readonly element: HTMLElement;
  readonly #regionsElement: HTMLElement;
  readonly #handlesElement: HTMLElement;
  readonly #regionElements = new Map<string, HTMLElement>();
  /** What each region and handle element stands for, so input finds its region without reading the DOM back. */
  readonly #targets = new WeakMap<Element, PointerTarget>();
  /** What each element last displayed, so unchanged regions cost nothing to bring up to date. */
  readonly #appliedStates = new Map<string, string>();
  /** Each region's number on this page, for its default accessible name, given in the order regions appear. */
  readonly #numbers = new Map<string, number>();
  /** The app data keys each element shows, so keys a region drops can be removed without reading the DOM back. */
  readonly #appDataKeys = new Map<string, readonly string[]>();
  #nextNumber = 1;
  /** The decorative regions shown, which aren't options in the page's list. */
  readonly #decorativeIds = new Set<string>();
  readonly #page: HTMLElement;
  readonly #pageNumber: number;
  readonly #store: RegionStore;
  #geometry: PageGeometry;
  #presentation: ToolPresentation;
  #labels: ViewerLabels;
  /** Whether this page shows the regions that aren't tied to a page, which appear on the current page only. */
  #showsUnassigned: boolean;
  #shownSelection: readonly string[] = [];
  /** The region whose handles are shown. */
  #handlesFor: string | undefined;
  /** A region a gesture is showing away from where the store has it. */
  #movedRegion: { id: string; rect: Rect } | undefined;
  /** The rectangle a draw gesture is showing. */
  #draft: HTMLElement | undefined;
  /** The store's drafts on this page, which are drawn but not regions yet, so they're shown and take no input. */
  readonly #draftElements = new Map<string, HTMLElement>();
  /**
   * The one region Tab reaches, as in a listbox: the selected region, or else the region focused last, or else the
   * first in focus order.
   */
  #tabStop: string | undefined;
  /** Which of those the tab stop is, which decides what a change to other regions can do to it. */
  #tabStopIs: "selected" | "focused" | "first" = "first";
  /** Where the focused region was when a change removed it, so focus can go to its neighbor. */
  #lostFocusAt: { rect: Rect; focusOrder: number } | undefined;

  constructor(page: HTMLElement, pageNumber: number, geometry: PageGeometry, store: RegionStore,
    presentation: ToolPresentation, showsUnassigned: boolean, labels: ViewerLabels) {
    this.#page = page;
    this.#labels = labels;
    this.#pageNumber = pageNumber;
    this.#geometry = geometry;
    this.#store = store;
    this.#presentation = presentation;
    this.#showsUnassigned = showsUnassigned;

    this.element = document.createElement("div");
    this.element.className = "tb-pdf-region-layer";
    this.element.dataset.pointer = presentation.pointer;
    this.#regionsElement = document.createElement("div");
    this.#regionsElement.className = "tb-pdf-regions";
    this.#handlesElement = document.createElement("div");
    this.#handlesElement.className = "tb-pdf-handles";
    this.#handlesElement.setAttribute("aria-hidden", "true");
    this.element.append(this.#regionsElement, this.#handlesElement);
    page.append(this.element);
    this.sync();
  }

  get geometry(): PageGeometry {
    return this.#geometry;
  }

  set geometry(geometry: PageGeometry) {
    const { width, height, rotation } = this.#geometry;
    if (geometry.width !== width || geometry.height !== height || geometry.rotation !== rotation) {
      this.#geometry = geometry;
      this.#appliedStates.clear();
      this.sync();
    }
  }

  set showsUnassigned(shows: boolean) {
    if (shows !== this.#showsUnassigned) {
      this.#showsUnassigned = shows;
      this.sync();
    }
  }

  /** Names the regions and their list again, with new wording. */
  set labels(labels: ViewerLabels) {
    this.#labels = labels;
    this.#appliedStates.clear();
    if (this.#regionsElement.hasAttribute("role")) {
      this.#regionsElement.setAttribute("aria-label", formatLabel(labels.regions, this.#pageNumber));
    }
    this.sync();
  }

  set presentation(presentation: ToolPresentation) {
    this.#presentation = presentation;
    this.element.dataset.pointer = presentation.pointer;
    this.sync();
  }

  /** What an element stands for, or undefined for anything that isn't a region or a handle. */
  targetOf(element: EventTarget | null): PointerTarget | undefined {
    return this.#targets.get(element as Element);
  }

  /** Focuses a region without scrolling, since the press that asks for it was on screen already. */
  focus(id: string): void {
    this.#regionElements.get(id)?.focus({ preventScroll: true });
  }

  /** Whether a region is shown on this page. */
  shows(id: string): boolean {
    return this.#regionElements.has(id);
  }

  /** A region's accessible name, as screen readers announce it. */
  nameOf(id: string): string | undefined {
    return this.#regionElements.get(id)?.getAttribute("aria-label") ?? undefined;
  }

  /** Makes a focused region the one Tab reaches, so leaving the list and coming back returns to it. */
  noteFocus(id: string): void {
    this.#setTabStop(id, "focused");
  }

  /**
   * Moves focus from a region to another in focus order, without wrapping at either end, and scrolls only as far
   * as it takes to show it.
   */
  moveFocus(from: string, to: "previous" | "next" | "first" | "last"): void {
    const order = this.#focusableInFocusOrder();
    const index = order.findIndex(({ id }) => id === from);
    const target = to === "first" ? order[0]
      : to === "last" ? order.at(-1)
        : order[Math.min(Math.max(index + (to === "next" ? 1 : -1), 0), order.length - 1)];
    if (target !== undefined && target.id !== from) {
      this.#setTabStop(target.id, "focused");
      const element = this.#regionElements.get(target.id)!;
      element.focus({ preventScroll: true });
      element.scrollIntoView({ block: "nearest", inline: "nearest" });
    }
  }

  /** Scrolls the viewport only as far as it takes to show the region. */
  scrollIntoView(id: string): void {
    this.#regionElements.get(id)?.scrollIntoView({ block: "nearest", inline: "nearest" });
  }

  /** Brings the DOM in line with the store, keeping existing elements so focus survives updates. */
  sync(): void {
    const regions = this.#store.forPage(this.#pageNumber).filter((region) => this.#isShown(region));

    const ids = new Set(regions.map((region) => region.id));
    for (const [id, element] of this.#regionElements) {
      if (!ids.has(id)) {
        this.#removeElement(id, element);
      }
    }
    for (const region of regions) {
      this.#applyRegion(region);
    }
    this.#syncCount();
    this.#shownSelection = this.#store.selectedIds;
    this.#syncHandles();
    this.syncDrafts();
    this.#syncFocus();
  }

  /** Brings the draft elements in line with the store's drafts on this page. */
  syncDrafts(): void {
    const drafts = this.#store.draftsForPage(this.#pageNumber);
    const ids = new Set(drafts.map(({ id }) => id));
    for (const [id, element] of this.#draftElements) {
      if (!ids.has(id)) {
        element.remove();
        this.#draftElements.delete(id);
      }
    }
    for (const draft of drafts) {
      const { id, rect } = draft;
      let element = this.#draftElements.get(id);
      if (element === undefined) {
        element = document.createElement("div");
        element.dataset.draftId = id;
        this.#draftElements.set(id, element);
        this.element.append(element);
      }
      styleDraft(element, draft);
      this.#position(element, rect);
      element.dataset.pageRect = formatRect(rect);
    }
  }

  /** Brings these regions up to date after a change, without visiting the others. */
  syncRegions(ids: readonly string[]): void {
    for (const id of ids) {
      const region = this.#store.get(id);
      if (region !== undefined && this.#isShown(region)) {
        this.#applyRegion(region);
      } else {
        const element = this.#regionElements.get(id);
        if (element !== undefined) {
          this.#removeElement(id, element);
        }
      }
    }
    this.#syncCount();
    const primary = this.#store.primarySelectedId;
    if (primary !== null && ids.includes(primary)) {
      this.#syncHandles();
    }
    // A draft that has just become one of these regions stops showing as a draft at the same time.
    if (this.#draftElements.size > 0) {
      this.syncDrafts();
    }
    this.#syncFocus(ids);
  }

  /** Updates only the regions whose selected state changed, which matters on pages with hundreds of regions. */
  syncSelection(): void {
    const changed = new Set(this.#shownSelection);
    for (const id of this.#store.selectedIds) {
      // An id in both selections hasn't changed, and one in only the new selection has.
      if (!changed.delete(id)) {
        changed.add(id);
      }
    }
    for (const id of changed) {
      const region = this.#store.get(id);
      if (region !== undefined && this.#isShown(region)) {
        this.#applyRegion(region);
      }
    }
    this.#shownSelection = this.#store.selectedIds;
    this.#syncHandles();
    this.#syncFocus();
  }

  /** Shows the part of a gesture's preview on this page. Undefined puts every region back where the store has it. */
  showPreview(preview: Preview | undefined): void {
    if (preview?.kind === "draft" && preview.page === this.#pageNumber) {
      if (this.#draft === undefined) {
        this.#draft = document.createElement("div");
        this.#draft.dataset.draft = "true";
        styleDraft(this.#draft, preview.defaults);
        this.element.append(this.#draft);
      }
      this.#position(this.#draft, preview.rect);
    } else {
      this.#draft?.remove();
      this.#draft = undefined;
    }

    const previous = this.#movedRegion;
    const moved = this.#movedRegion = preview?.kind === "region" ? preview : undefined;
    if (previous !== undefined && previous.id !== moved?.id) {
      const region = this.#store.get(previous.id);
      if (region !== undefined) {
        this.#placeRegion(previous.id, region.rect);
      }
    }
    if (moved !== undefined) {
      this.#placeRegion(moved.id, moved.rect);
    }
  }

  #isShown(region: PageRegion): boolean {
    return region.page === this.#pageNumber || (region.page === null && this.#showsUnassigned);
  }

  #removeElement(id: string, element: HTMLElement): void {
    if (element.contains(element.ownerDocument.activeElement)) {
      this.#lostFocusAt = { rect: parseRect(element.dataset.pageRect), focusOrder: Number(element.dataset.focusOrder) };
    }
    element.remove();
    this.#regionElements.delete(id);
    this.#appliedStates.delete(id);
    this.#numbers.delete(id);
    this.#decorativeIds.delete(id);
    this.#appDataKeys.delete(id);
  }

  /** Counts the page's options, which leave out decorative regions, and gives the list its role while it has any. */
  #syncCount(): void {
    const count = this.#regionElements.size - this.#decorativeIds.size;
    this.#page.dataset.regionCount = String(count);
    this.#syncListboxRole(count);
  }

  /**
   * A page with no regions has no list, and an element without a role can't be named, so the role and its label are
   * added and removed together.
   */
  #syncListboxRole(count: number): void {
    const hasRole = this.#regionsElement.hasAttribute("role");
    if (count > 0 && !hasRole) {
      this.#regionsElement.setAttribute("role", "listbox");
      this.#regionsElement.setAttribute("aria-label", formatLabel(this.#labels.regions, this.#pageNumber));
    } else if (count === 0 && hasRole) {
      this.#regionsElement.removeAttribute("role");
      this.#regionsElement.removeAttribute("aria-label");
    }
  }

  #applyRegion(region: PageRegion): void {
    const selected = this.#store.isSelected(region.id);
    const focusable = respondsToUser(region, this.#presentation.readOnly) && this.#presentation.focusable;
    const state = JSON.stringify([region, selected, focusable]);
    if (this.#appliedStates.get(region.id) === state) {
      return;
    }
    this.#appliedStates.set(region.id, state);

    let element = this.#regionElements.get(region.id);
    if (element === undefined) {
      element = document.createElement("div");
      element.dataset.regionId = region.id;
      this.#regionElements.set(region.id, element);
      this.#targets.set(element, { kind: "region", id: region.id });
      this.#regionsElement.append(element);
    }
    this.#position(element, region.rect);
    element.dataset.pageRect = formatRect(region.rect);
    element.className = region.cssClass === undefined ? "tb-pdf-region" : `tb-pdf-region ${region.cssClass}`;
    element.dataset.regionShape = region.shape;
    if (region.shape === "line") {
      // A quarter turn shows the rectangle's top-left corner at the top right or bottom left, so the line slopes up.
      element.dataset.lineSlope = this.#geometry.rotation % 180 === 0 ? "down" : "up";
    } else {
      delete element.dataset.lineSlope;
    }
    if (region.kind === undefined) {
      delete element.dataset.regionKind;
    } else {
      element.dataset.regionKind = region.kind;
    }
    element.hidden = region.hidden;
    this.#applyAppData(element, region);
    this.#applyGuides(element, region);
    element.dataset.locked = String(region.locked);
    element.dataset.selectable = String(region.selectable);
    element.dataset.editableWhenReadOnly = String(region.editableWhenReadOnly);
    element.dataset.focusOrder = String(region.focusOrder);
    this.#applyRole(element, region);
    element.setAttribute("aria-selected", String(selected));
    element.tabIndex = focusable && region.id === this.#tabStop ? 0 : -1;
    applyRegionStyle(element, region.style);
  }

  /**
   * Makes the region an option with a name, or a decorative region hidden from assistive technology. A region is
   * numbered when it first becomes an option, so decorative regions don't change other regions' names.
   */
  #applyRole(element: HTMLElement, region: PageRegion): void {
    if (region.decorative) {
      if (element.contains(element.ownerDocument.activeElement)) {
        this.#lostFocusAt = { rect: region.rect, focusOrder: region.focusOrder };
      }
      this.#decorativeIds.add(region.id);
      element.dataset.decorative = "";
      element.removeAttribute("role");
      element.removeAttribute("aria-label");
      element.setAttribute("aria-hidden", "true");
      return;
    }
    this.#decorativeIds.delete(region.id);
    delete element.dataset.decorative;
    element.removeAttribute("aria-hidden");
    element.setAttribute("role", "option");
    if (!this.#numbers.has(region.id)) {
      this.#numbers.set(region.id, this.#nextNumber++);
    }
    const label = region.label ?? formatLabel(this.#labels.region, this.#numbers.get(region.id)!, this.#pageNumber);
    element.setAttribute("aria-label", label);
  }

  /** Writes each value as a data-app-* attribute, and removes those for keys the region no longer has. */
  #applyAppData(element: HTMLElement, { id, appData = {} }: PageRegion): void {
    for (const key of this.#appDataKeys.get(id) ?? []) {
      if (!Object.hasOwn(appData, key)) {
        element.removeAttribute(appDataPrefix + key);
      }
    }
    const keys = Object.keys(appData);
    for (const key of keys) {
      element.setAttribute(appDataPrefix + key, appData[key]!);
    }
    if (keys.length > 0) {
      this.#appDataKeys.set(id, keys);
    } else {
      this.#appDataKeys.delete(id);
    }
  }

  /** Draws the guides as the region's children, so a gesture that moves or resizes the region carries them along. */
  #applyGuides(element: HTMLElement, { shape, guides = [] }: PageRegion): void {
    const shown = shape === "rect" ? guides : [];
    element.replaceChildren(...shown.map((guide) => guideElement(guide, this.#geometry.rotation)));
  }

  #position(element: HTMLElement, rect: Rect): void {
    const percent = pageRectToPercent(this.#geometry, rect);
    element.style.left = `${percent.x}%`;
    element.style.top = `${percent.y}%`;
    element.style.width = `${percent.width}%`;
    element.style.height = `${percent.height}%`;
  }

  /**
   * Gives focus a new home when a change removed the focused region: its next neighbor in focus order, the one before
   * it if it was last, or the page once the list is empty. Then keeps the tab stop on a region Tab can reach. While
   * the tab stop is the first region, only the regions a change touched are compared with it, so adding regions one at
   * a time doesn't visit every region each time.
   */
  #syncFocus(changed?: readonly string[]): void {
    const lostAt = this.#lostFocusAt;
    this.#lostFocusAt = undefined;
    if (lostAt !== undefined) {
      const lost = focusPlace(lostAt, this.#geometry);
      const order = this.#focusableInFocusOrder();
      const after = order.find((region) => compareFocusOrder(focusPlace(region, this.#geometry), lost) >= 0);
      const target = after ?? order.at(-1);
      if (target === undefined) {
        // Focus the page, which has an accessible name, rather than the list, which has no role or name once it's
        // empty.
        this.#page.tabIndex = -1;
        this.#page.focus({ preventScroll: true });
      } else {
        this.#setTabStop(target.id, "focused");
        this.#regionElements.get(target.id)!.focus({ preventScroll: true });
      }
    }
    // Once focus is in the list, the tab stop follows it.
    const tabStop = this.#tabStop;
    const valid = tabStop !== undefined && this.#canFocus(tabStop);
    if (this.#regionsElement.contains(this.#regionsElement.ownerDocument.activeElement)) {
      if (!valid) {
        this.#setTabStop(this.#firstFocusable(this.#regionElements.keys()), "first");
      }
      return;
    }
    const primary = this.#store.primarySelectedId;
    if (primary !== null && this.#canFocus(primary)) {
      this.#setTabStop(primary, "selected");
    } else if (valid && this.#tabStopIs === "focused") {
      // Leaving the list and coming back returns to the region focused last.
    } else if (valid && this.#tabStopIs === "first" && changed !== undefined && !changed.includes(tabStop)) {
      this.#setTabStop(this.#firstFocusable([tabStop, ...changed]), "first");
    } else {
      this.#setTabStop(this.#firstFocusable(this.#regionElements.keys()), "first");
    }
  }

  /** The first region in focus order that the user can focus, among these, found without sorting them. */
  #firstFocusable(ids: Iterable<string>): string | undefined {
    let first: (FocusPlace & { id: string }) | undefined;
    for (const id of ids) {
      if (this.#canFocus(id)) {
        const place = focusPlace(this.#store.get(id)!, this.#geometry);
        if (first === undefined || compareFocusOrder(place, first) < 0) {
          first = { id, ...place };
        }
      }
    }
    return first?.id;
  }

  #setTabStop(id: string | undefined, is: "selected" | "focused" | "first"): void {
    this.#tabStopIs = is;
    if (id === this.#tabStop) {
      return;
    }
    const previous = this.#tabStop === undefined ? undefined : this.#regionElements.get(this.#tabStop);
    if (previous !== undefined) {
      previous.tabIndex = -1;
    }
    this.#tabStop = id;
    const next = id === undefined ? undefined : this.#regionElements.get(id);
    if (next !== undefined && this.#canFocus(id!)) {
      next.tabIndex = 0;
    }
  }

  /** Whether the user can focus a region here: it's shown, not hidden, and responds to the active tool. */
  #canFocus(id: string): boolean {
    const region = this.#store.get(id);
    return region !== undefined && this.#regionElements.has(id) && !region.hidden && this.#presentation.focusable
      && respondsToUser(region, this.#presentation.readOnly);
  }

  #focusableInFocusOrder(): PageRegion[] {
    const focusable = [...this.#regionElements.keys()].filter((id) => this.#canFocus(id))
      .map((id) => this.#store.get(id)!);
    return inFocusOrder(focusable, this.#geometry);
  }

  /** Handles appear only when one region is selected, because they resize that region alone. */
  #syncHandles(): void {
    this.#handlesElement.replaceChildren();
    this.#handlesFor = undefined;
    const [id, ...others] = this.#store.selectedIds;
    const selected = id === undefined || others.length > 0 ? undefined : this.#store.get(id);
    if (selected === undefined || !this.#isShown(selected) || selected.locked || selected.hidden
      || !respondsToUser(selected, this.#presentation.readOnly) || !this.#presentation.handles) {
      return;
    }
    for (const handle of handles) {
      const element = document.createElement("div");
      element.className = "tb-pdf-handle";
      element.dataset.handle = handle;
      element.dataset.handleFor = selected.id;
      this.#targets.set(element, { kind: "handle", id: selected.id, handle });
      this.#handlesElement.append(element);
    }
    this.#handlesFor = selected.id;
    const moved = this.#movedRegion;
    this.#positionHandles(moved?.id === selected.id ? moved.rect : selected.rect);
  }

  #positionHandles(rect: Rect): void {
    const percent = pageRectToPercent(this.#geometry, rect);
    // The stylesheet keeps the handles of a small region from covering its middle, at any zoom.
    const display = pageRectToDisplay(this.#geometry, rect);
    this.#handlesElement.style.setProperty("--tb-pdf-selected-width", `calc(var(--tb-pdf-unit) * ${display.width})`);
    this.#handlesElement.style.setProperty("--tb-pdf-selected-height", `calc(var(--tb-pdf-unit) * ${display.height})`);
    handles.forEach((handle, index) => {
      const element = this.#handlesElement.children[index] as HTMLElement;
      const left = handle.includes("w") ? 0 : handle.includes("e") ? 1 : 0.5;
      const top = handle.includes("n") ? 0 : handle.includes("s") ? 1 : 0.5;
      element.style.left = `${percent.x + percent.width * left}%`;
      element.style.top = `${percent.y + percent.height * top}%`;
    });
  }

  /**
   * Positions a region and its handles without touching its applied state, because that describes what the store
   * has, not a preview.
   */
  #placeRegion(id: string, rect: Rect): void {
    const element = this.#regionElements.get(id);
    if (element !== undefined) {
      this.#position(element, rect);
      if (this.#handlesFor === id) {
        this.#positionHandles(rect);
      }
    }
  }
}

/** Sets how a region is drawn, or on a page, how its regions are drawn unless they say otherwise. */
export function applyRegionStyle(element: HTMLElement, style: Readonly<RegionStyle> | undefined): void {
  element.style.setProperty("--tb-pdf-region-color", style?.color ?? "");
  element.style.setProperty("--tb-pdf-region-fill", style?.fill ?? "");
  element.style.setProperty("--tb-pdf-region-border-width", borderWidthCss(style?.borderWidth));
  element.style.setProperty("--tb-pdf-region-border-style", style?.borderStyle ?? "");
}

/** Gives a draft the kind, classes, color and border width its region will have, so it looks like that region. */
function styleDraft(element: HTMLElement, { kind, cssClass, style }: DrawDefaults): void {
  element.className = cssClass === undefined ? "tb-pdf-draft" : `tb-pdf-draft ${cssClass}`;
  if (kind !== undefined) {
    element.dataset.regionKind = kind;
  }
  element.style.setProperty("--tb-pdf-region-color", style?.color ?? "");
  element.style.setProperty("--tb-pdf-region-border-width", borderWidthCss(style?.borderWidth));
}

function guideElement(guide: Readonly<RegionGuide>, rotation: Rotation): HTMLElement {
  const element = document.createElement("div");
  element.className = "tb-pdf-guide";
  element.dataset.part = "guide";
  element.dataset.axis = guide.axis;
  element.dataset.fraction = String(guide.fraction);
  element.setAttribute("aria-hidden", "true");
  const shown = guideAsShown(guide, rotation);
  element.dataset.shownAxis = shown.axis;
  element.style.setProperty("--tb-pdf-guide-at", String(shown.fraction));
  if (guide.lineStyle !== undefined) {
    element.style.setProperty("--tb-pdf-guide-style", guide.lineStyle);
  }
  return element;
}

/**
 * Where a guide shows on its region's box at this rotation: its axis as shown, and its fraction of the box's width
 * from the left or of its height from the top. A quarter turn shows a vertical guide horizontally, and half and
 * three-quarter turns can count its fraction from the other edge.
 */
export function guideAsShown({ axis, fraction }: Pick<RegionGuide, "axis" | "fraction">,
  rotation: Rotation): Pick<RegionGuide, "axis" | "fraction"> {
  // On a unit page, the guide's end on the rectangle's top or left edge lands where the line shows.
  const end = pageToDisplay({ width: 1, height: 1, rotation }, axis === "vertical" ? { x: fraction, y: 0 }
    : { x: 0, y: fraction });
  const showsVertical = (axis === "vertical") === (rotation % 180 === 0);
  return showsVertical ? { axis: "vertical", fraction: end.x } : { axis: "horizontal", fraction: end.y };
}

/**
 * A border width as CSS. A number is in page units, which the page's --tb-pdf-unit turns into CSS pixels at the current
 * zoom, and a string is a CSS length already. Empty when there's none, so the stylesheet's default applies.
 */
export function borderWidthCss(width: RegionStyle["borderWidth"]): string {
  return typeof width === "number" ? `calc(var(--tb-pdf-unit) * ${width})` : width ?? "";
}

/** A region's place in focus order: its focusOrder, then its top-left corner as displayed. */
export interface FocusPlace {
  focusOrder: number;
  position: Point;
}

/** Compares by focusOrder, then in reading order. Negative when the first comes first. */
export function compareFocusOrder(first: FocusPlace, second: FocusPlace): number {
  return first.focusOrder - second.focusOrder || compareReadingOrder(first.position, second.position);
}

/** Where a region comes in focus order on a page shown with this geometry, so reading order follows the rotation. */
function focusPlace({ focusOrder, rect }: Pick<PageRegion, "focusOrder" | "rect">,
  geometry: PageGeometry): FocusPlace {
  return { focusOrder, position: pageRectToDisplay(geometry, rect) };
}

/** Puts regions in focus order, as their page is shown. */
export function inFocusOrder(regions: readonly PageRegion[], geometry: PageGeometry): PageRegion[] {
  return regions.map((region) => ({ region, ...focusPlace(region, geometry) }))
    .sort(compareFocusOrder)
    .map(({ region }) => region);
}

/** Reads back what formatRect wrote. */
function parseRect(value: string | undefined): Rect {
  const [x = 0, y = 0, width = 0, height = 0] = (value ?? "").split(",").map(Number);
  return { x, y, width, height };
}

/** A rectangle as data-page-rect shows it: x, y, width and height, to three decimal places at most. */
function formatRect({ x, y, width, height }: Rect): string {
  return [x, y, width, height].map((value) => String(Math.round(value * 1000) / 1000)).join(",");
}
