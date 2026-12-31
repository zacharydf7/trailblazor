import type { PageGeometry, Point, Rect, ResizeHandle } from "./geometry.js";
import { roundRect } from "./geometry.js";
import type { KeyAction, KeyOptions } from "./keyboard-editing.js";
import type { EditGesture, RegionStore, RegionStyle, PageRegion } from "./region-store.js";

export type ViewerTool = "select" | "draw-rect" | "none";

export interface DrawDefaults {
  style?: RegionStyle;
  label?: string;
  kind?: string;
  cssClass?: string;
  appData?: Readonly<Record<string, string>>;
}

/** What the pointer was pressed on: a region, or one of the selected region's resize handles. */
export type PointerTarget =
  | { kind: "region"; id: string }
  | { kind: "handle"; id: string; handle: ResizeHandle };

/** A pointer position, measured against one page. */
export interface PointerInput {
  page: number;
  /** The page's geometry when the input arrived. */
  geometry: PageGeometry;
  /** The position in page space. It isn't clamped, so during a drag it can be off the page. */
  point: Point;
}

export interface PointerPress extends PointerInput {
  target: PointerTarget | undefined;
}

/**
 * What a key does to a region: the focused one, or for a key pressed in the keyboard scope outside the viewer, the
 * selected one. Moving focus between regions isn't a tool's job, so it never arrives here.
 */
export interface RegionKeyPress {
  id: string;
  /** The geometry of the region's page. */
  geometry: PageGeometry;
  action: Exclude<KeyAction, { kind: "focus" }>;
}

/**
 * What a gesture shows before it finishes: a draft rectangle, styled with the defaults the drawn region will get, or
 * a region away from where the store has it.
 */
export type Preview =
  | { kind: "draft"; page: number; rect: Rect; defaults: DrawDefaults }
  | { kind: "region"; id: string; rect: Rect };

export interface PressResult {
  /** Whether a gesture started. The pointer's moves and release then go to the tool. */
  gesture: boolean;
  /** A region to focus. A press that asks for it stops the browser from moving focus itself. */
  focus?: string;
}

/** How regions and the page respond while a tool is active. */
export interface ToolPresentation {
  /**
   * What catches the pointer: regions and their handles, the whole page, regions and their handles with the page
   * everywhere else, or nothing.
   */
  pointer: "regions" | "page" | "regions-and-page" | "none";
  /**
   * Whether selectable regions can take focus. Tab reaches one of them at a time, the region list's single tab stop.
   */
  focusable: boolean;
  /** Whether the selected region shows resize handles. */
  handles: boolean;
  /** Whether the viewer is read-only, so that only regions marked editableWhenReadOnly respond. */
  readOnly: boolean;
}

/**
 * Whether a region responds to the user: it's selectable and not decorative, and while the viewer is read-only it's
 * marked to stay editable.
 */
export function respondsToUser(region: PageRegion, readOnly: boolean): boolean {
  return region.selectable && !region.decorative && (!readOnly || region.editableWhenReadOnly);
}

/** The viewer options that tools use. */
export interface ToolOptions extends KeyOptions {
  /** Whether a region that takes focus is selected too. */
  selectOnFocus: boolean;
  roundCoordinates: boolean;
  /** Whether the draw tool draws over regions, rather than selecting and moving them. */
  drawOverRegions: boolean;
  /** Whether clicks without a drag draw, move and resize regions. */
  clickEditing: boolean;
}

/** What a tool works with. It reads and changes regions only through the store, and never touches the DOM. */
export interface ToolContext {
  store: RegionStore;
  /** The viewer's options as they are now. They can change while a tool is active, even during a gesture. */
  readonly options: ToolOptions;
  /** Shows a gesture's preview, or clears it when given undefined, which puts regions back where the store has them. */
  show(preview: Preview | undefined): void;
  /** Asks for a region to be deleted, which the application may decide on itself. */
  requestDelete(id: string): void;
  /**
   * Tells screen reader users where a key moved a region or what size it made it, which they otherwise can't
   * perceive. The rectangle is the one shown, which the store gets when the run of keys ends.
   */
  announceEdit(id: string, rect: Rect, resized: boolean): void;
}

/**
 * A way of working with regions, such as selecting or drawing. A tool owns its gesture's state and commits through the
 * store. It gets input in page space, so it can be tested without a browser.
 */
export interface Tool {
  readonly presentation: ToolPresentation;
  pointerDown(input: PointerPress): PressResult;
  pointerMove(input: PointerInput): void;
  /** Finishes the gesture. The release position counts, even if no move came before it. */
  pointerUp(input: PointerInput): void;
  /** Ends any gesture without changing anything. Returns whether one was under way. */
  cancel(): boolean;
  /**
   * Whether a click without a drag left something carried, for users who can't drag: a region or handle to place, or
   * a rectangle's first corner. The pointer's moves then go to pointerMove without a press, and the release of the
   * next press on the same page puts it down.
   */
  readonly carrying?: boolean;
  /** Whether a rectangle is being drawn, during which keys and focus leave the regions alone. */
  readonly drawing?: boolean;
  /**
   * Drops the press under way, as when the browser takes the pointer to scroll, and keeps what a click carries.
   * Returns whether something is still carried; when nothing was, the controller cancels the gesture as usual.
   */
  cancelPress?(): boolean;
  /** Called when a region takes focus. */
  focus?(id: string): void;
  /**
   * Called after every change to the store's regions, so a gesture can end right away if its region was removed or
   * left the page.
   */
  regionsChanged?(): void;
  /** Returns whether the tool handled the key. A key it doesn't handle goes on to the host application. */
  keyDown?(input: RegionKeyPress): boolean;
  /** Ends a run of keys that moved or resized a region, which the store then gets as one change. */
  endKeyEdit?(): void;
}

/** How far, in page units each way, a press can move and still count as a click, as a wobbling hand or a tap does. */
export const clickTolerance = 2;

/** Whether a press that went from one point to the other hardly moved, so it's a click. A long, thin one is a drag. */
export function isClick(from: Point, to: Point): boolean {
  return Math.abs(to.x - from.x) <= clickTolerance && Math.abs(to.y - from.y) <= clickTolerance;
}

/** The smallest width and height a resize leaves, in page units. A line can keep none, so a straight one stays so. */
export function minimumResizeSize(region: PageRegion): number {
  return region.shape === "line" ? 0 : 1;
}

/** Whether a rectangle still shows: a line may lose its width or its height, but not both. */
export function hasSize(rect: Rect): boolean {
  return rect.width > 0 || rect.height > 0;
}

/** Whether an edit's region was removed, hidden or moved to another page since the edit began. */
export function isGone(store: RegionStore, { id, page }: { id: string; page: number | null }): boolean {
  const region = store.get(id);
  return region?.page !== page || region.hidden;
}

/** A rectangle the user made, rounded to whole page units when coordinate rounding is on. */
export function finalRect(geometry: PageGeometry, rect: Rect, roundCoordinates: boolean): Rect {
  return roundCoordinates ? roundRect(geometry, rect) : rect;
}

/**
 * Stores the rectangle the user gave a region. One that rounds back to the rectangle the region has isn't a change,
 * so it doesn't reach the store.
 */
export function commitRect(store: RegionStore, id: string, rect: Rect, gesture: EditGesture, geometry: PageGeometry,
  roundCoordinates: boolean): void {
  const final = finalRect(geometry, rect, roundCoordinates);
  const current = store.get(id)!.rect;
  if (final.x !== current.x || final.y !== current.y || final.width !== current.width
    || final.height !== current.height) {
    store.update(id, { rect: final }, "user", gesture);
  }
}
