import type { KeyDrawStep } from "./draw-rect-tool.js";
import { DrawRectTool } from "./draw-rect-tool.js";
import type { Rect } from "./geometry.js";
import { fractionToPage } from "./geometry.js";
import { keyAction } from "./keyboard-editing.js";
import type { RegionStore } from "./region-store.js";
import type { RegionView } from "./region-view.js";
import { SelectTool } from "./select-tool.js";
import { windowOf } from "./windows.js";
import type { DrawDefaults, PointerInput, Preview, Tool, ToolContext, ToolOptions, ToolPresentation, ViewerTool }
  from "./tool.js";

/** With no tool, regions ignore the pointer and the keyboard. */
const inactive: ToolPresentation = { pointer: "none", focusable: false, handles: false, readOnly: false };

/** A displayed page, as the controller needs it. */
export interface InteractivePage {
  readonly pageNumber: number;
  readonly element: HTMLElement;
  readonly regions: RegionView;
}

/**
 * Turns one viewer's pointer and keyboard events into page-space input for the active tool, and shows the tool's
 * previews on the displayed pages. Its listeners are on the viewport, plus one on the window while a gesture is under
 * way.
 */
export class InteractionController {
  readonly #root: HTMLElement;
  readonly #pages = new Set<InteractivePage>();
  readonly #context: ToolContext & { options: ToolOptions };
  #tool: Tool | undefined;
  /**
   * The page a gesture's positions are measured against, the pointer making it, and what removes the gesture's window
   * listener.
   */
  #gesture: { page: InteractivePage; pointerId: number; listener: AbortController } | undefined;
  /** What removes the listener on the keyboard scope. */
  #scopeListener: AbortController | undefined;
  /** What removes the window listeners that end a run of keys that moved or resized a region. */
  #keyEditListener: AbortController | undefined;
  /** What a click left carried: its page, and what removes the listeners that follow the pointer for it. */
  #carry: { page: InteractivePage; listener: AbortController } | undefined;
  /** Tells screen reader users that a click picked something up, to put down with the next press. */
  readonly #announcePlacing: () => void;
  /** A rectangle drawn from the keyboard: its page, what removes its listeners, and what cancels it. */
  #keyDraw: { page: InteractivePage; listener: AbortController; cancel: () => void } | undefined;

