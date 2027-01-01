import type { EnginePage, LayerChanges } from "./engine.js";
import type { Rotation } from "./geometry.js";
import { windowOf } from "./windows.js";

/** Pixels per inch that pages print at, as in pdf.js's own viewer. A PDF unit is 1/72 inch. */
const printResolution = 150;

/** A page to print, with the rotation it's displayed at and the layers the user showed or hid. */
export interface PrintPage {
  page: EnginePage;
  rotation: Rotation;
  layers: LayerChanges | undefined;
}

/**
 * Prints a document through the print dialog of the window `host` shows in. Each page is drawn to an image at print
 * resolution, in a container that appears only in print, and all of it is removed once the dialog closes. Pages a
 * range-loaded document hasn't fetched are fetched first. Rejects with the signal's reason, without printing, once the
 * signal aborts.
 */
export async function printPages(host: Element, pageCount: number,
  getPage: (pageNumber: number) => Promise<PrintPage>, signal: AbortSignal): Promise<void> {
  const view = windowOf(host);
  const owner = host.ownerDocument;
  const root = owner.createElement("div");
  root.className = "tb-pdf-print";
  // A constructed sheet, since a strict Content Security Policy blocks a style element without the page's nonce. A
  // document adopts only a sheet made in its own window.
  const sheet = new view.CSSStyleSheet();
  const urls: string[] = [];
  try {
    for (let pageNumber = 1; pageNumber <= pageCount; pageNumber++) {
      const printPage = await unlessAborted(getPage(pageNumber), signal);
      const { page, rotation } = printPage;
      try {
        if (pageNumber === 1) {
          const { width, height } = page.cssSize(1, rotation);
          sheet.replaceSync(`@page { size: ${width}pt ${height}pt; margin: 0; }`);
        }
        urls.push(await drawPage(owner, printPage, signal));
      } finally {
        page.release();
      }
    }
    for (const url of urls) {
      const sheetOfPaper = owner.createElement("div");
      sheetOfPaper.className = "tb-pdf-print__page";
      const image = owner.createElement("img");
      image.alt = "";
      image.src = url;
      sheetOfPaper.append(image);
      root.append(sheetOfPaper);
    }
    owner.body.append(root);
    await unlessAborted(Promise.all([...root.querySelectorAll("img")].map((image) => image.decode())), signal);
    owner.adoptedStyleSheets = [...owner.adoptedStyleSheets, sheet];
    owner.documentElement.dataset.tbPdfPrinting = "";
    await printAndWait(view, signal);
  } finally {
    delete owner.documentElement.dataset.tbPdfPrinting;
    owner.adoptedStyleSheets = owner.adoptedStyleSheets.filter((adopted) => adopted !== sheet);
    root.remove();
    for (const url of urls) {
      URL.revokeObjectURL(url);
    }
  }
}

/** Draws a page on a canvas made in the viewer's document, where the print layout is built. */
async function drawPage(owner: Document, { page, rotation, layers }: PrintPage, signal: AbortSignal): Promise<string> {
  const canvas = owner.createElement("canvas");
  const render = page.renderPrint(canvas, printResolution / 72, rotation, layers);
  signal.addEventListener("abort", render.cancel, { once: true });
  try {
    await unlessAborted(render.done, signal);
    const blob = await unlessAborted(new Promise<Blob | null>((resolve) => canvas.toBlob(resolve)), signal);
    if (blob === null) {
      throw new Error("The browser couldn't make an image of a page to print.");
    }
    return URL.createObjectURL(blob);
  } finally {
    signal.removeEventListener("abort", render.cancel);
    // Frees the canvas's memory at once, rather than when it's collected.
    canvas.width = 0;
    canvas.height = 0;
  }
}

/**
 * Opens the print dialog and resolves once it closes. Most browsers wait in print until then, but some, such as Safari
 * on iOS, return with the dialog still open, which beforeprint without afterprint shows.
 */
async function printAndWait(view: Window, signal: AbortSignal): Promise<void> {
  let open = false;
  const controller = new AbortController();
  const closed = new Promise<void>((resolve) => {
    view.addEventListener("afterprint", () => {
      open = false;
      resolve();
    }, { signal: controller.signal });
    // The page getting focus back also ends the wait, in case a browser never sends afterprint.
    view.addEventListener("focus", () => resolve(), { signal: controller.signal });
  });
  view.addEventListener("beforeprint", () => {
    open = true;
  }, { signal: controller.signal });
  try {
    view.print();
    if (open) {
      await unlessAborted(closed, signal);
    }
  } finally {
    controller.abort();
  }
}

/** Settles as the promise does, or rejects once the signal aborts: a destroyed document can leave a page pending. */
function unlessAborted<T>(promise: Promise<T>, signal: AbortSignal): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    if (signal.aborted) {
      reject(signal.reason);
      return;
    }
    const abort = () => reject(signal.reason);
    signal.addEventListener("abort", abort, { once: true });
    promise.then(resolve, reject).finally(() => signal.removeEventListener("abort", abort));
  });
}
