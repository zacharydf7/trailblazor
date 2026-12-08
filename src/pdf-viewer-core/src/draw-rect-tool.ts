import type { PageGeometry, Point, Rect } from "./geometry.js";
import { clampPoint, moveRect, rectFromCorners } from "./geometry.js";
import { KeyEditor } from "./key-editor.js";
import type { KeyPress } from "./keyboard-editing.js";
import { keyAction, rectAfterEdit } from "./keyboard-editing.js";
import type { RegionStore } from "./region-store.js";
import { SelectTool } from "./select-tool.js";
import type { DrawDefaults, RegionKeyPress, PointerInput, PointerPress, Preview, PressResult, Tool, ToolContext,
  ToolPresentation } from "./tool.js";
import { clickTolerance, finalRect, isClick } from "./tool.js";

/** The smallest width and height a drawn rectangle can have, in page units, so a click doesn't make one. */
const minimumDrawSize = clickTolerance;

/** Whether a rectangle is too small to draw, as a click's is. */
function tooSmall({ width, height }: Rect): boolean {
  return width < minimumDrawSize || height < minimumDrawSize;
}

/** What a key did to a rectangle drawn from the keyboard. */
export type KeyDrawStep = "moved" | "resized" | "kept" | "canceled";

/**
 * Draws a rectangle from where the pointer is pressed to where it's released, and leaves it with the store as a draft.
 * Unless the drawOverRegions option is on, a press on a region selects it and a drag moves it, as with the select
 * tool, so only a press elsewhere on the page draws. A click there, too small to draw anything, clears the selection.
 * It shows no resize handles, which would reach past a selected region's corners and edges and keep the user from
 * drawing right beside it. Keys still move and resize regions while it's active, so the user can adjust what they just
 * drew, but the keys that select, clear the selection or delete are left alone.
 */
export class DrawRectTool implements Tool {
  readonly #store: RegionStore;
  readonly #show: (preview: Preview | undefined) => void;
  /** Kept for its options, which are read at each use because they can change. */
  readonly #context: ToolContext;
  readonly #defaults: DrawDefaults;
  readonly #keys: KeyEditor;
  /** Handles presses on regions. */
  readonly #select: SelectTool;
  /**
   * A rectangle being drawn by a drag or, with the clickEditing option on, from the first corner a click left (carried
   * is true). While the next press is under way, that corner is kept in corner.
   */
  #draw: { page: number; start: Point; current: Point; carried: boolean; corner?: Point } | undefined;
  /** A rectangle drawn from the keyboard, until Enter keeps it or it's canceled. */
  #keyDraw: { page: number; rect: Rect } | undefined;

  /** The defaults are applied to every rectangle drawn. */
  constructor(context: ToolContext, defaults: DrawDefaults) {
    this.#store = context.store;
    this.#show = context.show;
    this.#context = context;
    this.#defaults = defaults;
    this.#keys = new KeyEditor(context, false);
    this.#select = new SelectTool(context);
  }

  get presentation(): ToolPresentation {
    const { drawOverRegions } = this.#context.options;
    return { pointer: drawOverRegions ? "page" : "regions-and-page", focusable: true, handles: false, readOnly: false };
  }

  get carrying(): boolean {
    return this.#draw?.carried === true || this.#draw?.corner !== undefined || this.#select.carrying;
  }

