import { expect, it } from "vitest";
import type { EnginePage, RenderHandle } from "../../src/engine.js";
import { RenderCanceled } from "../../src/engine.js";
import type { PageDisplay } from "../../src/page-view.js";
import { PagesAhead } from "../../src/pages-ahead.js";

const display: PageDisplay = { scale: 1, viewRotation: 0, geometry: { width: 10, height: 20, rotation: 0 },
  pixelRatio: 1, hideFormFields: false };

/** Just enough of a canvas for a painting: its size, which a painting sets, and remove. */
function fakeDocument(): Document {
  return {
    createElement: () => ({ width: 0, height: 0, className: "", setAttribute() {}, remove() {} }),
  } as unknown as Document;
}

/** A page whose painting finishes when told to, and which counts how often it's let go. */
function fakePage() {
  const renders: { finish(): void; canceled: boolean }[] = [];
  const page = {
    released: 0,
    renders,
    release() {
      page.released++;
    },
    renderCanvas(canvas: HTMLCanvasElement): RenderHandle {
      canvas.width = 10;
      canvas.height = 20;
      let finish!: () => void;
      let fail!: (error: unknown) => void;
      const done = new Promise<void>((resolve, reject) => [finish, fail] = [resolve, reject]);
      const render = { finish, canceled: false };
      renders.push(render);
      return { done, cancel: () => { render.canceled = true; fail(new RenderCanceled()); } };
    },
  };
  return page;
}

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

it("take_ShouldHandOverThePageAndItsPainting_WhenItWasPaintedAhead", async () => {
  const page = fakePage();
  const ahead = new PagesAhead(() => {});
  ahead.prepare(2, async () => page as unknown as EnginePage, fakeDocument(), () => display);
  await settle();
  page.renders[0]!.finish();
  await settle();

  const painted = ahead.painted;
  const bytes = ahead.canvasBytes;
  const taken = await ahead.take(2);

  expect([painted, bytes]).toEqual([[2], 10 * 20 * 4]);
  expect(taken?.page).toBe(page);
  expect(taken?.painted?.display).toBe(display);
  expect([ahead.painted, ahead.canvasBytes, page.released]).toEqual([[], 0, 0]);
});

it("take_ShouldWaitForThePaintingUnderWay_WhenTheTurnComesFirst", async () => {
  const page = fakePage();
  const ahead = new PagesAhead(() => {});
  ahead.prepare(2, async () => page as unknown as EnginePage, fakeDocument(), () => display);
  await settle();

  const taking = ahead.take(2);
  page.renders[0]!.finish();

  expect((await taking)?.painted?.display).toBe(display);
});

it("keepOnly_ShouldCancelThePaintingAndLetGoOfThePage_WhenItIsNoLongerBesideTheOneShown", async () => {
  const page = fakePage();
  const ahead = new PagesAhead(() => {});
  ahead.prepare(4, async () => page as unknown as EnginePage, fakeDocument(), () => display);
  await settle();

  ahead.keepOnly([2]);
  await settle();

  expect(page.renders[0]!.canceled).toBe(true);
  expect([page.released, ahead.canvasBytes, await ahead.take(4)]).toEqual([1, 0, undefined]);
});

it("prepare_ShouldFetchButNotPaint_WhenTheBudgetHasNoRoom", async () => {
  const page = fakePage();
  const ahead = new PagesAhead(() => {});
  ahead.prepare(2, async () => page as unknown as EnginePage, fakeDocument(), () => undefined);
  await settle();

  const taken = await ahead.take(2);

  expect([page.renders.length, taken?.page === (page as unknown), taken?.painted]).toEqual([0, true, undefined]);
});

it("prepare_ShouldLetGoOfThePainting_WhenTheBudgetNoLongerHoldsIt", async () => {
  const page = fakePage();
  const ahead = new PagesAhead(() => {});
  const getPage = async () => page as unknown as EnginePage;
  ahead.prepare(2, getPage, fakeDocument(), () => display);
  await settle();
  page.renders[0]!.finish();
  await settle();

  ahead.prepare(2, getPage, fakeDocument(), () => undefined);
  await settle();

  expect([ahead.painted, ahead.canvasBytes]).toEqual([[], 0]);
});

it("take_ShouldGiveNothing_WhenThePageCouldNotBeFetched", async () => {
  const ahead = new PagesAhead(() => {});
  ahead.prepare(2, () => Promise.reject(new Error("offline")), fakeDocument(), () => display);

  expect(await ahead.take(2)).toBeUndefined();
});
