import type { Size } from "./geometry.js";

/** Four bytes a pixel, as browsers store a canvas. */
const bytesPerPixel = 4;

/**
 * The most pixels one canvas can have. Over this, browsers draw a blank canvas rather than fail: about 33 million on
 * desktop browsers, and 16.7 million (4,096 by 4,096) on iPhone and iPad.
 */
export function maximumCanvasPixels(): number {
  // iPadOS reports itself as a Mac, so a touch screen tells them apart.
  const appleMobile = /iPhone|iPad|iPod/.test(navigator.userAgent)
    || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
  return appleMobile ? 2 ** 24 : 2 ** 25;
}

/** A canvas's size in device pixels for a page shown at a CSS size, sharp at the pixel ratio unless that's too big. */
export function canvasSize(cssSize: Size, pixelRatio: number, maximumPixels: number): Size {
  const ratio = Math.min(pixelRatio, Math.sqrt(maximumPixels / (cssSize.width * cssSize.height)));
  return { width: Math.floor(cssSize.width * ratio), height: Math.floor(cssSize.height * ratio) };
}

/**
 * Whether a page of this CSS size fits one canvas at the full pixel ratio, in which case canvasSize doesn't scale it
 * down.
 */
export function fitsOneCanvas(cssSize: Size, pixelRatio: number, maximumPixels: number): boolean {
  return cssSize.width * cssSize.height * pixelRatio ** 2 <= maximumPixels;
}

export function canvasBytes({ width, height }: Size): number {
  return width * height * bytesPerPixel;
}

/** A mounted page, as the budget weighs it. */
export interface BudgetedPage {
  page: number;
  /** The bytes its canvases hold. */
  bytes: number;
  /** How far it is from the part of the document in view, in CSS pixels, 0 when it's in view. */
  distance: number;
  /** A page in view, or one holding focus, is never given up. */
  kept: boolean;
}

/**
 * The pages to unmount, farthest first, so that a new canvas of `needed` bytes fits within the budget beside the
 * rest. Only pages farther away than `distance`, the new canvas's own page, are given up. When even giving all of
 * those up isn't enough, `fits` is false and they're all listed.
 */
export function pagesToEvict(pages: readonly BudgetedPage[], needed: number, distance: number,
  budget: number): { evict: number[]; fits: boolean } {
  let held = pages.reduce((total, page) => total + page.bytes, 0);
  const evict: number[] = [];
  const candidates = pages.filter((page) => !page.kept && page.distance > distance)
    .sort((first, second) => second.distance - first.distance);
  for (const candidate of candidates) {
    if (held + needed <= budget) {
      break;
    }
    held -= candidate.bytes;
    evict.push(candidate.page);
  }
  return { evict, fits: held + needed <= budget };
}
