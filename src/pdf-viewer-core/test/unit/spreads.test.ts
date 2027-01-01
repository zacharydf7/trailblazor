import { expect, it } from "vitest";
import type { PageSpread } from "../../src/spreads.js";
import { hasPairs, spreadOf } from "../../src/spreads.js";

const spreads = (pageCount: number, spread: PageSpread) =>
  Array.from({ length: pageCount }, (_, index) => spreadOf(index + 1, pageCount, spread).join("-"));

it("spreadOf_ShouldPairPagesFromTheFirst_WhenThereIsNoCover", () => {
  expect(spreads(5, "pairs")).toEqual(["1-2", "1-2", "3-4", "3-4", "5"]);
});

it("spreadOf_ShouldPairPagesFromTheSecond_WhenTheFirstIsACover", () => {
  expect(spreads(6, "pairs-with-cover")).toEqual(["1", "2-3", "2-3", "4-5", "4-5", "6"]);
});

it("spreadOf_ShouldGiveThePageAlone_WhenSpreadsAreOff", () => {
  expect(spreads(3, "none")).toEqual(["1", "2", "3"]);
});

it.each([[1, "pairs", false], [2, "pairs", true], [2, "pairs-with-cover", false], [3, "pairs-with-cover", true],
  [9, "none", false]] as const)("hasPairs_ShouldSayWhetherAnyPagesPairUp_WhenThereAre%iAndSpreadIs%s",
  (pageCount, spread, expected) => {
    expect(hasPairs(pageCount, spread)).toBe(expected);
  });
