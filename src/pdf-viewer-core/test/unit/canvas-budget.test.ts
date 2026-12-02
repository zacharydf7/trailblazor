import { describe, expect, it } from "vitest";
import type { BudgetedPage } from "../../src/canvas-budget.js";
import { canvasBytes, canvasSize, fitsOneCanvas, pagesToEvict } from "../../src/canvas-budget.js";

const megabyte = 1024 * 1024;

describe("canvasSize", () => {
  it("canvasSize_ShouldUsePixelRatio_WhenCanvasIsWithinLimit", () => {
    expect(canvasSize({ width: 612, height: 792 }, 2, 2 ** 25)).toEqual({ width: 1224, height: 1584 });
  });

  it("canvasSize_ShouldStayWithinPixelLimit_WhenPageIsLarge", () => {
    const size = canvasSize({ width: 6120, height: 7920 }, 2, 2 ** 24);

    expect(size.width * size.height).toBeLessThanOrEqual(2 ** 24);
    expect(size.width / size.height).toBeCloseTo(6120 / 7920, 3);
  });

  it("fitsOneCanvas_ShouldBeTrue_WhenAFractionalPageAtAHighPixelRatioIsWithinTheLimit", () => {
    // A phone at a pixel ratio of 3, with the page fitted to a width that isn't a whole number of pixels.
    expect(fitsOneCanvas({ width: 612.55, height: 792.71 }, 3, 2 ** 24)).toBe(true);
  });

  it("fitsOneCanvas_ShouldBeFalse_WhenThePageWouldPassTheLimit", () => {
    expect(fitsOneCanvas({ width: 6120, height: 7920 }, 1, 2 ** 25)).toBe(false);
  });

  it("canvasBytes_ShouldCountFourBytesAPixel_WhenCalled", () => {
    expect(canvasBytes({ width: 100, height: 50 })).toBe(20_000);
  });
});

describe("pagesToEvict", () => {
  const page = (number: number, distance: number, kept = false): BudgetedPage =>
    ({ page: number, bytes: 10 * megabyte, distance, kept });

  it("pagesToEvict_ShouldGiveUpFarthestPagesFirst_WhenCanvasDoesNotFit", () => {
    const pages = [page(1, 0, true), page(2, 300), page(3, 900), page(4, 600)];

    expect(pagesToEvict(pages, 10 * megabyte, 0, 30 * megabyte)).toEqual({ evict: [3, 4], fits: true });
  });

  it("pagesToEvict_ShouldGiveUpNothing_WhenCanvasFits", () => {
    const pages = [page(1, 0, true), page(2, 300)];

    expect(pagesToEvict(pages, 10 * megabyte, 0, 30 * megabyte)).toEqual({ evict: [], fits: true });
  });

  it("pagesToEvict_ShouldKeepPagesNearerThanNewCanvas_WhenCanvasIsForPageOutOfView", () => {
    const pages = [page(1, 0, true), page(2, 300), page(3, 900)];

    expect(pagesToEvict(pages, 10 * megabyte, 600, 30 * megabyte)).toEqual({ evict: [3], fits: true });
    expect(pagesToEvict(pages, 20 * megabyte, 600, 30 * megabyte)).toEqual({ evict: [3], fits: false });
  });

  it("pagesToEvict_ShouldNeverGiveUpKeptPage_WhenBudgetIsExceeded", () => {
    const pages = [page(1, 0, true), page(2, 0, true), page(3, 500, true)];

    expect(pagesToEvict(pages, 10 * megabyte, 0, 20 * megabyte)).toEqual({ evict: [], fits: false });
  });
});
