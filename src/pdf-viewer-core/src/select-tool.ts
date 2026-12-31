import type { Point, Rect, ResizeHandle, Rotation } from "./geometry.js";
import { moveRect, pageToDisplay, resizeRectBy } from "./geometry.js";
import { KeyEditor } from "./key-editor.js";
import type { RegionStore } from "./region-store.js";
import type { RegionKeyPress, PointerInput, PointerPress, Preview, PressResult, Tool, ToolContext, ToolPresentation }
  from "./tool.js";
import { commitRect, hasSize, isClick, isGone, minimumResizeSize, respondsToUser } from "./tool.js";

interface DragBase {
  id: string;
  /** The region's page, or null for a region on every page, so the drag ends if that changes. */
  page: number | null;
  /** Where the pointer was pressed, in display space at this rotation, so a turn of the page ends the drag. */
  start: Point;
  rotation: Rotation;
  original: Rect;
  rect: Rect;
  moved: boolean;
  /** Whether a click without a drag picked it up, so the next press's release puts it down. */
  carried: boolean;
  /** Whether the press that will put it down is under way. */
  placing: boolean;
  /** Whether a click without a drag would pick it up: always for a handle, and for a region already selected. */
  pickable: boolean;
}

type Drag = (DragBase & { kind: "move" })
  | (DragBase & { kind: "resize"; handle: ResizeHandle; minimumSize: number });

/**
 * Selects regions, drags them to move them, drags their handles to resize them, and edits the focused region with the
 * keyboard. Pressing empty page area clears the selection. In a read-only viewer it does all that only for regions
 * marked editableWhenReadOnly, and an empty press leaves the selection alone. For users who can't
 * drag, the clickEditing option lets a click on a handle, or on a region that was already selected, pick it up, and the
 * next press put it where it's pressed.
 */
export class SelectTool implements Tool {
  readonly presentation: ToolPresentation;
  readonly #readOnly: boolean;
  readonly #store: RegionStore;
  readonly #show: (preview: Preview | undefined) => void;
  /** Kept for its options, which are read at each use because they can change. */
  readonly #context: ToolContext;
  readonly #keys: KeyEditor;
  #drag: Drag | undefined;

  constructor(context: ToolContext, readOnly = false) {
    this.presentation = { pointer: "regions", focusable: true, handles: true, readOnly };
    this.#readOnly = readOnly;
    this.#store = context.store;
    this.#show = context.show;
    this.#context = context;
    this.#keys = new KeyEditor(context, readOnly);
  }

  get carrying(): boolean {
    return this.#drag?.carried === true;
  }

