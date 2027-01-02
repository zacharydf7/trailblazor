/** The only module that talks to pdf.js. It loads the library on demand, and no pdf.js type leaves this file. */

import type { PDFDataRangeTransport, PDFDocumentProxy, PDFPageProxy } from "pdfjs-dist";
import type { TextContent } from "pdfjs-dist/types/src/display/api.js";
import type { OptionalContentConfig } from "pdfjs-dist/types/src/display/optional_content_config.js";
import { canvasSize, maximumCanvasPixels } from "./canvas-budget.js";
import type { PageGeometry, Rect, Rotation } from "./geometry.js";
import { normalizeRotation } from "./geometry.js";
import type { PageColors, PageImage } from "./page-colors.js";
import { recolor } from "./page-colors.js";
import type { FetchPart } from "./part-loader.js";
import { PartLoader } from "./part-loader.js";
import { UseCounter } from "./use-counter.js";
import { windowOf } from "./windows.js";

type PdfJs = typeof import("pdfjs-dist");

/** The parts of pdf.js's document transport that hold the document a viewer is in, which pdf.js doesn't expose. */
interface Transport {
  fontLoader: { _document: Document };
  canvasFactory: { _document: Document };
  filterFactory: FilterFactory;
}

/** pdf.js's maker of SVG filters, which it adds to its document's body. */
interface FilterFactory {
  constructor: new (options: { docId: string; ownerDocument: Document }) => FilterFactory;
  destroy(): void;
}

type UrlSource =
  {
    kind: "url"; url: string; headers?: Record<string, string> | null; withCredentials?: boolean;
    fileName?: string | null;
  };

export type DocumentSource =
  | UrlSource
  | { kind: "data"; data: Uint8Array }
  | { kind: "file"; file: Blob };

export type DocumentErrorCode = "invalid-pdf" | "network" | "password-required" | "password-incorrect" | "unknown";

export class DocumentError extends Error {
  readonly code: DocumentErrorCode;

  constructor(code: DocumentErrorCode, message: string) {
    super(message);
    this.code = code;
  }
}

export interface RenderHandle {
  /** Resolves when finished, and rejects with RenderCanceled if canceled first. */
  readonly done: Promise<void>;
  cancel(): void;
}

export interface TextRender extends RenderHandle {
  /** Moves a finished layer to a new zoom or rotation, which is far cheaper than laying out the text again. */
  update(scale: number, viewRotation: Rotation): void;
  /** The layer's element for each of the page's text runs, in the order textRuns gives them, once it's done. */
  readonly runElements: readonly HTMLElement[];
}

/** A run of a page's text, as the engine extracted it, in reading order. */
export interface TextRun {
  text: string;
  /** Whether a line ends after the run. */
  endsLine: boolean;
}

/**
 * A link on a page: its rectangle in the page's own units from its top-left corner, unrotated, whatever coordinates
 * regions use, and either a web address or a page of the same document. `layer` is set for a link that belongs to one
 * of the document's layers, and is what `layerFilter` takes.
 */
export type PageLink = { rect: Rect; layer?: unknown } & ({ url: string } | { page: number });

/**
 * A note on a page: the text of an annotation other than a link, form field or popup, such as a sticky note or a
 * comment on a highlight, and its author ("" when it has none). `icon` is true for a sticky note the document gives no
 * appearance, which the page doesn't draw, so the viewer draws its icon. Its rectangle and `layer` work as a link's do.
 */
export interface PageNote {
  rect: Rect;
  layer?: unknown;
  text: string;
  author: string;
  icon: boolean;
}

/** Annotations whose text isn't a note: a link's, a form field's value, and a popup's, which shows its parent's. */
const notNotes = new Set(["Link", "Widget", "Popup"]);

export class RenderCanceled extends Error {}

/** A part of a tagged document's structure, such as a heading or a table, with what it holds. */
export interface StructureNode {
  /** The tag's role, such as H1, P, L, LI, Table, TR, TH, TD or Figure. */
  role: string;
  /** The alternate text a figure or formula has. */
  alt?: string;
  /** Whether a table's header cell heads its row, its column or both. */
  scope?: "Row" | "Column" | "Both";
  /** How many rows or columns a table's cell spans, when more than one. */
  rowSpan?: number;
  colSpan?: number;
  lang?: string;
  children: (StructureNode | StructureContent)[];
}

/**
 * Content a part of the structure holds: an image, an annotation, or text, whose id is the one pdf.js gives its run in
 * the text layer.
 */
export interface StructureContent {
  type: "content" | "object" | "annotation";
  id: string;
}

export interface CanvasOptions {
  maximumPixels: number;
  /** Leaves form fields unpainted, while other annotations still appear. */
  hideFormFields: boolean;
  /** The colors to draw the page in, or undefined for the document's own. */
  colors?: PageColors | undefined;
  /** The layers to show or hide, or undefined to draw those the document shows. */
  layers?: LayerChanges | undefined;
}

/** The layers that no longer show as the document has them, by id, and whether each shows. */
export type LayerChanges = ReadonlyMap<string, boolean>;

