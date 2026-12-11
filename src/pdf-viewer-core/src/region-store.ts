import type { Rect } from "./geometry.js";

/** How a region's border is drawn. */
export type BorderStyle = "solid" | "dashed" | "dotted" | "double";

export interface RegionStyle {
  /** Border color, as any CSS color. */
  color?: string;
  /** Fill color, as any CSS color. */
  fill?: string;
  /**
   * Border width: a number in the coordinates regions use, which scales with the zoom like the page, or any CSS
   * length, which stays the same on screen. The border is drawn inside the rectangle, so its outer edge is the
   * rectangle's edge.
   */
  borderWidth?: string | number;
  /**
   * How the border is drawn. Defaults to "solid". Unlike color, it survives high contrast modes, which replace every
   * border's color with the same system color, so it can tell kinds of region apart there.
   */
  borderStyle?: BorderStyle;
}

/**
 * A line a region draws inside its rectangle, such as a table's column or row separator, in the region's border color
 * and width. It's part of the region's element, so it follows the region live in a drag or resize.
 */
export interface RegionGuide {
  /** "vertical" runs from the rectangle's top edge to its bottom, and "horizontal" from its left edge to its right. */
  readonly axis: "vertical" | "horizontal";
  /**
   * Where the line is, from 0 to 1: a fraction of the unrotated rectangle's width from its left edge for a vertical
   * line, or of its height from its top edge for a horizontal one.
   */
  readonly fraction: number;
  /** How the line is drawn. Defaults to "solid". */
  readonly lineStyle?: BorderStyle;
}

/**
 * An app-defined region on a page. Its rectangle is in the viewer's coordinates, which are page space by default, as
 * described in geometry.ts. The store's regions are frozen, so a change always goes through the store.
 */
export interface PageRegion {
  readonly id: string;
  /** The region's page, or null to show it on whichever page is displayed. */
  readonly page: number | null;
  readonly rect: Readonly<Rect>;
  /**
   * The region's shape: its rectangle, or a line from the rectangle's top-left corner to its bottom-right, which is
   * horizontal or vertical when the rectangle has no height or width.
   */
  readonly shape: "rect" | "line";
  /** The application's own category for this region, such as "heading", shown as data-region-kind. */
  readonly kind?: string;
  /** A locked region can be selected, but not moved, resized or deleted by the user. */
  readonly locked: boolean;
  /** An unselectable region is displayed, but ignores pointer and keyboard input. */
  readonly selectable: boolean;
  /** A hidden region is neither visible nor reachable by pointer or keyboard, and keeps the rest of its state. */
  readonly hidden: boolean;
  /**
   * A decorative region is drawn, but hidden from assistive technology and left out of its page's region list and
   * numbering. The user can't focus, select or press it.
   */
  readonly decorative: boolean;
  /**
   * Whether the user can still select and edit the region while the viewer is read-only, as with a rectangle a dialog
   * puts on the page for the user to adjust.
   */
  readonly editableWhenReadOnly: boolean;
  /**
   * The region's place in the order the arrow keys move focus through its page's regions. Lower values come first,
   * and ties follow reading order. Defaults to 0, so regions follow reading order unless the application gives its own
   * order, such as a list's.
   */
  readonly focusOrder: number;
  /** The accessible name. Without one, it's "Region 3 on page 2" or similar, with a number unique on its page. */
  readonly label?: string;
  /** Classes from the application's own CSS, separated by spaces, so it can style states such as emphasis. */
  readonly cssClass?: string;
  /**
   * The application's own values, shown as data-app-* attributes so tests can find regions by them. Keys start with a
   * lowercase letter and contain only lowercase letters, digits and hyphens.
   */
  readonly appData?: Readonly<Record<string, string>>;
  readonly style?: Readonly<RegionStyle>;
  /** Lines drawn inside the rectangle. Only the "rect" shape draws them. */
  readonly guides?: readonly Readonly<RegionGuide>[];
}

export type NewPageRegion = Pick<PageRegion, "id" | "page" | "rect"> & Partial<PageRegion>;

export type RegionPatch = Partial<Omit<PageRegion, "id">>;

/** Whether a change came from the person using the viewer or from the host application's code. */
export type ChangeOrigin = "user" | "api";

