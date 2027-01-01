import { PdfViewerElement } from "./viewer-element.js";

if (customElements.get("tb-pdf-viewer") === undefined) {
  customElements.define("tb-pdf-viewer", PdfViewerElement);
}

export { attach } from "./blazor-bridge.js";
export { PdfViewerElement };
export type { DocumentErrorCode, DocumentSource } from "./engine.js";
export type { DeleteRequested, DocumentLoaded, RegionDrawn, PageChanged, PageInfo, PageRendered, TbPdfEventMap,
  ViewerErrorCode, ViewerErrorDetail } from "./events.js";
export type { Point, Rect, Rotation } from "./geometry.js";
export type { KeyModifier } from "./keyboard-editing.js";
export type { ViewerLabels } from "./labels.js";
export type { SearchOptions, SearchResult } from "./search.js";
export type { BorderStyle, ChangeOrigin, EditGesture, NewPageRegion, RegionBatch, RegionPatch, RegionsChanged,
  RegionStyle, RegionUpdate, PageRegion, SelectionChanged } from "./region-store.js";
export type { DrawDefaults, ViewerTool } from "./tool.js";
export type { PageSpread } from "./spreads.js";
export type { PageLayout, ViewerOptions, ZoomSetting } from "./viewer-options.js";
