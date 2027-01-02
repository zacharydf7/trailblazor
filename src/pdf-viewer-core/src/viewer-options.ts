import type { KeyModifier } from "./keyboard-editing.js";
import type { PageSpread } from "./spreads.js";

export type ZoomSetting = number | "fit-width" | "fit-page";

/**
 * Which colors pages are drawn in. "original" is the document's own. "dark" is light text on dark paper, in the colors
 * of --tb-pdf-dark-paper and --tb-pdf-dark-text. "theme" is dark while the color scheme around the viewer is dark.
 */
export type PageColorsMode = "original" | "dark" | "theme";

/**
 * How pages are laid out. "continuous" scrolls through every page in one column. "single-page" shows one page or
 * spread at a time, and the viewer turns pages only when asked to.
 */
export type PageLayout = "continuous" | "single-page";

export interface ViewerOptions {
  /**
   * How pages are laid out. A change takes effect at once, keeping the current page, and ends any gesture in progress.
   * Defaults to "continuous".
   */
  layout?: PageLayout;
  /**
   * Which pages show side by side, in either layout. The fit zooms then fit both pages. A change takes effect as a new
   * layout does. Defaults to "none".
   */
  spread?: PageSpread;
  /**
   * How many bytes the pages' canvases may hold together, at four bytes a pixel. In the continuous layout, pages out of
   * view keep their canvases only while they fit, and the farthest are unmounted first. In the single-page layout, the
   * pages before and after the one shown are painted ahead only while they fit. Pages in view always get a canvas, so a
   * few large pages at a high zoom can take more. A value that isn't a positive number is ignored. Defaults to 192 MiB.
   */
  canvasBudget?: number;
  /**
   * The zoom each document opens at. Defaults to fit-width. A change takes effect at once while no document is open,
   * and otherwise when the next one opens. With keepZoom on, the zoom carries over from one document to the next
   * instead, so only a change made while no document is open takes effect.
   */
  initialZoom?: ZoomSetting;
  /**
   * Whether a document that opens keeps the zoom the last one had, instead of opening at initialZoom. Defaults to
   * false.
   */
  keepZoom?: boolean;
  /**
   * Whether a document that opens keeps the viewing rotation the last one had, instead of opening with none. Defaults
   * to false.
   */
  keepRotation?: boolean;
  /** Leaves form fields unpainted, while other annotations still appear. Defaults to false. */
  hideFormFields?: boolean;
  /**
   * Whether keys edit regions: the move modifier with an arrow key moves the focused region and with Shift resizes
   * it, Delete asks to delete it, and Escape clears the selection. Arrow keys, Home and End move focus between
   * regions, and Space and Enter select, either way. Turn off if the application handles the editing keys. Defaults
   * to true.
   */
  keyboardEditing?: boolean;
  /** How far the move modifier with an arrow key moves or resizes the focused region, in page units. Defaults to 1. */
  keyboardStep?: number;
  /** How far an arrow key goes while the large-step modifier is held as well, in page units. Defaults to 10. */
  keyboardLargeStep?: number;
  /**
   * The key that, held with an arrow key, moves the region rather than focus. It has to differ from the large-step
   * modifier. Defaults to "alt".
   */
  keyboardMoveModifier?: KeyModifier;
  /**
   * The key that, held with the move modifier and an arrow key, takes the large step. Shift can't be it, because it
   * resizes. Defaults to "ctrl".
   */
  keyboardLargeStepModifier?: KeyModifier;
  /**
   * Whether a region is selected when it takes focus, by Tab or an arrow key. When off, Space or Enter selects the
   * focused region, and so does moving it with a key. Clicking selects either way. Defaults to false.
   */
  selectOnFocus?: boolean;
  /**
   * Rounds the edges of rectangles the user creates or changes to whole page units, keeping them on the page. The width
   * and height are the distances between the rounded edges. Defaults to false.
   */
  roundCoordinates?: boolean;
  /** Whether a region the user draws is selected once it's one of the viewer's regions. Defaults to false. */
  selectOnCreate?: boolean;
  /**
   * Whether the draw tool draws over regions. When off, a press on a region selects it and a drag moves it, as with
   * the select tool, so only a press elsewhere on the page draws. Defaults to false.
   */
  drawOverRegions?: boolean;
  /**
   * Whether clicks without a drag also draw, move and resize regions, for users who can't drag: one click picks up a
   * selected region, one of its handles or a new rectangle's first corner, and the next puts it down. When off, the
   * pointer does each only by dragging, though WCAG 2.5.7 asks for a way without it. Turning it off lets go of what a
   * click picked up. Defaults to true.
   */
  clickEditing?: boolean;
  /**
   * Whether a press with the primary button outside the viewer clears the selection, as a press on empty page area
   * does. It leaves the selection alone while the viewer is read-only, or when something stops the press from
   * propagating to the document. Defaults to false.
   */
  clearSelectionOnOutsidePress?: boolean;
  /** Whether Ctrl+wheel and pinch gestures zoom. Defaults to true. */
  wheelZoom?: boolean;
  /**
   * What region rectangles are measured against. "page" stays attached to the page's content at any rotation. "display"
   * is the page as presented after rotation, including its UserUnit, so a rectangle keeps its numbers when a page
   * rotates. Defaults to "page".
   */
  coordinates?: "page" | "display";
  /**
   * Where a region catches the pointer. "fill" is its whole area. "border" is a band along its edges, so regions inside
   * or behind it stay reachable, while a very small region still catches the pointer everywhere. A selected one does
   * too, except while the draw tool is active, so a draw can start inside it. Defaults to "fill".
   */
  regionHitArea?: "fill" | "border";
}

