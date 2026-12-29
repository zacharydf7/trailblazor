import type { Rect } from "./geometry.js";

/** The colors a page is drawn in instead of the document's own white paper and black text, as computed CSS colors. */
export interface PageColors {
  paper: string;
  text: string;
}

/** An image on a page: its top-left, bottom-left and top-right corners, as fractions of the page's size, and its kind. */
export interface PageImage {
  corners: readonly number[];
  photo: boolean;
}

type Channels = [red: number, green: number, blue: number];

/** An image is sampled at this many points across and down to tell a photo from a scan or a drawing on white. */
const samples = 24;
/** The darkest a channel of white paper gets in a scan. */
const lightest = 190;

/** Whether the paper is darker than the text, so light and dark change places. */
export function isPaperDark({ paper, text }: PageColors, owner: Document): boolean {
  return brightness(channelsOf(paper, owner)) < brightness(channelsOf(text, owner));
}

/**
 * Redraws a page's canvas so its white becomes the paper color and its black the text color, with each other color
 * between them keeping its hue. On paper darker than the text, light and dark change places. A photo keeps its own
 * colors, while an image that's mostly white, such as a scan, a chart or a signature, changes with the page.
 *
 * `images` holds six numbers for each image pdf.js drew: its top-left, bottom-left and top-right corners, as fractions
 * of the canvas's width and height. A canvas of only part of the page, `area` in fractions of its size, may show too
 * little of an image to tell whether it's a photo, so `known` gives the images found on the whole page. Returns the
 * images found on this canvas.
 */
export function recolor(canvas: HTMLCanvasElement, colors: PageColors, images: ArrayLike<number>,
  area: Rect, known: readonly PageImage[] = []): PageImage[] {
  const { width, height } = canvas;
  const original = canvas.ownerDocument.createElement("canvas");
  original.width = width;
  original.height = height;
  original.getContext("2d")!.drawImage(canvas, 0, 0);

  const context = canvas.getContext("2d")!;
  const fill = (operation: GlobalCompositeOperation, color: string | Channels): void => {
    context.globalCompositeOperation = operation;
    context.fillStyle = typeof color === "string" ? color : `rgb(${color.join(" ")})`;
    context.fillRect(0, 0, width, height);
  };
  context.save();
  context.resetTransform();
  const paper = channelsOf(colors.paper, canvas.ownerDocument);
  const text = channelsOf(colors.text, canvas.ownerDocument);
  const dark = isPaperDark(colors, canvas.ownerDocument);
  if (dark) {
    fill("difference", "#fff");
    // Gives each color its hue back, at its new lightness.
    context.globalCompositeOperation = "color";
    context.drawImage(original, 0, 0);
  }
  // Spreads black to white over the range from the darker of the two colors to the lighter one.
  const [from, to] = dark ? [paper, text] : [text, paper];
  fill("multiply", to.map((channel, index) => Math.max(channel - from[index]!, 0)) as Channels);
  fill("lighter", from);

  const found: PageImage[] = [];
  for (let index = 0; index + 5 < images.length; index += 6) {
    const corner = (at: number): DOMPoint =>
      new DOMPoint(images[index + at]! * width, images[index + at + 1]! * height);
    const [topLeft, bottomLeft, topRight] = [corner(0), corner(2), corner(4)];
    // Turns a unit square into the image's place on the canvas, at any rotation.
    const place = new DOMMatrix([topRight.x - topLeft.x, topRight.y - topLeft.y, bottomLeft.x - topLeft.x,
      bottomLeft.y - topLeft.y, topLeft.x, topLeft.y]);
    const [across, down] = [Math.hypot(place.a, place.b), Math.hypot(place.c, place.d)];
    const corners = Array.from({ length: 6 }, (_, at) => at % 2 === 0
      ? area.x + images[index + at]! * area.width : area.y + images[index + at]! * area.height);
    // Matched by place, since pdf.js can leave an image off one canvas's list and not off another's.
    const photo = known.find((image) => samePlace(image.corners, corners))?.photo
      ?? (Math.min(across, down) >= 4 && !isMostlyWhite(original, place));
    found.push({ corners, photo });
    if (photo) {
      // The pixels along the photo's edges are blended with the white around it, so there the darker of the photo and
      // the page shows, or a light line would.
      for (const [operation, margin] of [["darken", 1], ["source-over", -1]] as const) {
        context.save();
        context.globalCompositeOperation = operation;
        context.setTransform(place);
        context.beginPath();
        context.rect(-margin / across, -margin / down, 1 + 2 * margin / across, 1 + 2 * margin / down);
        context.resetTransform();
        context.clip();
        context.drawImage(original, 0, 0);
        context.restore();
      }
    }
  }
  context.restore();
  // WebKit holds on to a canvas's memory until it shrinks.
  original.width = original.height = 0;
  return found;
}

/** Whether two images' corners are the same, within the rounding of pdf.js's 16-bit numbers. */
function samePlace(first: readonly number[], second: readonly number[]): boolean {
  return first.every((value, index) => Math.abs(value - second[index]!) < 0.003);
}

function isMostlyWhite(page: HTMLCanvasElement, place: DOMMatrix): boolean {
  const sample = page.ownerDocument.createElement("canvas");
  sample.width = sample.height = samples;
  const context = sample.getContext("2d", { willReadFrequently: true })!;
  context.setTransform(new DOMMatrix().scale(samples).multiply(place.inverse()));
  context.drawImage(page, 0, 0);
  const { data } = context.getImageData(0, 0, samples, samples);
  let white = 0;
  let shown = 0;
  for (let index = 0; index < data.length; index += 4) {
    // The parts of the image off the page are transparent.
    if (data[index + 3] === 0) {
      continue;
    }
    shown++;
    if (Math.min(data[index]!, data[index + 1]!, data[index + 2]!) >= lightest) {
      white++;
    }
  }
  return white > shown / 2;
}

/** Reads any CSS color as red, green and blue, by painting it. */
function channelsOf(color: string, owner: Document): Channels {
  const canvas = owner.createElement("canvas");
  canvas.width = canvas.height = 1;
  const context = canvas.getContext("2d", { willReadFrequently: true })!;
  context.fillStyle = color;
  context.fillRect(0, 0, 1, 1);
  const [red, green, blue] = context.getImageData(0, 0, 1, 1).data;
  return [red!, green!, blue!];
}

function brightness([red, green, blue]: Channels): number {
  return red * 0.299 + green * 0.587 + blue * 0.114;
}

export function samePageColors(first: PageColors | undefined, second: PageColors | undefined): boolean {
  return first?.paper === second?.paper && first?.text === second?.text;
}