/** Which layers of a document show, as pdf.js keeps them. */
export type LayerConfig = Pick<OptionalContentConfig, "getGroup" | "setVisibility" | typeof Symbol.iterator>;

/** An entry in a document's list of layers: a layer, or a heading over others, which has no id. */
export interface DocumentLayer {
  id: string | null;
  /** Null for the heading over the layers that the document leaves out of its own list. */
  name: string | null;
  /** Whether the layer shows or, for a heading, whether any layer under it does. */
  visible: boolean;
  items: DocumentLayer[];
}

export interface EnginePage {
  /** The page's geometry with a viewer rotation added to its own /Rotate. */
  geometry(viewRotation: Rotation): PageGeometry;
  /** The displayed size in CSS pixels at the given zoom. */
  cssSize(scale: number, viewRotation: Rotation): { width: number; height: number };
  /** CSS scale that text layer styles multiply by, which includes the page's UserUnit. */
  totalScale(scale: number): number;
  renderCanvas(canvas: HTMLCanvasElement, scale: number, viewRotation: Rotation, options: CanvasOptions): RenderHandle;
  /**
   * Draws part of the page, given in CSS pixels of the page shown at this scale and rotation, sharp at the screen's
   * pixel ratio unless that's too big.
   */
  renderArea(canvas: HTMLCanvasElement, scale: number, viewRotation: Rotation, area: Rect, options: CanvasOptions)
    : RenderHandle;
  /**
   * Draws the page for printing, one canvas pixel to a unit of scale, or fewer for a page too big for one canvas, with the
   * annotations and form values the document marks for print. It shows the layers the document prints, with the
   * changes in `layers`.
   */
  renderPrint(canvas: HTMLCanvasElement, scale: number, viewRotation: Rotation, layers?: LayerChanges): RenderHandle;
  /** Lays out selectable text. Extraction can take seconds on some documents, so its result is cached per page. */
  renderText(container: HTMLElement, scale: number, viewRotation: Rotation): TextRender;
  /** The page's text runs, in the order the text layer lays them out. */
  textRuns(): Promise<TextRun[]>;
  /** The page's links that go somewhere: a web address pdf.js considers safe, or a page that exists. */
  links(): Promise<PageLink[]>;
  /** The page's notes that have text. */
  notes(): Promise<PageNote[]>;
  /** Tells whether a link or note shows, from its `layer`, after the user's changes to the layers. */
  layerFilter(changes: LayerChanges | undefined): Promise<(layer: unknown) => boolean>;
  /** The page's part of a tagged document's structure, or null when the document has no tags. */
  structure(): Promise<StructureNode | null>;
  /**
   * Passes on the result of reading something of the page, or rejects after a while when a part of the document that
   * it may be waiting for won't load. The reading itself still ends once that part loads.
   */
  loading<T>(work: Promise<T>): Promise<T>;
  /** Lets go of the page. Its resources are freed once everything that got this page has let go. */
  release(): void;
}

/** An entry in a document's outline, its table of contents: a title, the page it goes to if any, and its entries. */
export interface OutlineItem {
  title: string;
  page: number | null;
  items: OutlineItem[];
}

/** What a document says about itself. Anything it doesn't say is null. */
export interface DocumentProperties {
  title: string | null;
  author: string | null;
  subject: string | null;
  keywords: string | null;
  /** The program the document was written in. */
  creator: string | null;
  /** The program that made the PDF. */
  producer: string | null;
  /** When it was made and last changed, in ISO 8601, at the offset from UTC the document gives. */
  created: string | null;
  modified: string | null;
  pdfVersion: string | null;
  /** The file's size in bytes, or null if pdf.js can't tell. */
  fileSize: number | null;
}

/** A file attached to a document. */
export interface DocumentAttachment {
  /** Tells the document's attachments apart, since two can have the same file name. */
  id: string;
  fileName: string;
  description: string | null;
}

export interface EngineDocument {
  readonly pageCount: number;
  /** Each page's label in page order, or null if the document defines none. */
  readonly pageLabels: readonly string[] | null;
  /** Which way the document says it's read, or undefined if it doesn't say. */
  readonly readingDirection: "ltr" | "rtl" | undefined;
  /**
   * The size of an http or https URL source over 256 KB that loaded whole because the server didn't offer range
   * requests. Null for any other source, and for one that loaded only what it needed.
   */
  readonly loadedWholeSize: number | null;
  getPage(pageNumber: number): Promise<EnginePage>;
  /** The original document's bytes. For a URL source, this fetches whatever hasn't been fetched yet. */
  getData(): Promise<Uint8Array>;
  /** The document's outline, empty if it has none. An entry whose destination isn't a page has a null page. */
  getOutline(): Promise<OutlineItem[]>;
  getProperties(): Promise<DocumentProperties>;
  /** The document's layers as `changes` leave them, in the order and groups it lists them in, empty if it has none. */
  getLayers(changes?: LayerChanges): Promise<DocumentLayer[]>;
  /** The layers as the document has them, in a new config each time. */
  getLayerConfig(): Promise<LayerConfig>;
  /** The files attached to the document as a whole, in its order. Files attached to a single page aren't included. */
  getAttachments(): Promise<DocumentAttachment[]>;
  /** An attached file's bytes. Rejects for an id no attachment has. */
  getAttachmentData(id: string): Promise<Uint8Array>;
  /**
   * For a viewer that moved to another window, moves the fonts loaded for the document to that window's document and
   * loads later ones there, since a canvas draws only with the fonts of its own window. The scratch canvases and SVG
   * filters
   * pdf.js draws some pages with are made there from then on too.
   */
  useDocument(ownerDocument: Document): void;
  /** Called each time a part of the document that wouldn't load has loaded after all, as once the connection is back. */
  onRecovered?: () => void;
  /** Tries again to load the parts of the document that wouldn't load. */
  retryParts(): void;
  destroy(): Promise<void>;
}