/** Every option, with defaults for those never set. */
export type ResolvedOptions = Required<ViewerOptions>;

export const defaultOptions: ResolvedOptions = Object.freeze({
  layout: "continuous",
  spread: "none",
  canvasBudget: 192 * 1024 * 1024,
  initialZoom: "fit-width",
  keepZoom: false,
  keepRotation: false,
  hideFormFields: false,
  keyboardEditing: true,
  keyboardStep: 1,
  keyboardLargeStep: 10,
  keyboardMoveModifier: "alt",
  keyboardLargeStepModifier: "ctrl",
  selectOnFocus: false,
  roundCoordinates: false,
  selectOnCreate: false,
  drawOverRegions: false,
  clickEditing: true,
  clearSelectionOnOutsidePress: false,
  wheelZoom: true,
  coordinates: "page",
  regionHitArea: "fill",
});

const minimumZoom = 0.1;
const maximumZoom = 10;

/**
 * Applies options over the current ones. Any option left out keeps its value. So does a zoom that isn't finite, and a
 * keyboard step that isn't a positive number. Throws if the move and large-step modifiers would be the same key.
 */
export function mergeOptions(current: ResolvedOptions, options: ViewerOptions): ResolvedOptions {
  const zoom = options.initialZoom === undefined ? undefined : normalizeZoom(options.initialZoom);
  const merged: ResolvedOptions = {
    layout: options.layout ?? current.layout,
    spread: options.spread ?? current.spread,
    canvasBudget: positive(options.canvasBudget) ?? current.canvasBudget,
    initialZoom: zoom ?? current.initialZoom,
    keepZoom: options.keepZoom ?? current.keepZoom,
    keepRotation: options.keepRotation ?? current.keepRotation,
    hideFormFields: options.hideFormFields ?? current.hideFormFields,
    keyboardEditing: options.keyboardEditing ?? current.keyboardEditing,
    keyboardStep: positive(options.keyboardStep) ?? current.keyboardStep,
    keyboardLargeStep: positive(options.keyboardLargeStep) ?? current.keyboardLargeStep,
    keyboardMoveModifier: options.keyboardMoveModifier ?? current.keyboardMoveModifier,
    keyboardLargeStepModifier: options.keyboardLargeStepModifier ?? current.keyboardLargeStepModifier,
    selectOnFocus: options.selectOnFocus ?? current.selectOnFocus,
    roundCoordinates: options.roundCoordinates ?? current.roundCoordinates,
    selectOnCreate: options.selectOnCreate ?? current.selectOnCreate,
    drawOverRegions: options.drawOverRegions ?? current.drawOverRegions,
    clickEditing: options.clickEditing ?? current.clickEditing,
    clearSelectionOnOutsidePress: options.clearSelectionOnOutsidePress ?? current.clearSelectionOnOutsidePress,
    wheelZoom: options.wheelZoom ?? current.wheelZoom,
    coordinates: options.coordinates ?? current.coordinates,
    regionHitArea: options.regionHitArea ?? current.regionHitArea,
  };
  if (merged.keyboardMoveModifier === merged.keyboardLargeStepModifier) {
    throw new RangeError(
      `The move and large-step modifiers must differ, but both are "${merged.keyboardMoveModifier}".`);
  }
  return merged;
}

/** The value, if it's a positive number. */
function positive(value: number | undefined): number | undefined {
  return value !== undefined && Number.isFinite(value) && value > 0 ? value : undefined;
}

/** Whether a change of options alters how the displayed page is painted or measured, so it has to repaint. */
export function needsRepaint(before: ResolvedOptions, after: ResolvedOptions): boolean {
  return before.hideFormFields !== after.hideFormFields || before.coordinates !== after.coordinates;
}

/** Keeps a zoom within limits, or returns undefined for a number that isn't finite. */
export function normalizeZoom(zoom: ZoomSetting): ZoomSetting | undefined {
  if (typeof zoom !== "number") {
    return zoom;
  }
  return Number.isFinite(zoom) ? Math.min(Math.max(zoom, minimumZoom), maximumZoom) : undefined;
}
