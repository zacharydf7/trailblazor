import { describe, expect, it } from "vitest";
import type { PageGeometry, Rect, Rotation } from "../../src/geometry.js";
import type { PageRegion } from "../../src/region-store.js";
import { borderWidthCss, compareFocusOrder, guideAsShown, inFocusOrder } from "../../src/region-view.js";

describe("borderWidthCss", () => {
  it("borderWidthCss_ShouldScaleByPageUnit_WhenGivenNumber", () => {
    expect(borderWidthCss(1.5)).toBe("calc(var(--tb-pdf-unit) * 1.5)");
  });

  it("borderWidthCss_ShouldKeepLength_WhenGivenCssLength", () => {
    expect(borderWidthCss("3px")).toBe("3px");
  });

  it("borderWidthCss_ShouldBeEmpty_WhenGivenNothing", () => {
    expect(borderWidthCss(undefined)).toBe("");
  });
});

describe("compareFocusOrder", () => {
  const top = { x: 10, y: 10 };
  const bottom = { x: 10, y: 600 };

  it("compareFocusOrder_ShouldPutLowerFocusOrderFirst_WhenItComesLaterInReadingOrder", () => {
    expect(compareFocusOrder({ focusOrder: 0, position: bottom }, { focusOrder: 1, position: top })).toBeLessThan(0);
  });

  it("compareFocusOrder_ShouldFollowReadingOrder_WhenFocusOrdersTie", () => {
    expect(compareFocusOrder({ focusOrder: 2, position: bottom }, { focusOrder: 2, position: top })).toBeGreaterThan(0);
  });
});

describe("inFocusOrder", () => {
  const page = (rotation: Rotation): PageGeometry => ({ width: 600, height: 800, rotation });
  const region = (id: string, rect: Rect, focusOrder = 0): PageRegion => ({ id, page: 1, rect, shape: "rect",
    locked: false, selectable: true, hidden: false, decorative: false, editableWhenReadOnly: false, focusOrder });
  const topLeft = region("top-left", { x: 10, y: 10, width: 50, height: 20 });
  const topRight = region("top-right", { x: 400, y: 10, width: 50, height: 20 });
  const bottomLeft = region("bottom-left", { x: 10, y: 600, width: 50, height: 20 });
  const regions = [bottomLeft, topRight, topLeft];

  it("inFocusOrder_ShouldGoTopToBottomThenLeftToRight_WhenPageIsUpright", () => {
    expect(inFocusOrder(regions, page(0))).toEqual([topLeft, topRight, bottomLeft]);
  });

  // At 90 degrees the page's left edge is shown at the top, so its left-most regions come first, bottom to top.
  it("inFocusOrder_ShouldFollowPageAsShown_WhenPageIsRotatedBy90", () => {
    expect(inFocusOrder(regions, page(90))).toEqual([bottomLeft, topLeft, topRight]);
  });

  it("inFocusOrder_ShouldPutLowerFocusOrderFirst_WhenRegionsHaveOne", () => {
    const last = { ...topLeft, focusOrder: 1 };

    expect(inFocusOrder([last, topRight, bottomLeft], page(0))).toEqual([topRight, bottomLeft, last]);
  });

  it("inFocusOrder_ShouldLeaveItsInputAlone_WhenSorting", () => {
    const input = [...regions];

    inFocusOrder(input, page(0));

    expect(input).toEqual(regions);
  });
});

describe("guideAsShown", () => {
  // A quarter turn shows the rectangle's left edge at the top or bottom, and a half turn swaps opposite edges.
  it.each([[0, "vertical", 0.25], [90, "horizontal", 0.25], [180, "vertical", 0.75],
    [270, "horizontal", 0.75]] as const)(
    "guideAsShown_ShouldFollowTheRectangle_WhenAVerticalGuideIsRotatedBy%i", (rotation, axis, fraction) => {
      expect(guideAsShown({ axis: "vertical", fraction: 0.25 }, rotation)).toEqual({ axis, fraction });
    });

  it.each([[0, "horizontal", 0.25], [90, "vertical", 0.75], [180, "horizontal", 0.75],
    [270, "vertical", 0.25]] as const)(
    "guideAsShown_ShouldFollowTheRectangle_WhenAHorizontalGuideIsRotatedBy%i", (rotation, axis, fraction) => {
      expect(guideAsShown({ axis: "horizontal", fraction: 0.25 }, rotation)).toEqual({ axis, fraction });
    });
});