  pointerDown(input: PointerPress): PressResult {
    const carried = this.#drag;
    if (carried?.carried) {
      // A press on another region, or on a page turned since, lets it go, and acts as a press does.
      if ((carried.kind === "move" && input.target !== undefined && input.target.id !== carried.id)
        || input.geometry.rotation !== carried.rotation) {
        this.cancel();
      } else {
        carried.placing = true;
        this.pointerMove(input);
        return { gesture: true, focus: carried.id };
      }
    }
    const { geometry, point, target } = input;
    if (target === undefined) {
      if (!this.#readOnly) {
        this.#store.select([], "user");
      }
      return { gesture: false };
    }
    const region = this.#store.get(target.id)!;
    if (!respondsToUser(region, this.#readOnly)) {
      return { gesture: false };
    }
    const { id, page, rect } = region;
    const start = pageToDisplay(geometry, point);
    if (target.kind === "handle") {
      this.#drag = { kind: "resize", handle: target.handle, minimumSize: minimumResizeSize(region), id, page, start,
        rotation: geometry.rotation, original: rect, rect, moved: false, carried: false, placing: false,
        pickable: true };
      return { gesture: true, focus: id };
    }
    const wasSelected = this.#store.isSelected(id);
    this.#store.select([id], "user");
    if (region.locked) {
      return { gesture: false, focus: id };
    }
    // A click on a region that was already selected picks it up; the first click only selects it.
    this.#drag = { kind: "move", id, page, start, rotation: geometry.rotation, original: rect, rect, moved: false,
      carried: false, placing: false, pickable: wasSelected };
    return { gesture: true, focus: id };
  }

  pointerMove(input: PointerInput): void {
    const drag = this.#drag;
    if (drag !== undefined && input.geometry.rotation !== drag.rotation) {
      this.cancel();
    } else if (drag !== undefined) {
      this.#follow(drag, input);
      if (drag.moved) {
        this.#show({ kind: "region", id: drag.id, rect: drag.rect });
      }
    }
  }

  pointerUp(input: PointerInput): void {
    const drag = this.#drag;
    if (drag === undefined) {
      return;
    }
    if (input.geometry.rotation !== drag.rotation) {
      this.cancel();
      return;
    }
    this.#follow(drag, input);
    if (drag.pickable && !drag.placing && isClick(drag.start, pageToDisplay(input.geometry, input.point))) {
      // A click without a drag, even one that wobbles a little, picks the region or handle up, to put down with the
      // next press.
      if (!this.#context.options.clickEditing) {
        this.cancel();
        return;
      }
      drag.carried = true;
      if (drag.moved) {
        drag.moved = false;
        drag.rect = drag.original;
        this.#show(undefined);
      }
      return;
    }
    this.#drag = undefined;
    if (drag.moved) {
      // Cleared first, so listeners of the change see the region where the store has it.
      this.#show(undefined);
      commitRect(this.#store, drag.id, drag.rect, drag.kind, input.geometry, this.#context.options.roundCoordinates);
    }
  }

  cancel(): boolean {
    const drag = this.#drag;
    this.#drag = undefined;
    if (drag?.moved) {
      this.#show(undefined);
    }
    return drag !== undefined;
  }

  cancelPress(): boolean {
    const drag = this.#drag;
    if (drag?.placing) {
      drag.placing = false;
      return true;
    }
    return false;
  }

  /**
   * Focusing a region selects it only when the options ask for that, so moving focus through the regions changes
   * nothing. A press selects through pointerDown instead.
   */
  focus(id: string): void {
    const region = this.#store.get(id);
    if (this.#context.options.selectOnFocus && region !== undefined && respondsToUser(region, this.#readOnly)) {
      this.#store.select([id], "user");
    }
  }

  /**
   * A drag ends without a change once its region is removed, moved to another page or hidden, even if it comes back.
   */
  regionsChanged(): void {
    const drag = this.#drag;
    if (drag !== undefined && isGone(this.#store, drag)) {
      this.cancel();
    }
    this.#keys.regionsChanged();
  }

  /**
   * Selects, clears or deletes, and leaves edits to KeyEditor. A locked region can be selected, but not deleted or
   * edited. With nothing selected there's nothing to clear, so the key goes on to the host, such as to close a dialog.
   */
  keyDown({ id, geometry, action }: RegionKeyPress): boolean {
    const region = this.#store.get(id);
    if (this.#drag !== undefined || region === undefined || region.hidden || !respondsToUser(region, this.#readOnly)) {
      return false;
    }
    if (action.kind === "clear" && this.#store.selectedIds.length === 0) {
      return false;
    }
    if (action.kind === "select" || action.kind === "clear") {
      this.#store.select(action.kind === "select" ? [id] : [], "user");
      return true;
    }
    if (region.locked) {
      return false;
    }
    if (action.kind === "delete") {
      this.#context.requestDelete(id);
      return true;
    }
    return this.#keys.edit(id, geometry, action);
  }

  endKeyEdit(): void {
    this.#keys.end();
  }

  #follow(drag: Drag, { geometry, point }: PointerInput): void {
    const position = pageToDisplay(geometry, point);
    const deltaX = position.x - drag.start.x;
    const deltaY = position.y - drag.start.y;
    // Converting a rectangle to display space and back can change it by rounding error, so a click must not convert.
    if (deltaX === 0 && deltaY === 0 && !drag.moved) {
      return;
    }
    drag.moved = true;
    const rect = drag.kind === "move"
      ? moveRect(geometry, drag.original, deltaX, deltaY)
      : resizeRectBy(geometry, drag.original, drag.handle, deltaX, deltaY, drag.minimumSize);
    if (hasSize(rect)) {
      drag.rect = rect;
    }
  }
}
