import { describe, expect, it } from "vitest";
import { defaultLabels, formatLabel } from "../../src/labels.js";
import { describeResult } from "../../src/search.js";

describe("formatLabel", () => {
  it("formatLabel_ShouldFillEachPlaceholder_WhenGivenValues", () => {
    expect(formatLabel("Page {0} of {1}", 3, 12)).toBe("Page 3 of 12");
  });

  it("formatLabel_ShouldFollowThePlaceholdersOrder_WhenTheLabelPutsThemOtherwise", () => {
    expect(formatLabel("{1} ページの領域 {0}", 2, 5)).toBe("5 ページの領域 2");
  });

  it("formatLabel_ShouldLeaveAPlaceholder_WhenGivenNoValueForIt", () => {
    expect(formatLabel("{0} of {1}", 4)).toBe("4 of {1}");
  });
});

describe("describeResult with labels", () => {
  it("describeResult_ShouldUseTheLabels_WhenGivenSome", () => {
    const labels = { ...defaultLabels, searchResult: "{0} von {1}", noMatches: "Keine Treffer" };

    expect(describeResult({ query: "a", index: 4, total: 17, page: 2 }, labels)).toBe("4 von 17");
    expect(describeResult({ query: "a", index: 0, total: 0, page: null }, labels)).toBe("Keine Treffer");
  });
});