/**
 * How the user changed a region's rectangle: "move" by dragging it, "resize" by dragging a handle or with the move
 * modifier, Shift and arrow keys, and "nudge" with the move modifier and arrow keys, or through moveRegionBy on the
 * element. The arrow keys pressed while the move modifier stays down are one change.
 */
export type EditGesture = "move" | "resize" | "nudge";

interface Change {
  /** Counts every change to regions and selection, so a listener can tell which of two is newer. */
  sequence: number;
  origin: ChangeOrigin;
}

export interface RegionUpdate {
  region: PageRegion;
  /** The region as it was before this change. */
  previous: PageRegion;
  /** Present when the user changed the rectangle. */
  gesture?: EditGesture;
}

/** One change to the store's regions, however many regions it touched. Removed regions are as they were. */
export interface RegionsChanged extends Change {
  added: readonly PageRegion[];
  updated: readonly RegionUpdate[];
  removed: readonly PageRegion[];
}

/** Several changes applied as one, so listeners hear of them once. */
export interface RegionBatch {
  /** Regions to add, or to replace whole where the id exists. One that equals the stored region changes nothing. */
  upsert?: readonly NewPageRegion[];
  /** Ids to remove. Ids that don't exist are ignored. */
  remove?: readonly string[];
  /**
   * The sequence of the latest change the sender had heard of. When it's set, the batch leaves alone any region the
   * user changed after that, so a batch sent before the sender heard of a user's edit can't undo it.
   */
  basedOn?: number;
}

export interface SelectionChanged extends Change {
  /** Every selected region, in the order selected. */
  ids: readonly string[];
  /** The region selected last, or null when nothing is selected. */
  primaryId: string | null;
}

export interface RegionStoreListener {
  onChanged(change: RegionsChanged): void;
  onSelectionChanged(change: SelectionChanged): void;
  /** The user finished drawing a region, which the store now holds as a draft. */
  onDraftAdded(draft: PageRegion): void;
  /** A draft became a region, or was discarded. */
  onDraftResolved(id: string, committed: boolean): void;
}

/** Whether a region shows on a page: its own, or any page for a region that isn't tied to one. */
export function isOnPage(region: PageRegion, page: number): boolean {
  return region.page === null || region.page === page;
}

/** Holds every region in the document, including those on pages that are not currently displayed. */
export class RegionStore {
  readonly #regions = new Map<string, PageRegion>();
  /** What the user has drawn that isn't a region yet. A draft can't be read, changed or selected as a region. */
  readonly #drafts = new Map<string, PageRegion>();
  readonly #listener: RegionStoreListener;
  /** The sequence of the user's latest change to each region, removals included, for batches that give basedOn. */
  readonly #userChanges = new Map<string, number>();
  #selectedIds: readonly string[] = Object.freeze([]);
  /** The same ids, for looking one up without scanning the list. */
  #selectedSet: ReadonlySet<string> = new Set();
  #sequence = 0;

  constructor(listener: RegionStoreListener) {
    this.#listener = listener;
  }

  get selectedIds(): readonly string[] {
    return this.#selectedIds;
  }

  get primarySelectedId(): string | null {
    return this.#selectedIds.at(-1) ?? null;
  }

  isSelected(id: string): boolean {
    return this.#selectedSet.has(id);
  }

  get(id: string): PageRegion | undefined {
    return this.#regions.get(id);
  }

