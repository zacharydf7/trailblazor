import type { EnginePage } from "./engine.js";
import type { Rotation } from "./geometry.js";

/** Pixels per inch that pages print at, as in pdf.js's own viewer. A PDF unit is 1/72 inch. */
const printResolution = 150;

/** A page to print, with the rotation it's displayed at. */
export interface PrintPage {
  page: EnginePage;
  rotation: Rotation;
}

/**
 * Prints a document through the browser's print dialog. Each page is drawn to an image at print resolution, in a
 * container that appears only in print, and all of it is removed once the dialog closes. Pages a range-loaded document hasn't
 * fetched are fetched first. Rejects with the signal's reason, without printing, once the signal aborts.
 */
export async function printPages(pageCount: number, getPage: (pageNumber: number) => Promise<PrintPage>,
  signal: AbortSignal): Promise<void> {
  const root = document.createElement("div");
  root.className = "tb-pdf-print";
  // A constructed sheet, since a strict Content Security Policy blocks a style element without the page's nonce.
  const sheet = new CSSStyleSheet();
  const urls: string[] = [];
  try {
    for (let pageNumber = 1; pageNumber <= pageCount; pageNumber++) {
      const { page, rotation } = await unlessAborted(getPage(pageNumber), signal);
      try {
        if (pageNumber === 1) {
          const { width, height } = page.cssSize(1, rotation);
          sheet.replaceSync(`@page { size: ${width}pt ${height}pt; margin: 0; }`);
        }
        urls.push(await drawPage(page, rotation, signal));
      } finally {
        page.release();
      }
    }
    for (const url of urls) {
      const sheetOfPaper = document.createElement("div");
      sheetOfPaper.className = "tb-pdf-print__page";
      const image = document.createElement("img");
      image.alt = "";
      image.src = url;
      sheetOfPaper.append(image);
      root.append(sheetOfPaper);
    }
    document.body.append(root);
    await unlessAborted(Promise.all([...root.querySelectorAll("img")].map((image) => image.decode())), signal);
    document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
    document.documentElement.dataset.tbPdfPrinting = "";
    await printAndWait(signal);
  } finally {
    delete document.documentElement.dataset.tbPdfPrinting;
    document.adoptedStyleSheets = document.adoptedStyleSheets.filter((adopted) => adopted !== sheet);
    root.remove();
    for (const url of urls) {
      URL.revokeObjectURL(url);
    }
  }
}

async function drawPage(page: EnginePage, rotation: Rotation, signal: AbortSignal): Promise<string> {
  const canvas = document.createElement("canvas");
  const render = page.renderPrint(canvas, printResolution / 72, rotation);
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
async function printAndWait(signal: AbortSignal): Promise<void> {
  let open = false;
  const controller = new AbortController();
  const closed = new Promise<void>((resolve) => {
    window.addEventListener("afterprint", () => {
      open = false;
      resolve();
    }, { signal: controller.signal });
    // The page getting focus back also ends the wait, in case a browser never sends afterprint.
    window.addEventListener("focus", () => resolve(), { signal: controller.signal });
  });
  window.addEventListener("beforeprint", () => {
    open = true;
  }, { signal: controller.signal });
  try {
    window.print();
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
