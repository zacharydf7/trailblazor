import { expect, test } from "vitest";
import type { NewPageRegion } from "../../src/region-store.js";
import { RegionStore } from "../../src/region-store.js";

// Budgets are about ten times what each action takes on a desktop. That absorbs CI's slower, busier machines, while a
// change in how the cost grows, such as visiting every region inside a per-region operation, still fails by far.
const count = 50_000;
const pageCount = 50;
const listener = { onChanged() {}, onSelectionChanged() {}, onDraftAdded() {}, onDraftResolved() {} };

function manyRegions(): NewPageRegion[] {
  return Array.from({ length: count }, (_, index) => ({
    id: `region-${index}`,
    page: (index % pageCount) + 1,
    rect: { x: index % 600, y: index % 780, width: 10, height: 10 },
  }));
}

function filledStore(): RegionStore {
  const store = new RegionStore(listener);
  store.replaceAll(manyRegions(), "api");
  return store;
}

function elapsed(action: () => void): number {
  const start = performance.now();
  action();
  return performance.now() - start;
}

test("add_ShouldStayWithinBudget_WhenAdding50000RegionsOneAtATime", () => {
  const store = new RegionStore(listener);
  const regions = manyRegions();

  const time = elapsed(() => regions.forEach((region) => store.add(region, "api")));

  expect(time).toBeLessThan(750);
});

test("replaceAll_ShouldStayWithinBudget_WhenGiven50000Regions", () => {
  const store = new RegionStore(listener);
  const regions = manyRegions();

  const time = elapsed(() => store.replaceAll(regions, "api"));

  expect(time).toBeLessThan(750);
});

test("replaceAll_ShouldStayWithinBudget_WhenEachOf50000RegionsHasAppData", () => {
  const store = new RegionStore(listener);
  const regions = manyRegions().map((region, index) =>
    ({ ...region, appData: { section: String(index % 7), step: "1", owner: "a" } }));

  const time = elapsed(() => store.replaceAll(regions, "api"));

  expect(time).toBeLessThan(1250);
});

test("replaceAll_ShouldStayWithinBudget_WhenAll50000RegionsAreUnchanged", () => {
  const store = filledStore();
  const regions = manyRegions();

  const time = elapsed(() => store.replaceAll(regions, "api"));

  expect(time).toBeLessThan(1500);
});

test("apply_ShouldStayWithinBudget_WhenBatchChanges2000Of50000Regions", () => {
  const store = filledStore();
  const upsert = manyRegions().slice(0, 1_000).map((region) => ({ ...region, locked: true }));
  const remove = Array.from({ length: 1_000 }, (_, index) => `region-${count - 1 - index}`);

  const time = elapsed(() => store.apply({ upsert, remove, basedOn: 0 }, "api"));

  expect(time).toBeLessThan(75);
});

test("apply_ShouldStayWithinBudget_WhenBatchCommits10000DraftsAmong50000Regions", () => {
  const store = filledStore();
  const drawn = Array.from({ length: 10_000 }, (_, index) =>
    ({ id: `draft-${index}`, page: (index % pageCount) + 1, rect: { x: 1, y: 2, width: 30, height: 40 } }));
  drawn.forEach((draft) => store.addDraft(draft));

  const time = elapsed(() => store.apply({ upsert: drawn, basedOn: 0 }, "api"));

  expect(store.draftsForPage(1)).toEqual([]);
  expect(time).toBeLessThan(200);
});

test("update_ShouldStayWithinBudget_WhenUpdatingEachOf50000Regions", () => {
  const store = filledStore();

  const time = elapsed(() => {
    for (let index = 0; index < count; index++) {
      store.update(`region-${index}`, { rect: { x: 1, y: 2, width: 3, height: 4 } }, "api");
    }
  });

  expect(time).toBeLessThan(500);
});

test("select_ShouldStayWithinBudget_WhenSelectingEachOf50000Regions", () => {
  const store = filledStore();

  const time = elapsed(() => {
    for (let index = 0; index < count; index++) {
      store.select([`region-${index}`], "api");
    }
  });

  expect(time).toBeLessThan(250);
});

test("isSelected_ShouldStayWithinBudget_WhenAll50000RegionsAreSelected", () => {
  const store = filledStore();
  store.select(store.all().map(({ id }) => id), "api");

  const time = elapsed(() => {
    for (let index = 0; index < count; index++) {
      store.isSelected(`region-${index}`);
    }
  });

  expect(time).toBeLessThan(250);
});

test("remove_ShouldStayWithinBudget_WhenRemovingEachOf50000SelectedRegions", () => {
  const store = filledStore();

  const time = elapsed(() => {
    for (let index = 0; index < count; index++) {
      store.select([`region-${index}`], "api");
      store.remove(`region-${index}`, "api");
    }
  });

  expect(time).toBeLessThan(500);
});

test("remove_ShouldStayWithinBudget_WhenRemovingUnselectedRegionsWhileHalfAreSelected", () => {
  const store = filledStore();
  const half = count / 2;
  store.select(Array.from({ length: half }, (_, index) => `region-${index}`), "api");

  const time = elapsed(() => {
    for (let index = half; index < count; index++) {
      store.remove(`region-${index}`, "api");
    }
  });

  expect(time).toBeLessThan(500);
});

test("forPage_ShouldStayWithinBudget_WhenReadingEveryPageOf50000Regions", () => {
  const store = filledStore();

  const time = elapsed(() => {
    for (let page = 1; page <= pageCount; page++) {
      store.forPage(page);
    }
  });

  expect(time).toBeLessThan(1000);
});