  /**
   * A tool that wants a region deleted calls requestDelete with its id, and one that moved or resized a region with a
   * key calls announceEdit.
   */
  constructor(root: HTMLElement, store: RegionStore, options: ToolOptions,
    { requestDelete, announceEdit, announcePlacing }: Pick<ToolContext, "requestDelete" | "announceEdit">
      & { announcePlacing: () => void }) {
    this.#root = root;
    this.#announcePlacing = announcePlacing;
    this.#context = { store, show: (preview) => this.#show(preview), options, requestDelete, announceEdit };
    root.addEventListener("pointerdown", (event) => this.#onPointerDown(event));
    root.addEventListener("pointermove", (event) => this.#onPointerMove(event));
    root.addEventListener("pointerup", (event) => this.#onPointerUp(event));
    root.addEventListener("pointercancel", (event) => {
      // The browser took the pointer, as for a scroll.
      if (this.#gestureOf(event) !== undefined) {
        this.cancelPress();
      }
    });
    root.addEventListener("keydown", (event) => this.#onKeyDown(event));
    root.addEventListener("focusin", (event) => this.#onFocusIn(event));
  }

  /**
   * Cancels a press under way, as when the browser takes the pointer or a second finger starts a pinch. A region or
   * corner a click picked up stays picked up.
   */
  cancelPress(): void {
    if (this.#gesture === undefined) {
      return;
    }
    if (this.#tool?.cancelPress?.()) {
      this.#endGesture();
    } else {
      this.#cancelGesture();
    }
  }

  /** How regions and the page respond to the active tool. */
  get presentation(): ToolPresentation {
    return this.#tool?.presentation ?? inactive;
  }

  /**
   * Takes effect at once. A gesture under way carries on under the new options, but turning clickEditing off lets go of
   * what a click picked up. When the new options change what catches the pointer or whether handles show, the pages
   * update to match.
   */
  set options(options: ToolOptions) {
    const before = this.presentation;
    this.#context.options = options;
    if (this.#carry !== undefined && !options.clickEditing) {
      this.#cancelGesture();
    }
    const after = this.presentation;
    if (after.pointer !== before.pointer || after.handles !== before.handles) {
      for (const page of this.#pages) {
        page.regions.presentation = after;
      }
    }
  }

  /**
   * An element outside the viewer, such as the part of the application around it, where keys that move or resize an
   * region also work. They act on the selected region, unless focus is in a field that uses arrow keys itself, such as
   * a text box. Keys pressed while nothing has focus count as pressed there too. Null for none.
   */
  set keyboardScope(element: Element | null) {
    this.#scopeListener?.abort();
    this.#scopeListener = undefined;
    if (element !== null) {
      this.#scopeListener = new AbortController();
      const { signal } = this.#scopeListener;
      element.addEventListener("keydown", (event) => this.#onScopeKeyDown(event as KeyboardEvent), { signal });
      // With nothing focused, keys go to the body, which is outside any scope but the body itself.
      const { body, documentElement } = element.ownerDocument;
      element.ownerDocument.addEventListener("keydown", (event) => {
        const { target } = event;
        if ((target === body || target === documentElement) && !element.contains(target as Node)) {
          this.#onScopeKeyDown(event);
        }
      }, { signal });
    }
  }

  /**
   * Starts a tool, canceling any gesture the previous tool had under way. The draw tool applies the defaults. While
   * the viewer is read-only, whichever tool is chosen, the user can only select and edit the regions marked to stay
   * editable.
   */
  setTool(tool: ViewerTool, drawDefaults: DrawDefaults, readOnly: boolean): void {
    this.#endKeyEdit();
    this.#keyDraw?.cancel();
    this.#cancelGesture();
    const context = this.#context;
    this.#tool = readOnly ? new SelectTool(context, true)
      : tool === "select" ? new SelectTool(context)
        : tool === "draw-rect" ? new DrawRectTool(context, drawDefaults)
          : undefined;
    for (const page of this.#pages) {
      page.regions.presentation = this.presentation;
    }
  }

  /**
   * Starts drawing a rectangle from the keyboard on a page, at `rect`, if the draw tool is active, and returns whether
   * it started. Until Enter keeps it or Escape cancels it, keys in the window go to it first. A press of the pointer, or
   * focus leaving the viewport, cancels it. `onStep` hears what each key did.
   */
  startKeyDraw(page: InteractivePage, rect: Rect, onStep: (step: KeyDrawStep, rect: Rect) => void): boolean {
    const tool = this.#tool;
    if (!(tool instanceof DrawRectTool)) {
      return false;
    }
    this.#endKeyEdit();
    this.#endKeyDraw();
    this.#cancelGesture();
    tool.startKeyDraw(page.pageNumber, page.regions.geometry, rect);
    const listener = new AbortController();
    const { signal } = listener;
    const cancel = () => {
      this.#endKeyDraw();
      if (tool.cancel()) {
        onStep("canceled", rect);
      }
    };
    this.#keyDraw = { page, listener, cancel };
    windowOf(this.#root).addEventListener("keydown", (event) => {
      if (event.key === "Enter" && event.repeat) {
        // Still held from the button that started the drawing, so it mustn't keep the rectangle at once.
        event.preventDefault();
        event.stopPropagation();
        return;
      }
      // The page's geometry as it is now, since the page may have been rotated meanwhile.
      const result = tool.keyDrawKey(event, page.regions.geometry);
      if (result === undefined) {
        return;
      }
      event.preventDefault();
      event.stopPropagation();
      if (result.step === "kept" || result.step === "canceled") {
        this.#endKeyDraw();
      }
      onStep(result.step, result.rect);
    }, { signal, capture: true });
    windowOf(this.#root).addEventListener("pointerdown", cancel, { signal, capture: true });
    this.#root.addEventListener("focusout", (event) => {
      if (!this.#root.contains(event.relatedTarget as Node | null)) {
        cancel();
      }
    }, { signal });
    return true;
  }

  #endKeyDraw(): void {
    this.#keyDraw?.listener.abort();
    this.#keyDraw = undefined;
  }

  /** Starts taking input for a page, which should already show the current presentation. */
  attach(page: InteractivePage): void {
    this.#pages.add(page);
  }

  /** Stops taking input for a page, ending any gesture on it. */
  detach(page: InteractivePage): void {
    if (this.#gesture?.page === page || this.#carry?.page === page) {
      this.#cancelGesture();
    }
    if (this.#keyDraw?.page === page) {
      this.#keyDraw.cancel();
    }
    this.#pages.delete(page);
  }

  /** Call after every change to the store's regions, once the pages show it. */
  regionsChanged(): void {
    this.#tool?.regionsChanged?.();
  }

  #show(preview: Preview | undefined): void {
    for (const page of this.#pages) {
      page.regions.showPreview(preview);
    }
  }

  #onPointerDown(event: PointerEvent): void {
    const tool = this.#tool;
    const page = this.#pageOf(event.target);
    // A second finger on the screen isn't the primary pointer, and starts nothing.
    if (event.button !== 0 || !event.isPrimary || tool === undefined || page === undefined) {
      return;
    }
    // What a click carries is put down on its own page; a press on another page lets it go.
    if (this.#carry !== undefined && this.#carry.page !== page) {
      this.#cancelGesture();
    }
    const target = page.regions.targetOf(event.target);
    const { gesture, focus } = tool.pointerDown({ ...this.#pointerInput(page, event), target });
    if (!tool.carrying) {
      this.#endCarry();
    }
    if (gesture) {
      page.element.setPointerCapture(event.pointerId);
      this.#startGesture(page, event.pointerId);
    }
    // The browser would move focus only at mousedown, after an application in WebAssembly has heard of the selection and
    // may have moved focus itself.
    if (gesture || focus !== undefined) {
      event.preventDefault();
    }
    if (focus !== undefined) {
      page.regions.focus(focus);
    }
  }

  #onPointerMove(event: PointerEvent): void {
    const gesture = this.#gestureOf(event);
    if (gesture !== undefined) {
      this.#tool!.pointerMove(this.#pointerInput(gesture.page, event));
    }
  }

  #onPointerUp(event: PointerEvent): void {
    const gesture = this.#gestureOf(event);
    if (gesture !== undefined) {
      this.#endGesture();
      this.#tool!.pointerUp(this.#pointerInput(gesture.page, event));
      if (!this.#tool!.carrying) {
        this.#endCarry();
      } else if (this.#carry === undefined) {
        this.#startCarry(gesture.page);
      }
    }
  }

  /**
   * After a click picked something up, the pointer's moves show where it would go, with no button held, and the next
   * press puts it there. Escape, or a press outside the viewer's pages, lets it go.
   */
  #startCarry(page: InteractivePage): void {
    this.#endCarry();
    const listener = new AbortController();
    const { signal } = listener;
    this.#carry = { page, listener };
    // During the press that puts it down, the gesture already gets the moves.
    this.#root.addEventListener("pointermove", (event) => {
      if (this.#gesture === undefined) {
        this.#tool?.pointerMove(this.#pointerInput(page, event));
      }
    }, { signal });
    const view = windowOf(this.#root);
    view.addEventListener("keydown", (event) => this.#onWindowKeyDown(event), { signal, capture: true });
    view.addEventListener("pointerdown", (event) => {
      if (this.#pageOf(event.target) === undefined) {
        this.#cancelGesture();
      }
    }, { signal, capture: true });
    this.#announcePlacing();
  }

  /** A key the viewer acts on lets go of the region a click carries first, and then acts as it would. */
  #letGoForKey(): void {
    if (this.#carry !== undefined && this.#gesture === undefined && !this.#tool?.drawing) {
      this.#cancelGesture();
    }
  }

  #endCarry(): void {
    this.#carry?.listener.abort();
    this.#carry = undefined;
  }

  /**
   * The gesture under way, if the event is from the pointer making it. Another pointer, such as a second finger,
   * mustn't move or end it.
   */
  #gestureOf(event: PointerEvent): { page: InteractivePage } | undefined {
    const gesture = this.#gesture;
    return gesture?.pointerId === event.pointerId ? gesture : undefined;
  }

  /**
   * The window listener lives only as long as the gesture. It's on the window because a gesture doesn't always leave
   * focus inside the viewer, and in the capture phase so that canceling a gesture comes before anything a focused
   * region or the application does with the same key.
   */
  #startGesture(page: InteractivePage, pointerId: number): void {
    this.#endGesture();
    const listener = new AbortController();
    const { signal } = listener;
    windowOf(this.#root).addEventListener("keydown", (event) => this.#onWindowKeyDown(event),
      { signal, capture: true });
    this.#gesture = { page, pointerId, listener };
  }

  #endGesture(): void {
    this.#gesture?.listener.abort();
    this.#gesture = undefined;
  }

  /** Ends any gesture without changing anything, and returns whether one was under way. */
  #cancelGesture(): boolean {
    this.#endGesture();
    this.#endCarry();
    return this.#tool?.cancel() ?? false;
  }

  #onWindowKeyDown(event: KeyboardEvent): void {
    if (event.key === "Escape" && this.#cancelGesture()) {
      event.preventDefault();
      event.stopPropagation();
    }
  }

  #onFocusIn(event: FocusEvent): void {
    const page = this.#pageOf(event.target);
    const target = page?.regions.targetOf(event.target);
    if (target?.kind === "region") {
      page!.regions.noteFocus(target.id);
      this.#tool?.focus?.(target.id);
    }
  }

  /**
   * Keys on a focused region. Moving focus between regions belongs to the list, and everything else to the tool. Only
   * handled keys stop propagating, so a host application's own shortcuts keep working.
   */
  #onKeyDown(event: KeyboardEvent): void {
    keysInViewers.add(event);
    const page = this.#pageOf(event.target);
    const target = page?.regions.targetOf(event.target);
    const action = target?.kind === "region" ? keyAction(event, this.#context.options) : undefined;
    if (action === undefined) {
      return;
    }
    this.#letGoForKey();
    if (action.kind === "focus") {
      page!.regions.moveFocus(target!.id, action.to);
    } else if (event.repeat && (action.kind === "select" || action.kind === "clear")) {
      // A held Enter or Escape keeps repeating after it ends a drawing or a drag, and mustn't then select or clear.
    } else if (this.#tool?.keyDown?.({ id: target!.id, geometry: page!.regions.geometry, action })) {
      this.#startKeyEdit(action.kind);
    } else {
      // A move key the tool turns down, as on a locked region, still mustn't reach the browser, where Alt with an
      // arrow key goes back or forward in the browser's history.
      if (action.kind === "edit") {
        event.preventDefault();
      }
      return;
    }
    event.preventDefault();
    event.stopPropagation();
  }

  /**
   * Keys in the keyboard scope outside the viewer, which only move or resize the selected region. Like a key on a
   * focused region, one the tool turns down doesn't reach the browser either. They work even when something in the
   * scope has canceled their default action, as components often do with every key they see. To keep the viewer from
   * acting on a key, stop it from propagating before it reaches the scope, or before it reaches the document for a key
   * pressed while nothing has focus. Keys pressed in any viewer belong to that viewer. When several viewers listen in
   * the same place, the first that acts on a key keeps it from the others.
   */
  #onScopeKeyDown(event: KeyboardEvent): void {
    if (keysInViewers.has(event) || takesArrowKeys(event.target)) {
      return;
    }
    const action = keyAction(event, this.#context.options);
    const id = this.#context.store.primarySelectedId;
    const page = id === null ? undefined : [...this.#pages].find(({ regions }) => regions.shows(id));
    if (action?.kind !== "edit" || page === undefined) {
      return;
    }
    this.#letGoForKey();
    event.preventDefault();
    if (this.#tool?.keyDown?.({ id: id!, geometry: page.regions.geometry, action })) {
      this.#startKeyEdit(action.kind);
      event.stopImmediatePropagation();
    }
  }

  /**
   * After a key that edits a region, the run of keys goes on until the move modifier is released, a key other than
   * an edit or modifier key is pressed, the pointer is pressed or the window loses focus. The listeners are on the
   * window, in the capture phase, because those can happen anywhere and the run must end before anything else handles
   * them.
   */
  #startKeyEdit(kind: string): void {
    if (kind !== "edit" || this.#keyEditListener !== undefined) {
      return;
    }
    const listener = this.#keyEditListener = new AbortController();
    const options = { signal: listener.signal, capture: true };
    const end = () => this.#endKeyEdit();
    const view = windowOf(this.#root);
    view.addEventListener("keyup", (event) => {
      if (!event[`${this.#context.options.keyboardMoveModifier}Key`]) {
        end();
      }
    }, options);
    view.addEventListener("keydown", (event) => {
      if (!modifierKeys.has(event.key) && keyAction(event, this.#context.options)?.kind !== "edit") {
        end();
      }
    }, options);
    view.addEventListener("pointerdown", end, options);
    // Not in the capture phase, which would also catch each element that loses focus, not just the window.
    view.addEventListener("blur", end, { signal: listener.signal });
  }

  #endKeyEdit(): void {
    this.#keyEditListener?.abort();
    this.#keyEditListener = undefined;
    this.#tool?.endKeyEdit?.();
  }

  /** Ends any run of edit keys, and detaches from the keyboard scope, which can outlive the viewer. */
  dispose(): void {
    this.#endKeyEdit();
    this.#endCarry();
    this.#endKeyDraw();
    this.keyboardScope = null;
  }

  #pageOf(target: EventTarget | null): InteractivePage | undefined {
    for (const page of this.#pages) {
      if (page.element.contains(target as Node)) {
        return page;
      }
    }
    return undefined;
  }

  #pointerInput(page: InteractivePage, event: PointerEvent): PointerInput {
    const bounds = page.element.getBoundingClientRect();
    const x = (event.clientX - bounds.left) / bounds.width;
    const y = (event.clientY - bounds.top) / bounds.height;
    const { geometry } = page.regions;
    return { page: page.pageNumber, geometry, point: fractionToPage(geometry, x, y) };
  }
}