const textCacheSize = 16;
/** pdf.js asks for a document in parts of this size, or several next to each other at once. */
const partSize = 65536;
/** A document this small loads quickly anyway, so loading it whole doesn't count against its server. */
const smallestWholeLoadReported = 4 * partSize;
const assetsUrl = new URL("./pdfjs/", import.meta.url).href;
let pdfJsPromise: Promise<PdfJs> | undefined;

function loadPdfJs(): Promise<PdfJs> {
  pdfJsPromise ??= (import(/* @vite-ignore */ `${assetsUrl}pdf.min.mjs`) as Promise<PdfJs>).then((pdfJs) => {
    pdfJs.GlobalWorkerOptions.workerSrc = `${assetsUrl}pdf.worker.min.mjs`;
    return pdfJs;
  });
  return pdfJsPromise;
}

/**
 * Asks for a document's password, told whether the last one tried was wrong, and resolves to the next one to try, or
 * to null to give up.
 */
export type PasswordProvider = (incorrect: boolean) => Promise<string | null>;

/**
 * Opens a document for a viewer in `ownerDocument`, which its fonts load into. A relative URL is relative to that
 * document's base, as a link's is. One that needs a password asks `askPassword`, or fails with password-required
 * without it.
 */
export async function openDocument(source: DocumentSource, ownerDocument: Document, askPassword?: PasswordProvider)
  : Promise<EngineDocument> {
  const pdfJs = await loadPdfJs();
  const url = source.kind === "url" ? new URL(source.url, ownerDocument.baseURI) : undefined;
  let location: { url: string } | { data: Uint8Array } | { range: PDFDataRangeTransport };
  let loadedWholeSize: number | null = null;
  let parts: PartLoader | undefined;
  let opened: EngineDocument | undefined;
  if (source.kind !== "url") {
    location = { data: source.kind === "file" ? new Uint8Array(await source.file.arrayBuffer()) : source.data };
  } else if (!/^https?:$/.test(url!.protocol)) {
    // A data: or blob: URL always loads whole.
    location = { url: url!.href };
  } else {
    const failed = (error: unknown): never => {
      throw toDocumentError(pdfJs, error, source);
    };
    const fetched = await fetchDocument(url!, source).catch(failed);
    if ("data" in fetched) {
      location = { data: fetched.data };
      loadedWholeSize = fetched.data.length > smallestWholeLoadReported ? fetched.data.length : null;
    } else {
      const range = new pdfJs.PDFDataRangeTransport(fetched.length, null);
      const loader = parts = new PartLoader((begin, end, signal) => fetched.fetchPart(begin, end, signal).catch(failed),
        (begin, data) => range.onDataRange(begin, data), () => opened?.onRecovered?.());
      range.requestDataRange = (begin, end) => loader.load(begin, end);
      const back = () => loader.retryFailed();
      globalThis.addEventListener("online", back);
      range.abort = () => {
        globalThis.removeEventListener("online", back);
        loader.stop();
      };
      location = { range };
    }
  }
  /** Rejects work that may be waiting for a part of the document that won't load. pdf.js alone would wait forever. */
  const loading = <T>(work: Promise<T>): Promise<T> => parts?.whileLoading(work) ?? work;
  const task = pdfJs.getDocument({
    ...location,
    rangeChunkSize: partSize,
    // Fetch only what the visible page needs when the server supports range requests.
    disableAutoFetch: true,
    disableStream: true,
    ownerDocument,
    // Text in a standard font a PDF doesn't embed uses the fonts on the user's device. Symbol and ZapfDingbats are the
    // exceptions: pdf.js always asks for its own, so those two ship.
    useSystemFonts: true,
    wasmUrl: `${assetsUrl}wasm/`,
    cMapUrl: `${assetsUrl}cmaps/`,
    cMapPacked: true,
    iccUrl: `${assetsUrl}iccs/`,
    standardFontDataUrl: `${assetsUrl}standard_fonts/`,
  });

  // pdf.js reports the document's whole size with each part it gets.
  let wholeSize = 0;
  task.onProgress = ({ total }: { total: number }) => {
    wholeSize = total;
  };
  // pdf.js keeps its loading task while it waits for a password, so a retry doesn't fetch the file again.
  let gaveUp = false;
  if (askPassword !== undefined) {
    task.onPassword = (tryPassword: (password: string) => void, reason: number) => {
      askPassword(reason === pdfJs.PasswordResponses.INCORRECT_PASSWORD).then((password) => {
        if (password === null) {
          gaveUp = true;
          void task.destroy();
        } else {
          tryPassword(password);
        }
      }, () => {
        gaveUp = true;
        void task.destroy();
      });
    };
  }
  let document: PDFDocumentProxy;
  let pageLabels: readonly string[] | null;
  let direction: "L2R" | "R2L" | undefined;
  try {
    document = await loading(task.promise);
    // Damaged preferences only lose the document's reading direction, so they don't stop it from opening.
    const [labels, preferences] = await loading(Promise.all([document.getPageLabels(),
      document.getViewerPreferences().catch(() => null)]));
    // Frozen, because listeners get this same array.
    pageLabels = Object.freeze(labels);
    direction = preferences?.get("Direction");
  } catch (error) {
    await task.destroy();
    throw gaveUp ? new DocumentError("password-required", "No password was given for the document.")
      : toDocumentError(pdfJs, error, source);
  }

  const textCache = new Map<number, Promise<TextContent>>();
  // pdf.js gives every caller the same object for a page, so freeing a page's resources has to wait for its last user.
  const pageUsers = new UseCounter<number>();
  return opened = {
    pageCount: document.numPages,
    pageLabels,
    readingDirection: direction && (direction === "R2L" ? "rtl" : "ltr"),
    loadedWholeSize,
    async getPage(pageNumber) {
      const page = await loading(document.getPage(pageNumber));
      return wrapPage(pdfJs, page, loading, textCache, pageUsers.acquire(pageNumber, () => page.cleanup()),
        (destination) => pageOf(document, destination), document.numPages,
        (intent, changes) => layerConfig(document, intent, changes));
    },
    retryParts: () => parts?.retryFailed(),
    getData: () => loading(document.getData()),
    async getOutline() {
      type Entry = { title: string; dest: unknown; items: Entry[] };
      const pageFor = async (destination: unknown) => {
        const page = destination === null || destination === undefined ? null : await pageOf(document, destination);
        return page !== null && page >= 1 && page <= document.numPages ? page : null;
      };
      const read = (entries: Entry[]): Promise<OutlineItem[]> => Promise.all(entries.map(async (entry) => ({
        title: entry.title,
        page: await pageFor(entry.dest),
        items: await read(entry.items),
      })));
      return loading(document.getOutline().then((entries) => read((entries ?? []) as Entry[])));
    },
    async getProperties() {
      const { info, metadata, contentLength } = await loading(document.getMetadata()) as unknown as
        { info: DocumentInfo; metadata: XmpMetadata | null; contentLength: number | null };
      return readProperties(info, metadata, wholeSize || contentLength || null);
    },
    getLayers: async (changes) => readLayers(await loading(layerConfig(document, "display", changes))),
    getLayerConfig: () => loading(layerConfig(document, "display")),
    async getAttachments() {
      const attachments = await loading(document.getAttachments()) as unknown as
        Map<string, { filename: string; description: string }> | null;
      return [...attachments ?? []].map(([id, { filename, description }]) =>
        ({ id, fileName: filename, description: description || null }));
    },
    async getAttachmentData(id) {
      const data = await loading(document.getAttachmentContent(id)) as Uint8Array | null | undefined;
      if (data === null || data === undefined) {
        throw new Error(`The document has no attachment "${id}".`);
      }
      return data;
    },
    useDocument(target) {
      const transport = (task as unknown as { _transport?: Transport })._transport;
      const loader = transport?.fontLoader;
      if (transport === undefined || loader === undefined || loader._document === target) {
        return;
      }
      // pdf.js names this document's fonts g_<docId>_f<n>, and the system fonts it loads for it g_<docId>_s<n>.
      const prefix = `g_${task.docId}_`;
      for (const face of [...loader._document.fonts]) {
        if (face.family.replace(/"/g, "").startsWith(prefix)) {
          target.fonts.add(face);
          loader._document.fonts.delete(face);
        }
      }
      loader._document = target;
      transport.canvasFactory._document = target;
      // The filters are in the old document's body, where a canvas in the new one can't find them, so they start over.
      const filters = transport.filterFactory;
      transport.filterFactory = new filters.constructor({ docId: task.docId, ownerDocument: target });
      filters.destroy();
    },
    destroy: () => task.destroy(),
  };
}

/**
 * Starts loading a document from a web server. Resolves to the whole of it, or, when it's big and the server offers
 * ranges, to its length and a way to fetch its parts.
 */
export async function fetchDocument(url: URL, source: UrlSource)
  : Promise<{ data: Uint8Array } | { length: number; fetchPart: FetchPart }> {
  const headers = new Headers(source.headers ?? {});
  const cacheSkipped = shouldSkipCache(url, headers);
  if (cacheSkipped) {
    headers.set("Cache-Control", "no-cache");
  }
  const get = async (signal: AbortSignal, range?: string) => {
    const sent = new Headers(headers);
    if (range !== undefined) {
      sent.set("Range", range);
    }
    return fetch(url, { headers: sent, signal, credentials: source.withCredentials ? "include" : "same-origin" });
  };
  const rest = new AbortController();
  let response: Response;
  try {
    response = await get(rest.signal);
  } catch (error) {
    if (!cacheSkipped) {
      throw error;
    }
    // A redirect to another origin fails when that origin doesn't allow Cache-Control, so try once without it.
    headers.delete("Cache-Control");
    response = await get(rest.signal);
  }
  const checked = ({ status }: Response) => {
    if (status !== 200 && status !== 206) {
      throw new DocumentError("network", `The server answered ${status} for ${url.href}.`);
    }
  };
  checked(response);
  const length = Number(response.headers.get("Content-Length"));
  const encoding = response.headers.get("Content-Encoding") ?? "identity";
  if (!(length > 2 * partSize) || response.headers.get("Accept-Ranges") !== "bytes" || encoding !== "identity") {
    return { data: new Uint8Array(await response.arrayBuffer()) };
  }
  rest.abort();
  const origin = originOf(response);
  return {
    length,
    async fetchPart(begin, end, signal) {
      const part = await get(signal, `bytes=${begin}-${end - 1}`);
      checked(part);
      // Another server may have a different file, and mixing parts of the two would corrupt the document.
      if (originOf(part) !== origin) {
        throw new DocumentError("network", `A part of ${url.href} came from another origin.`);
      }
      const bytes = new Uint8Array(await part.arrayBuffer());
      // A server may send the whole file instead.
      const data = part.status === 200 ? bytes.slice(begin, end) : bytes;
      if (data.length !== end - begin) {
        throw new DocumentError("network", `A part of ${url.href} arrived incomplete.`);
      }
      return data;
    },
  };
}

/** The origin a response came from after any redirects, or null for one a service worker made. */
function originOf({ url }: Response): string | null {
  return url === "" ? null : new URL(url).origin;
}

/** Which layers show after the user's changes. A document can have different ones show on screen and in print. */
async function layerConfig(document: PDFDocumentProxy, intent: "display" | "print", changes?: LayerChanges)
  : Promise<OptionalContentConfig> {
  const config = await document.getOptionalContentConfig({ intent });
  applyLayers(config, changes);
  return config;
}

function applyLayers(config: LayerConfig, changes: LayerChanges | undefined): void {
  for (const [id, visible] of changes ?? []) {
    config.setVisibility(id, visible);
  }
}

/**
 * The changes to a document's layers once these are shown or hidden too, or `changes` itself when that makes no
 * difference. `config` has the layers as the document does. Throws for an id no layer has.
 */
export function changeLayers(config: LayerConfig, changes: LayerChanges | undefined, ids: readonly string[],
  visible: boolean): LayerChanges | undefined {
  const missing = ids.find((id) => config.getGroup(id) === null);
  if (missing !== undefined) {
    throw new Error(`The document has no layer "${missing}".`);
  }
  applyLayers(config, changes);
  const before = new Map([...config].map(([id, group]) => [id, group.visible]));
  for (const id of ids) {
    config.setVisibility(id, visible);
  }
  const next = new Map(changes);
  for (const [id, group] of config) {
    // Showing a layer hides those it excludes, which have to stay hidden once it's hidden too.
    if (ids.includes(id) || group.visible !== before.get(id)) {
      next.set(id, group.visible);
    }
  }
  return [...next].some(([id, shown]) => changes?.get(id) !== shown) ? next : changes;
}

/** The ids of a document's layers in the order it lists them, and its groups of them. */
type LayerOrder = (string | { name: string | null; order: LayerOrder })[];

/** Reads a document's layers from pdf.js, which puts those the document doesn't list in a last group with no name. */
export function readLayers(config: Pick<OptionalContentConfig, "getOrder" | "getGroup">): DocumentLayer[] {
  const read = (order: LayerOrder): DocumentLayer[] => order.flatMap((entry): DocumentLayer[] => {
    if (typeof entry === "string") {
      const { name, visible } = config.getGroup(entry) as { name: string | null; visible: boolean };
      return [{ id: entry, name: name || entry, visible, items: [] }];
    }
    const items = read(entry.order);
    return [{ id: null, name: entry.name, visible: items.some((item) => item.visible), items }];
  });
  const layers = read(config.getOrder() as LayerOrder | null ?? []);
  // A document that lists none of its layers needs no heading to set them apart.
  return layers.length === 1 && layers[0]!.id === null && layers[0]!.name === null ? layers[0]!.items : layers;
}

/** The entries of a document's information dictionary that the viewer reads, as pdf.js gives them. */
export interface DocumentInfo {
  Title?: string;
  Author?: string;
  Subject?: string;
  Keywords?: string;
  Creator?: string;
  Producer?: string;
  CreationDate?: string;
  ModDate?: string;
  PDFFormatVersion?: string | null;
}

/** A document's XMP metadata, which pdf.js reads by its lowercase names. */
interface XmpMetadata {
  get(name: string): string | string[] | null;
}

/**
 * A document's properties, from its information dictionary or, for what that leaves out, from its XMP metadata, which
 * is all that a newer document may have.
 */
export function readProperties(info: DocumentInfo, metadata: XmpMetadata | null, fileSize: number | null)
  : DocumentProperties {
  const text = (value: string | undefined, name: string): string | null => {
    const other = metadata?.get(name);
    return value?.trim() || (Array.isArray(other) ? other.join(", ") : other)?.trim() || null;
  };
  return {
    title: text(info.Title, "dc:title"),
    author: text(info.Author, "dc:creator"),
    subject: text(info.Subject, "dc:description"),
    keywords: text(info.Keywords, "pdf:keywords"),
    creator: text(info.Creator, "xmp:creatortool"),
    producer: text(info.Producer, "pdf:producer"),
    created: isoDate(text(info.CreationDate, "xmp:createdate")),
    modified: isoDate(text(info.ModDate, "xmp:modifydate")),
    pdfVersion: info.PDFFormatVersion ?? null,
    fileSize,
  };
}

// A PDF date, such as D:20270105093000+02'00', or an XMP one, such as 2027-01-05T09:30:00+02:00. Either can stop early.
const documentDate = /^(?:D:)?([12]\d{3})-?(\d\d)?-?(\d\d)?T?(\d\d)?:?(\d\d)?:?(\d\d)?(?:\.\d+)?(?:([+-])(\d\d)[':]?(\d\d)?)?/;

/** A document's date in ISO 8601, in UTC when it gives no offset, or null for one that isn't a date. */
function isoDate(text: string | null): string | null {
  const parts = text === null ? null : documentDate.exec(text);
  if (parts === null) {
    return null;
  }
  const [, year, month = "01", day = "01", hour = "00", minute = "00", second = "00", sign = "+", offsetHours = "00",
    offsetMinutes = "00"] = parts;
  const local = `${year}-${month}-${day}T${hour}:${minute}:${second}`;
  // A day the calendar doesn't have comes back as another one.
  const date = new Date(`${local}Z`);
  // No clock is more than 14 hours from UTC.
  const possible = Number(offsetMinutes) < 60 && Number(offsetHours) * 60 + Number(offsetMinutes) <= 14 * 60;
  return !Number.isNaN(date.getTime()) && date.toISOString().startsWith(local) && possible
    ? `${local}${sign}${offsetHours}:${offsetMinutes}` : null;
}

/** Returns a page's text from the cache, keeping the most recently used pages. */
function cachedTextContent(page: PDFPageProxy, cache: Map<number, Promise<TextContent>>): Promise<TextContent> {
  // With the marked content, the text layer wraps each tagged run in an element the structure can point to.
  const content = cache.get(page.pageNumber)
    ?? page.getTextContent({ disableNormalization: true, includeMarkedContent: true });
  // Forgetting a failure lets a later render try again.
  content.catch(() => cache.delete(page.pageNumber));
  cache.delete(page.pageNumber);
  cache.set(page.pageNumber, content);
  if (cache.size > textCacheSize) {
    cache.delete(cache.keys().next().value!);
  }
  return content;
}

/** Whether a URL source's requests should skip the cache: on this window's origin, unless the app set Cache-Control. */
function shouldSkipCache(url: URL, headers: Headers): boolean {
  // Chromium's cache lets one request for a URL through at a time, so pdf.js's ranges would go out in a row.
  // Cross-origin, the header would need the server's CORS approval, so only the app can choose to send it.
  // The requests come from this window, which may not be the viewer's own after a pop-out.
  return url.origin === globalThis.location.origin && !headers.has("Cache-Control");
}

/** The page number a link's destination goes to, or null when it names no page the document has. */
async function pageOf(document: PDFDocumentProxy, destination: unknown): Promise<number | null> {
  try {
    const explicit = typeof destination === "string" ? await document.getDestination(destination) : destination;
    const target = Array.isArray(explicit) ? explicit[0] : undefined;
    if (typeof target === "number") {
      return Number.isInteger(target) ? target + 1 : null;
    }
    return target !== null && typeof target === "object" ? await document.getPageIndex(target) + 1 : null;
  } catch {
    // A destination that points at nothing is a broken link, so it isn't shown.
    return null;
  }
}

/** A link annotation as pdf.js reads it, with its rectangle in PDF units: left, bottom, right, top. */
export type LinkAnnotation =
  { subtype: string; rect: [number, number, number, number]; url?: string; dest?: unknown; action?: string;
    oc?: unknown };

/** The links among a page's annotations that go somewhere, in their order, placed on a page whose box is `view`. */
export async function pageLinks(annotations: LinkAnnotation[], view: [number, number, number, number],
  pageNumber: number, pageCount: number, resolveDestination: (destination: unknown) => Promise<number | null>)
  : Promise<PageLink[]> {
  const [x0, , , y1] = view;
  // The named actions that turn pages, as a link button in a slide deck or form uses them.
  const named: Record<string, number> = {
    FirstPage: 1, LastPage: pageCount, NextPage: pageNumber + 1, PrevPage: pageNumber - 1,
  };
  // Resolved together, since each destination may wait on a range request.
  const links = await Promise.all(annotations.map(async ({ subtype, rect: [left, bottom, right, top], url, dest,
    action, oc: layer }): Promise<PageLink | null> => {
    if (subtype !== "Link") {
      return null;
    }
    const rect = { x: left - x0, y: y1 - top, width: right - left, height: top - bottom };
    if (url !== undefined) {
      return { rect, layer, url };
    }
    const target = action !== undefined ? named[action]
      : dest !== undefined ? await resolveDestination(dest) : null;
    return target !== undefined && target !== null && target >= 1 && target <= pageCount
      ? { rect, layer, page: target } : null;
  }));
  return links.filter((link) => link !== null);
}

function wrapPage(pdfJs: PdfJs, page: PDFPageProxy, loading: <T>(work: Promise<T>) => Promise<T>,
  textCache: Map<number, Promise<TextContent>>, release: () => void,
  resolveDestination: (destination: unknown) => Promise<number | null>, pageCount: number,
  layersFor: (intent: "display" | "print", changes: LayerChanges | undefined) => Promise<OptionalContentConfig>)
  : EnginePage {
  const handle = (task: ReturnType<PDFPageProxy["render"]>, finish?: () => void): RenderHandle => ({
    done: loading(task.promise).then(finish, (error: unknown) => {
      // When a part won't load, pdf.js would keep this render waiting for it, so end the render.
      task.cancel();
      throw error instanceof pdfJs.RenderingCancelledException ? new RenderCanceled() : error;
    }),
    cancel: () => task.cancel(),
  });
  const viewport = (scale: number, viewRotation: Rotation) =>
    page.getViewport({ scale, rotation: normalizeRotation(page.rotate + viewRotation) });
  // The layer is laid out unrotated, and tb-pdf-viewer.css rotates it from the attribute pdf.js sets.
  const textViewport = (scale: number, viewRotation: Rotation) => viewport(scale, viewRotation).clone({ dontFlip: true });
  // At each rotation, the page's images on the widest canvas of the whole page, and the layers it was drawn with.
  const imagesAt = new Map<Rotation,
    { images: readonly PageImage[]; width: number; layers: LayerChanges | undefined }>();
  const renderArea = (canvas: HTMLCanvasElement, scale: number, viewRotation: Rotation, area: Rect,
    { maximumPixels, hideFormFields, colors, layers }: CanvasOptions, wholePage = false) => {
    const size = canvasSize(area, windowOf(canvas).devicePixelRatio || 1, maximumPixels);
    canvas.width = size.width;
    canvas.height = size.height;
    const ratioX = canvas.width / area.width;
    const ratioY = canvas.height / area.height;
    // pdf.js records where a page's images are only once, but they lie elsewhere on each canvas.
    page.imageCoordinates = null;
    const task = page.render({
      canvas,
      viewport: viewport(scale, viewRotation),
      // Moves the area to the canvas's corner; pdf.js draws the rest of the page off the canvas.
      transform: [ratioX, 0, 0, ratioY, -area.x * ratioX, -area.y * ratioY],
      // This mode expects form fields to be drawn by a separate layer, and without one they simply don't appear.
      annotationMode: hideFormFields ? pdfJs.AnnotationMode.ENABLE_FORMS : pdfJs.AnnotationMode.ENABLE,
      recordImages: colors !== undefined,
      optionalContentConfigPromise: layers && layersFor("display", layers),
    });
    return handle(task, () => {
      if (colors !== undefined) {
        const atRotation = imagesAt.get(viewRotation);
        const known = atRotation?.layers === layers ? atRotation : undefined;
        const { width, height } = viewport(scale, viewRotation);
        const part = { x: area.x / width, y: area.y / height, width: area.width / width, height: area.height / height };
        const images = recolor(canvas, colors, task.imageCoordinates ?? [], part, wholePage ? [] : known?.images);
        if (wholePage && canvas.width >= (known?.width ?? 0)) {
          imagesAt.set(viewRotation, { images, width: canvas.width, layers });
        }
      }
    });
  };

  return {
    geometry(viewRotation) {
      const [x0, y0, x1, y1] = page.view as [number, number, number, number];
      return { width: x1 - x0, height: y1 - y0, rotation: normalizeRotation(page.rotate + viewRotation) };
    },
    cssSize(scale, viewRotation) {
      const { width, height } = viewport(scale, viewRotation);
      return { width, height };
    },
    totalScale: (scale) => scale * page.userUnit,
    renderArea,
    renderCanvas(canvas, scale, viewRotation, options) {
      const { width, height } = viewport(scale, viewRotation);
      return renderArea(canvas, scale, viewRotation, { x: 0, y: 0, width, height }, options, true);
    },
    renderPrint(canvas, scale, viewRotation, layers) {
      const target = viewport(scale, viewRotation);
      const size = canvasSize(target, 1, maximumCanvasPixels());
      canvas.width = size.width;
      canvas.height = size.height;
      return handle(page.render({
        canvas,
        viewport: target,
        transform: [canvas.width / target.width, 0, 0, canvas.height / target.height, 0, 0],
        intent: "print",
        annotationMode: pdfJs.AnnotationMode.ENABLE_STORAGE,
        optionalContentConfigPromise: layers && layersFor("print", layers),
      }));
    },
    renderText(container, scale, viewRotation) {
      // A copy goes to the element the selection starts in, so one that ends on a region or another page comes here too.
      container.addEventListener("copy", (event) => {
        const selected = container.ownerDocument.getSelection()!.toString();
        event.clipboardData!.setData("text/plain", pdfJs.normalizeUnicode(selected).replaceAll("\0", ""));
        event.preventDefault();
      });
      let layer: InstanceType<PdfJs["TextLayer"]> | undefined;
      let canceled = false;
      const render = async () => {
        const textContentSource = await cachedTextContent(page, textCache);
        if (canceled) {
          throw new RenderCanceled();
        }
        layer = new pdfJs.TextLayer({ textContentSource, container, viewport: textViewport(scale, viewRotation) });
        await layer.render();
      };
      return {
        done: render().catch((error: unknown) => {
          throw canceled ? new RenderCanceled() : error;
        }),
        cancel() {
          canceled = true;
          layer?.cancel();
        },
        update(newScale, newRotation) {
          layer?.update({ viewport: textViewport(newScale, newRotation) });
        },
        get runElements() {
          return layer?.textDivs ?? [];
        },
      };
    },
    async textRuns() {
      // Searching a whole document would push the pages on screen out of the cache, so this only reads from it.
      const content = await loading(textCache.get(page.pageNumber)
        ?? page.getTextContent({ disableNormalization: true }));
      return content.items.flatMap((item) => "str" in item ? [{ text: item.str, endsLine: item.hasEOL }] : []);
    },
    async links() {
      const annotations = await page.getAnnotations({ intent: "display" }) as LinkAnnotation[];
      return pageLinks(annotations, page.view as [number, number, number, number], page.pageNumber, pageCount,
        resolveDestination);
    },
    structure: () => page.getStructTree() as Promise<StructureNode | null>,
    loading,
    async notes() {
      const [x0, , , y1] = page.view as [number, number, number, number];
      const annotations = await page.getAnnotations({ intent: "display" }) as {
        subtype: string; rect: [number, number, number, number]; contentsObj?: { str: string };
        titleObj?: { str: string }; hasAppearance: boolean; quadPoints?: ArrayLike<number>; oc?: unknown;
      }[];
      return annotations.flatMap(({ subtype, rect, contentsObj, titleObj, hasAppearance, quadPoints, oc }) => {
        if (notNotes.has(subtype) || !contentsObj?.str.trim()) {
          return [];
        }
        // A comment on marked text covers its first marked line only, so the rest of the text stays selectable.
        const [left, bottom, right, top] = quadPoints !== undefined && quadPoints.length >= 8
          ? firstQuad(quadPoints) : rect;
        return [{
          rect: { x: left - x0, y: y1 - top, width: right - left, height: top - bottom },
          layer: oc,
          // PDF writers often end a line with a carriage return alone, which HTML doesn't break at.
          text: contentsObj.str.replace(/\r\n?/g, "\n"),
          author: titleObj?.str.trim() ?? "",
          icon: subtype === "Text" && !hasAppearance,
        }];
      });
    },
    async layerFilter(changes) {
      const config = await layersFor("display", changes);
      return (layer) => config.isVisible(layer) as boolean;
    },
    release,
  };
}

/** The bounds of a markup annotation's first quadrilateral, as a rectangle's [left, bottom, right, top]. */
function firstQuad(points: ArrayLike<number>): [number, number, number, number] {
  const xs = [points[0]!, points[2]!, points[4]!, points[6]!];
  const ys = [points[1]!, points[3]!, points[5]!, points[7]!];
  return [Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)];
}

function toDocumentError(pdfJs: PdfJs, error: unknown, source: DocumentSource): DocumentError {
  if (error instanceof DocumentError) {
    return error;
  }
  const message = error instanceof Error ? error.message : String(error);
  if (error instanceof pdfJs.PasswordException) {
    const incorrect = error.code === pdfJs.PasswordResponses.INCORRECT_PASSWORD;
    return new DocumentError(incorrect ? "password-incorrect" : "password-required", message);
  }
  if (error instanceof pdfJs.InvalidPDFException) {
    return new DocumentError("invalid-pdf", message);
  }
  // A refused connection fails with a generic error, so any other error from a URL source counts as a network one.
  if (error instanceof pdfJs.ResponseException || source.kind === "url") {
    return new DocumentError("network", message);
  }
  return new DocumentError("unknown", message);
}