  all(): PageRegion[] {
    return [...this.#regions.values()];
  }

  forPage(page: number): PageRegion[] {
    return this.all().filter((region) => isOnPage(region, page));
  }

  add(region: NewPageRegion, origin: ChangeOrigin): PageRegion {
    if (this.#regions.has(region.id)) {
      throw new Error(`A region with id "${region.id}" already exists.`);
    }
    const added = frozenRegion(region);
    this.#commit([added], [], [], origin);
    return added;
  }

  update(id: string, patch: RegionPatch, origin: ChangeOrigin, gesture?: EditGesture): PageRegion {
    const previous = this.#require(id);
    const region = frozenRegion({ ...previous, ...patch });
    this.#commit([], [{ region, previous, gesture }], [], origin);
    return region;
  }

  /** Adds a region, or replaces the one with its id. */
  upsert(region: NewPageRegion, origin: ChangeOrigin): PageRegion {
    this.apply({ upsert: [region] }, origin);
    return this.#regions.get(region.id)!;
  }

  /** Removes a region if it exists, and returns whether it did. */
  remove(id: string, origin: ChangeOrigin): boolean {
    const existing = this.#regions.get(id);
    if (existing !== undefined) {
      this.#commit([], [], [existing], origin);
    }
    return existing !== undefined;
  }

  /** Applies a batch as one change. Nothing changes if any region in it is invalid. */
  apply({ upsert = [], remove = [], basedOn }: RegionBatch, origin: ChangeOrigin): void {
    const incoming = upsert.map(frozenRegion);
    const ids = new Set(incoming.map((region) => region.id));
    if (ids.size !== incoming.length) {
      throw new Error("Region ids must be unique.");
    }
    const both = remove.find((id) => ids.has(id));
    if (both !== undefined) {
      throw new Error(`Region "${both}" can't be both upserted and removed.`);
    }
    const changedSince = (id: string) => basedOn !== undefined && (this.#userChanges.get(id) ?? 0) > basedOn;

    const added: PageRegion[] = [];
    const updated: RegionUpdate[] = [];
    for (const region of incoming) {
      const previous = this.#regions.get(region.id);
      if (changedSince(region.id)) {
        continue;
      }
      if (previous === undefined) {
        added.push(region);
      } else if (!sameValue(previous, region)) {
        updated.push({ region, previous });
      }
    }
    const removed = [...new Set(remove)].filter((id) => !changedSince(id))
      .flatMap((id) => this.#regions.get(id) ?? []);
    if (basedOn !== undefined) {
      this.#forgetUserChangesUpTo(basedOn);
    }
    this.#commit(added, updated, removed, origin);
  }

  /** Makes these the only regions, as one change. Selected regions that still exist stay selected. */
  replaceAll(regions: readonly NewPageRegion[], origin: ChangeOrigin): void {
    const kept = new Set(regions.map((region) => region.id));
    this.apply({ upsert: regions, remove: [...this.#regions.keys()].filter((id) => !kept.has(id)) }, origin);
  }

  /**
   * Removes every region, discards every draft and forgets which regions the user changed, for when their document
   * closes. A batch for the next document must not skip an id just because the user edited a region with that id in
   * the last one.
   */
  clear(origin: ChangeOrigin): void {
    this.replaceAll([], origin);
    this.#userChanges.clear();
    for (const id of [...this.#drafts.keys()]) {
      this.discardDraft(id);
    }
  }

  draftsForPage(page: number): PageRegion[] {
    return [...this.#drafts.values()].filter((draft) => draft.page === page);
  }

  /**
   * Holds a region the user drew as a draft. It becomes a region when it's committed, or when a region with its id
   * is added, which is how an application keeps it under values of its own.
   */
  addDraft(region: NewPageRegion): void {
    const draft = frozenRegion(region);
    this.#drafts.set(draft.id, draft);
    this.#listener.onDraftAdded(draft);
  }

  /** Adds a draft as a region, reported as a change the user made. Returns whether there was such a draft. */
  commitDraft(id: string): boolean {
    const draft = this.#drafts.get(id);
    if (draft !== undefined) {
      this.#commit([draft], [], [], "user");
    }
    return draft !== undefined;
  }

  /** Drops a draft without adding anything. Returns whether there was such a draft. */
  discardDraft(id: string): boolean {
    const existed = this.#drafts.delete(id);
    if (existed) {
      this.#listener.onDraftResolved(id, false);
    }
    return existed;
  }

  /** Selects exactly these regions. A repeated id counts once, at its first position. */
  select(ids: readonly string[], origin: ChangeOrigin): void {
    const unique = new Set(ids);
    // Frozen, because listeners and callers get this same array.
    const selected = Object.freeze([...unique]);
    selected.forEach((id) => this.#require(id));
    const current = this.#selectedIds;
    if (selected.length === current.length && selected.every((id, index) => id === current[index])) {
      return;
    }
    this.#selectedIds = selected;
    this.#selectedSet = unique;
    this.#listener.onSelectionChanged({
      sequence: ++this.#sequence, origin, ids: selected, primaryId: this.primarySelectedId,
    });
  }

  /**
   * Stores a change and reports it once. Removed regions leave the selection first, as a change of its own, and
   * drafts the change committed are reported after it.
   */
  #commit(added: PageRegion[], updated: RegionUpdate[], removed: PageRegion[], origin: ChangeOrigin): void {
    if (added.length + updated.length + removed.length === 0) {
      return;
    }
    if (removed.some(({ id }) => this.#selectedSet.has(id))) {
      const gone = new Set(removed.map(({ id }) => id));
      this.select(this.#selectedIds.filter((id) => !gone.has(id)), origin);
    }
    // An added region with a draft's id is that draft, committed.
    const committed = this.#drafts.size === 0 ? [] : added.filter(({ id }) => this.#drafts.delete(id));
    const sequence = ++this.#sequence;
    // Most changes touch one region, so this avoids building lists just to walk them.
    const noteUserChange = origin === "user" ? (id: string) => this.#userChanges.set(id, sequence) : undefined;
    for (const { id } of removed) {
      this.#regions.delete(id);
      noteUserChange?.(id);
    }
    for (const region of added) {
      this.#regions.set(region.id, region);
      noteUserChange?.(region.id);
    }
    for (const { region } of updated) {
      this.#regions.set(region.id, region);
      noteUserChange?.(region.id);
    }
    this.#listener.onChanged({ sequence, origin, added, updated, removed });
    for (const { id } of committed) {
      this.#listener.onDraftResolved(id, true);
    }
  }

  /** A sender that has heard of a change won't send a batch based on anything older, so it needn't be kept. */
  #forgetUserChangesUpTo(sequence: number): void {
    for (const [id, changed] of this.#userChanges) {
      if (changed <= sequence) {
        this.#userChanges.delete(id);
      }
    }
  }

  #require(id: string): PageRegion {
    const region = this.#regions.get(id);
    if (region === undefined) {
      throw new Error(`No region with id "${id}" exists.`);
    }
    return region;
  }
}

/** Whether two values hold the same plain data, treating a missing property like an undefined one. */
function sameValue(a: unknown, b: unknown): boolean {
  if (a === b) {
    return true;
  }
  if (typeof a !== "object" || typeof b !== "object" || a === null || b === null) {
    return false;
  }
  const first = a as Record<string, unknown>;
  const second = b as Record<string, unknown>;
  return [...new Set([...Object.keys(first), ...Object.keys(second)])]
    .every((key) => sameValue(first[key], second[key]));
}

const appDataKey = /^[a-z][a-z0-9-]*$/;

/** A frozen copy with defaults filled in, so neither the caller's region nor a listener can change what's stored. */
function frozenRegion(region: NewPageRegion): PageRegion {
  return Object.freeze({
    shape: "rect",
    locked: false,
    selectable: true,
    hidden: false,
    decorative: false,
    editableWhenReadOnly: false,
    focusOrder: 0,
    ...region,
    rect: Object.freeze({ ...region.rect }),
    ...(region.style !== undefined && { style: Object.freeze({ ...region.style }) }),
    ...(region.appData !== undefined && { appData: frozenAppData(region.appData) }),
    ...(region.guides !== undefined && { guides: frozenGuides(region.id, region.guides) }),
  });
}

/** Keys become attribute names, so they're checked when given, rather than failing when the region is displayed. */
export function checkAppDataKeys(appData: Readonly<Record<string, string>>): void {
  for (const key of Object.keys(appData)) {
    if (!appDataKey.test(key)) {
      throw new Error(`App data key "${key}" must start with a lowercase letter and contain only lowercase letters, `
        + "digits and hyphens.");
    }
  }
}

function frozenAppData(appData: Readonly<Record<string, string>>): Readonly<Record<string, string>> {
  checkAppDataKeys(appData);
  return Object.freeze({ ...appData });
}

function frozenGuides(id: string, guides: readonly Readonly<RegionGuide>[]): readonly Readonly<RegionGuide>[] {
  for (const { fraction } of guides) {
    if (!(fraction >= 0 && fraction <= 1)) {
      throw new Error(`Region "${id}" has a guide at ${fraction}, but a fraction must be from 0 to 1.`);
    }
  }
  return Object.freeze(guides.map((guide) => Object.freeze({ ...guide })));
}
