import type { PageGeometry, Rect, Rotation } from "../../src/geometry.js";
import type { ChangeOrigin, RegionUpdate, PageRegion, SelectionChanged } from "../../src/region-store.js";
import { RegionStore } from "../../src/region-store.js";
import type { PointerInput, Preview, ToolContext, ToolOptions } from "../../src/tool.js";

/**
 * What a tool did, in order: "show:draft", "show:region" or "show:none" for previews, "draft" for a drawn region left
 * as a draft, "request-delete" for a region it asked to have deleted, and the store changes. Announcements are
 * recorded separately, as "<id> moved" or "<id> resized".
 */
export interface ToolRecord {
  log: string[];
  shown: (Preview | undefined)[];
  drafts: PageRegion[];
  deleteRequests: string[];
  added: { origin: ChangeOrigin; region: PageRegion }[];
  updated: (RegionUpdate & { origin: ChangeOrigin })[];
  selections: SelectionChanged[];
  announcements: string[];
}

const defaultToolOptions: ToolOptions = { keyboardEditing: true, keyboardStep: 1, keyboardLargeStep: 10,
  keyboardMoveModifier: "alt", keyboardLargeStepModifier: "ctrl", selectOnFocus: false, roundCoordinates: false,
  drawOverRegions: false, clickEditing: true };

/** A tool context whose options a test can change, as the viewer does, while a tool is active. */
export type TestContext = ToolContext & { options: ToolOptions };

export function recordingContext(options: Partial<ToolOptions> = {}):
  { context: TestContext; store: RegionStore; record: ToolRecord } {
  const record: ToolRecord =
    { log: [], shown: [], drafts: [], deleteRequests: [], added: [], updated: [], selections: [], announcements: [] };
  const store = new RegionStore({
    onChanged: ({ origin, added, updated, removed }) => {
      for (const region of added) {
        record.log.push("add");
        record.added.push({ origin, region });
      }
      for (const update of updated) {
        record.log.push("update");
        record.updated.push({ origin, ...update });
      }
      removed.forEach(() => record.log.push("remove"));
    },
    onSelectionChanged: (change) => { record.log.push("select"); record.selections.push(change); },
    onDraftAdded: (draft) => { record.log.push("draft"); record.drafts.push(draft); },
    onDraftResolved() {},
  });
  const show = (preview: Preview | undefined) => {
    record.log.push(`show:${preview?.kind ?? "none"}`);
    record.shown.push(preview);
  };
  const requestDelete = (id: string) => { record.log.push("request-delete"); record.deleteRequests.push(id); };
  const announceEdit = (id: string, { x, y, width, height }: Rect, resized: boolean) =>
    record.announcements.push(`${id} ${resized ? `resized to ${width} by ${height}` : `moved to ${x}, ${y}`}`);
  const context = { store, show, requestDelete, announceEdit, options: { ...defaultToolOptions, ...options } };
  return { context, store, record };
}

export function geometry(rotation: Rotation = 0): PageGeometry {
  return { width: 600, height: 800, rotation };
}

/** A pointer at a page-space point on page 1. */
export function at(x: number, y: number, rotation: Rotation = 0): PointerInput {
  return { page: 1, geometry: geometry(rotation), point: { x, y } };
}
