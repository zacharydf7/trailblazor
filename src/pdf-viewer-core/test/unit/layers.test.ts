import { expect, it } from "vitest";
import { readLayers } from "../../src/engine.js";

const config = (order: unknown, groups: Record<string, { name: string | null; visible: boolean }>) =>
  ({ getOrder: () => order, getGroup: (id: string) => groups[id] });

it("readLayers_ShouldBeEmpty_WhenTheDocumentHasNone", () => {
  expect(readLayers(config(null, {}))).toEqual([]);
});

it("readLayers_ShouldSayAHeadingShows_WhenAnyLayerUnderItDoes", () => {
  const groups = { a: { name: "Roads", visible: false }, b: { name: "Names", visible: true } };

  const [map, empty] = readLayers(config(
    [{ name: "Map", order: [{ name: "Town", order: ["a", "b"] }] }, { name: "Old", order: ["a"] }], groups));

  expect([map!.visible, map!.items[0]!.visible, empty!.visible]).toEqual([true, true, false]);
});

it("readLayers_ShouldLeaveOutTheHeading_WhenTheDocumentListsNoneOfItsLayers", () => {
  const layers = readLayers(config([{ name: null, order: ["a"] }], { a: { name: null, visible: true } }));

  expect(layers).toEqual([{ id: "a", name: "a", visible: true, items: [] }]);
});
