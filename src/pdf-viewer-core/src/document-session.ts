import { changeLayers } from "./engine.js";
import type { DocumentAttachment, DocumentLayer, DocumentProperties, EngineDocument, EnginePage, LayerChanges,
  OutlineItem } from "./engine.js";
import type { Rotation, Size } from "./geometry.js";
import { normalizeRotation } from "./geometry.js";
import type { SearchableText } from "./search.js";
import { searchableText } from "./search.js";

/** One open document and what the viewer remembers about it, all of which is discarded when the document closes. */
export class DocumentSession {
  readonly #document: EngineDocument;
  readonly #pageRotations = new Map<number, Rotation>();
  /** Each page fetched so far: its size at zoom 1 as it's displayed with no viewing rotation, and its own rotation. */
  readonly #shapes = new Map<number, Size & { rotation: Rotation }>();
  /** Each page's text as searches read it, extracted the first time one asks. */
  readonly #texts = new Map<number, Promise<SearchableText>>();
  #outline: Promise<OutlineItem[]> | undefined;
  #layerChanges: LayerChanges | undefined;

  constructor(document: EngineDocument) {
    this.#document = document;
  }

  get pageCount(): number {
    return this.#document.pageCount;
  }

  /** Each page's label in page order, or null if the document defines none. */
  get pageLabels(): readonly string[] | null {
    return this.#document.pageLabels;
  }

  /** Which way the document says it's read, or undefined if it doesn't say. */
  get readingDirection(): "ltr" | "rtl" | undefined {
    return this.#document.readingDirection;
  }

  /** Called each time a part of the document that wouldn't load has loaded after all, as once the connection is back. */
  set onRecovered(listener: () => void) {
    this.#document.onRecovered = listener;
  }

  /** Tries again to load the parts of the document that wouldn't load. */
  retryParts(): void {
    this.#document.retryParts();
  }

  /** The size of a URL source that loaded whole because the server didn't offer range requests, or null. */
  get loadedWholeSize(): number | null {
    return this.#document.loadedWholeSize;
  }

  async getPage(pageNumber: number): Promise<EnginePage> {
    const page = await this.#document.getPage(pageNumber);
    this.#shapes.set(pageNumber, { ...page.cssSize(1, 0), rotation: page.geometry(0).rotation });
    return page;
  }

  /**
   * A page's size at zoom 1 as it's displayed with the viewing rotation, or undefined until the page has been fetched.
   */
  displaySize(pageNumber: number, viewingRotation: Rotation): Size | undefined {
    const shape = this.#shapes.get(pageNumber);
    if (shape === undefined) {
      return undefined;
    }
    const { width, height, rotation } = shape;
    return this.#addedRotation(rotation, pageNumber, viewingRotation) % 180 === 0 ? { width, height }
      : { width: height, height: width };
  }

  /** A page's text, ready to search, which is extracted once and kept until the document closes. */
  pageText(pageNumber: number): Promise<SearchableText> {
    let text = this.#texts.get(pageNumber);
    if (text === undefined) {
      const extracted = text = this.#extractText(pageNumber);
      this.#texts.set(pageNumber, extracted);
      // Forgetting a failure lets a later search try again, since the cause may have been a passing network problem.
      extracted.catch(() => {
        if (this.#texts.get(pageNumber) === extracted) {
          this.#texts.delete(pageNumber);
        }
      });
    }
    return text;
  }

  async #extractText(pageNumber: number): Promise<SearchableText> {
    const page = await this.getPage(pageNumber);
    try {
      return searchableText(await page.textRuns());
    } finally {
      page.release();
    }
  }

  /** The original document's bytes. For a URL source, this fetches whatever hasn't been fetched yet. */
  getData(): Promise<Uint8Array> {
    return this.#document.getData();
  }

  /** The document's outline, read once and kept until the document closes. Asking again after a failure tries again. */
  getOutline(): Promise<OutlineItem[]> {
    return this.#outline ??= this.#document.getOutline().catch((error: unknown) => {
      this.#outline = undefined;
      throw error;
    });
  }

  getProperties(): Promise<DocumentProperties> {
    return this.#document.getProperties();
  }

  /** The layers shown or hidden since the document opened, or undefined while they show as the document has them. */
  get layerChanges(): LayerChanges | undefined {
    return this.#layerChanges;
  }

  /** The document's layers as they show now. */
  getLayers(): Promise<DocumentLayer[]> {
    return this.#document.getLayers(this.#layerChanges);
  }

  /** Shows or hides layers, and resolves to whether any changed. Rejects, changing none, for an id no layer has. */
  async setLayersVisible(ids: readonly string[], visible: boolean): Promise<boolean> {
    const config = await this.#document.getLayerConfig();
    // Read after the wait, so that of two changes asked for at once, the second adds to the first.
    const before = this.#layerChanges;
    this.#layerChanges = changeLayers(config, before, ids, visible);
    return this.#layerChanges !== before;
  }

  /** Puts the layers back to how the document has them, and returns whether any had changed. */
  resetLayers(): boolean {
    const changed = this.#layerChanges !== undefined;
    this.#layerChanges = undefined;
    return changed;
  }

  /** The files attached to the document as a whole, in its order. */
  getAttachments(): Promise<DocumentAttachment[]> {
    return this.#document.getAttachments();
  }

  /** An attached file's bytes. Rejects for an id no attachment has. */
  getAttachmentData(id: string): Promise<Uint8Array> {
    return this.#document.getAttachmentData(id);
  }

  /** Sets the rotation one page ends up with. Null returns the page to its own rotation plus the viewing rotation. */
  setPageRotation(pageNumber: number, rotation: Rotation | null): void {
    if (rotation === null) {
      this.#pageRotations.delete(pageNumber);
    } else {
      this.#pageRotations.set(pageNumber, rotation);
    }
  }

  /** The rotation set for one page alone, or null when it has its own rotation plus the viewing rotation. */
  rotationSetFor(pageNumber: number): Rotation | null {
    return this.#pageRotations.get(pageNumber) ?? null;
  }

  /**
   * The rotation to add to a page's own: the viewing rotation, or whatever reaches the rotation set for that page
   * alone.
   */
  viewRotation(page: EnginePage, pageNumber: number, viewingRotation: Rotation): Rotation {
    return this.#addedRotation(page.geometry(0).rotation, pageNumber, viewingRotation);
  }

  #addedRotation(ownRotation: Rotation, pageNumber: number, viewingRotation: Rotation): Rotation {
    const final = this.#pageRotations.get(pageNumber);
    return final === undefined ? viewingRotation : normalizeRotation(final - ownRotation);
  }

  /** Moves the document's fonts to the window a viewer moved to. */
  useDocument(ownerDocument: Document): void {
    this.#document.useDocument(ownerDocument);
  }

  destroy(): Promise<void> {
    return this.#document.destroy();
  }
}