  pointerDown(input: PointerPress): PressResult {
    const corner = this.#draw?.carried ? this.#draw.start : undefined;
    if (corner === undefined
      && ((input.target !== undefined && !this.#context.options.drawOverRegions) || this.#select.carrying)) {
      return this.#select.pointerDown(input);
    }
    const { page, geometry, point } = input;
    const start = clampPoint(geometry, point);
    // After a click, a press that ends as a click puts the opposite corner there, and one that drags draws its own.
    this.#draw = { page, start, current: start, carried: false, corner };
    this.#showDraft();
    return { gesture: true };
  }

  cancelPress(): boolean {
    const corner = this.#draw?.corner;
    if (corner === undefined) {
      return this.#select.cancelPress();
    }
    this.#draw = { page: this.#draw!.page, start: corner, current: corner, carried: true };
    this.#showDraft();
    return true;
  }

  pointerMove(input: PointerInput): void {
    if (this.#draw === undefined) {
      this.#select.pointerMove(input);
      return;
    }
    this.#draw.current = clampPoint(input.geometry, input.point);
    this.#showDraft();
  }

  pointerUp(input: PointerInput): void {
    const draw = this.#draw;
    if (draw === undefined) {
      this.#select.pointerUp(input);
      return;
    }
    const end = clampPoint(input.geometry, input.point);
    if (draw.corner === undefined && tooSmall(rectFromCorners(draw.start, end))) {
      this.#store.select([], "user");
      if (this.#context.options.clickEditing && isClick(draw.start, input.point)) {
        // A click leaves its point as the first corner for the next click.
        draw.carried = true;
        return;
      }
    }
    this.#draw = undefined;
    this.#show(undefined);
    const rect = this.#pressRect(draw, end);
    if (!tooSmall(rect)) {
      const final = finalRect(input.geometry, rect, this.#context.options.roundCoordinates);
      this.#store.addDraft({ id: newRegionId(), page: draw.page, rect: final, ...this.#defaults });
    }
  }

  cancel(): boolean {
    const dragging = this.#select.cancel();
    const drawing = this.#draw !== undefined || this.#keyDraw !== undefined;
    this.#draw = undefined;
    this.#keyDraw = undefined;
    if (drawing) {
      this.#show(undefined);
    }
    return dragging || drawing;
  }

  /**
   * Starts drawing a rectangle from the keyboard, for users who can't drag, showing it at `rect` on the page. It ends
   * any drag under way.
   */
  startKeyDraw(page: number, geometry: PageGeometry, rect: Rect): void {
    this.cancel();
    const placed = moveRect(geometry, rect, 0, 0);
    this.#keyDraw = { page, rect: finalRect(geometry, placed, this.#context.options.roundCoordinates) };
    this.#showKeyDraft();
  }

  /**
   * A key while drawing from the keyboard. Arrow keys move the rectangle as they move a region with the move modifier
   * held, whether keyboard editing is on or not, and Shift with them resizes it. Enter keeps it, as releasing the
   * pointer keeps a drawn one, and Escape cancels it. Returns what the key did, with the rectangle, or undefined for
   * any other key.
   */
  keyDrawKey(press: KeyPress, geometry: PageGeometry): { step: KeyDrawStep; rect: Rect } | undefined {
    const draw = this.#keyDraw;
    if (draw === undefined) {
      return undefined;
    }
    if (press.key === "Escape") {
      this.cancel();
      return { step: "canceled", rect: draw.rect };
    }
    if (press.key === "Enter") {
      this.#keyDraw = undefined;
      this.#show(undefined);
      this.#store.addDraft({ id: newRegionId(), page: draw.page, rect: draw.rect, ...this.#defaults });
      return { step: "kept", rect: draw.rect };
    }
    const { options } = this.#context;
    const { key, shiftKey, ctrlKey, altKey, metaKey } = press;
    const held = { key, shiftKey, ctrlKey, altKey, metaKey, [`${options.keyboardMoveModifier}Key`]: true };
    const action = keyAction(held, { ...options, keyboardEditing: true });
    if (action?.kind !== "edit") {
      return undefined;
    }
    const edited = rectAfterEdit(geometry, draw.rect, action, minimumDrawSize);
    draw.rect = finalRect(geometry, edited, options.roundCoordinates);
    this.#showKeyDraft();
    return { step: action.resize ? "resized" : "moved", rect: draw.rect };
  }

  keyDown({ id, geometry, action }: RegionKeyPress): boolean {
    return this.#draw === undefined && !this.#select.dragging && action.kind === "edit"
      && this.#keys.edit(id, geometry, action);
  }

  endKeyEdit(): void {
    this.#keys.end();
  }

  regionsChanged(): void {
    this.#select.regionsChanged();
    this.#keys.regionsChanged();
  }

  /** Shows the rectangle from the first corner a click left, if any, until the press drags; then the drag's. */
  #showDraft(): void {
    const draw = this.#draw!;
    this.#show({ kind: "draft", page: draw.page, rect: this.#pressRect(draw, draw.current), defaults: this.#defaults });
  }

  /** The rectangle a press makes: from the first corner a click left while the press is a click, else its own. */
  #pressRect({ start, corner }: { start: Point; corner?: Point }, point: Point): Rect {
    return rectFromCorners(corner !== undefined && isClick(start, point) ? corner : start, point);
  }

  #showKeyDraft(): void {
    const { page, rect } = this.#keyDraw!;
    this.#show({ kind: "draft", page, rect, defaults: this.#defaults });
  }
}

/** A version 4 UUID, built by hand because crypto.randomUUID only exists on secure origins. */
function newRegionId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6]! & 0x0f) | 0x40;
  bytes[8] = (bytes[8]! & 0x3f) | 0x80;
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, "0")).join("");
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