/** Modifier keys. Pressing one, or holding it until it repeats, doesn't end a run of edit keys. */
const modifierKeys = new Set(["Alt", "Control", "Meta", "Shift"]);

/**
 * Keys pressed inside a viewer. They belong to that viewer, even when it's inside another viewer's keyboard scope and
 * turns them down.
 */
const keysInViewers = new WeakSet<Event>();

/** Input types that don't use arrow keys, so the viewer's keys still work while one has focus. */
const inputsWithoutArrowKeys = new Set(["button", "checkbox", "color", "file", "image", "reset", "submit"]);

/**
 * Whether an element uses arrow keys itself, as a text box, list or slider does, so keys pressed in it belong to it
 * rather than to the viewer. A combobox counts too, because Alt with the down arrow opens its list. With the default
 * Alt modifier, other widgets, such as a tree, don't conflict, because they use arrow keys without it.
 */
function takesArrowKeys(target: EventTarget | null): boolean {
  // By name, since instanceof fails for an element of another window.
  const element = target as HTMLElement | null;
  if (element?.nodeType !== Node.ELEMENT_NODE) {
    return false;
  }
  if (element.localName === "input") {
    return !inputsWithoutArrowKeys.has((element as HTMLInputElement).type);
  }
  return element.isContentEditable || element.localName === "textarea" || element.localName === "select"
    || element.getAttribute("role") === "combobox";
}
