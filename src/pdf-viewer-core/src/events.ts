import type { DocumentErrorCode } from "./engine.js";
import type { Rotation } from "./geometry.js";
import type { RegionsChanged, PageRegion, SelectionChanged } from "./region-store.js";
import type { SearchResult } from "./search.js";

/**
 * Why the viewer failed. The document codes mean the document couldn't open and is now closed. "page" and "render"
 * mean one page failed while the document stays open, and "command" means a command from .NET was rejected.
 */
export type ViewerErrorCode = DocumentErrorCode | "page" | "render" | "command";

export interface DocumentLoaded {
  pageCount: number;
  /** Each page's label, such as "iv" or "A-3", in page order, or null if the document defines none. */
  pageLabels: readonly string[] | null;
  /**
   * The size in bytes of a URL source that loaded whole, though it's large enough for range requests, because the
   * server didn't offer them. Null otherwise.
   */
  loadedWholeSize: number | null;
}

export interface PageRendered {
  page: number;
  scale: number;
}

export interface PageChanged {
  page: number;
}

export interface ViewerErrorDetail {
  code: ViewerErrorCode;
  message: string;
  /** Whether the document failed to open and is now closed. */
  documentFailed: boolean;
}

/** A page's label, and its size and total clockwise rotation in the coordinates regions use. */
export interface PageInfo {
  page: number;
  /** The page's label, such as "iv" or "A-3", or null if the document defines none. */
  label: string | null;
  width: number;
  height: number;
  rotation: Rotation;
}

export interface RegionDrawn {
  /** What the user drew, with the draw tool's defaults applied. It's a draft, not yet one of the viewer's regions. */
  region: PageRegion;
}

export interface DeleteRequested {
  /** The region the user asked to delete, which is still one of the viewer's regions. */
  region: PageRegion;
}

export function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}

/**
 * Every event the viewer raises, with its detail. All are bubbling CustomEvents on the element. Only
 * tb-pdf-region-drawn and tb-pdf-delete-requested can be canceled.
 */
export interface TbPdfEventMap {
  "tb-pdf-document-loaded": DocumentLoaded;
  "tb-pdf-page-rendered": PageRendered;
  "tb-pdf-page-change": PageChanged;
  "tb-pdf-region-drawn": RegionDrawn;
  "tb-pdf-delete-requested": DeleteRequested;
  "tb-pdf-regions-changed": RegionsChanged;
  "tb-pdf-selection-change": SelectionChanged;
  "tb-pdf-search-change": SearchResult;
  "tb-pdf-wheel-zoom": { zoom: number };
  "tb-pdf-zoom-change": { zoom: number; mode: "fit-width" | "fit-page" | null };
  /** The colors pages are drawn in changed. `dark` is whether they're the dark ones now. */
  "tb-pdf-page-colors-change": { dark: boolean };
  /** The screen's pixel ratio changed, so the pages are drawn again and a thumbnail has to be asked for again. */
  "tb-pdf-pixel-ratio-change": null;
  /** Layers were shown or hidden, or went back to how the document has them. */
  "tb-pdf-layers-change": null;
  "tb-pdf-error": ViewerErrorDetail;
}

type TbPdfEvents = { [Type in keyof TbPdfEventMap]: CustomEvent<TbPdfEventMap[Type]> };

declare global {
  // Gives addEventListener("tb-pdf-...") a typed event on any element, since the events bubble.
  interface HTMLElementEventMap extends TbPdfEvents {}
}
