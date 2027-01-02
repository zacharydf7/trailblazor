import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { PartLoader } from "../../src/part-loader.js";

const offline = new Error("The connection is down.");
let online: boolean;
let asked: number[];
let loaded: number[];
let recoveries: number;
let parts: PartLoader;

beforeEach(() => {
  vi.useFakeTimers();
  online = true;
  asked = [];
  loaded = [];
  recoveries = 0;
  parts = new PartLoader(async (begin, end) => {
    asked.push(begin);
    if (!online) {
      throw offline;
    }
    return new Uint8Array(end - begin);
  }, (begin) => loaded.push(begin), () => recoveries++);
});

afterEach(() => void vi.useRealTimers());

/** Work that waits for a part, as pdf.js's does: it's done once the part has loaded. */
function workNeeding(begin: number): Promise<string> {
  return new Promise((resolve) => void vi.waitUntil(() => loaded.includes(begin), { timeout: 60_000 })
    .then(() => resolve(`read ${begin}`)));
}

it("load_ShouldTryAgainByItself_WhenTheConnectionFailsForAMoment", async () => {
  online = false;
  parts.load(0, 10);
  await vi.advanceTimersByTimeAsync(600);
  online = true;

  await vi.advanceTimersByTimeAsync(1500);

  expect(loaded).toEqual([0]);
  expect(asked).toEqual([0, 0, 0]);
  expect(recoveries).toBe(0);
});

it("whileLoading_ShouldRejectAfterAWhile_WhenAPartWillNotLoad", async () => {
  online = false;
  parts.load(0, 10);
  const work = parts.whileLoading(workNeeding(0)).catch((error: unknown) => error);

  await vi.advanceTimersByTimeAsync(5500);

  expect(await work).toBe(offline);
  expect(asked).toEqual([0, 0, 0, 0]);
});

it("whileLoading_ShouldStopChecking_WhenItRejectsOrTheLoaderStops", async () => {
  const endless = new Promise(() => {});
  online = false;
  parts.load(0, 10);
  parts.whileLoading(endless).catch(() => {});

  await vi.advanceTimersByTimeAsync(5500);
  expect(vi.getTimerCount()).toBe(0);

  online = true;
  void parts.whileLoading(endless);
  parts.stop();
  await vi.advanceTimersByTimeAsync(250);
  expect(vi.getTimerCount()).toBe(0);
});

it("whileLoading_ShouldGiveTheResult_WhenTheWorkNeedsNoPartThatWillNotLoad", async () => {
  online = false;
  parts.load(0, 10);
  await vi.advanceTimersByTimeAsync(5000);

  const work = parts.whileLoading(new Promise((resolve) => setTimeout(() => resolve("drawn"), 4000)));
  await vi.advanceTimersByTimeAsync(4000);

  expect(await work).toBe("drawn");
});

it("whileLoading_ShouldLoadThePartAgain_WhenItFailedBefore", async () => {
  online = false;
  parts.load(0, 10);
  parts.load(20, 30);
  await vi.advanceTimersByTimeAsync(5000);
  online = true;

  const work = parts.whileLoading(workNeeding(20));
  await vi.advanceTimersByTimeAsync(100);

  expect(await work).toBe("read 20");
  expect(loaded).toEqual([0, 20]);
  expect(recoveries).toBe(2);
});

it("whileLoading_ShouldKeepWaiting_WhenAPartIsSlowAndAnotherWillNotLoad", async () => {
  let arrive!: (data: Uint8Array) => void;
  parts = new PartLoader((begin) => begin === 0 ? new Promise((resolve) => arrive = resolve) : Promise.reject(offline),
    (begin) => loaded.push(begin), () => {});
  parts.load(0, 10);
  parts.load(20, 30);
  let finish!: (result: string) => void;
  const work = parts.whileLoading(new Promise((resolve) => finish = resolve));
  await vi.advanceTimersByTimeAsync(20_000);

  arrive(new Uint8Array(10));
  await vi.advanceTimersByTimeAsync(2000);
  finish("drawn");

  expect(await work).toBe("drawn");
});

it("retryFailed_ShouldReportEachPartThatLoads_WhenAnotherStillWillNot", async () => {
  parts = new PartLoader(async (begin) => {
    if (begin === 20 || !online) {
      throw offline;
    }
    return new Uint8Array(10);
  }, (begin) => loaded.push(begin), () => recoveries++);
  online = false;
  parts.load(0, 10);
  parts.load(20, 30);
  await vi.advanceTimersByTimeAsync(5000);
  online = true;

  parts.retryFailed();
  await vi.advanceTimersByTimeAsync(100);

  expect(loaded).toEqual([0]);
  expect(recoveries).toBe(1);
});

it("retryFailed_ShouldTryAFewTimes_WhenTheConnectionNeedsAMomentToWork", async () => {
  online = false;
  parts.load(0, 10);
  await vi.advanceTimersByTimeAsync(5000);

  parts.retryFailed();
  await vi.advanceTimersByTimeAsync(1000);
  online = true;
  await vi.advanceTimersByTimeAsync(1500);

  expect(loaded).toEqual([0]);
  expect(recoveries).toBe(1);
});

it("stop_ShouldEndTheRetries_WhenAPartIsBeingTried", async () => {
  online = false;
  parts.load(0, 10);
  await vi.advanceTimersByTimeAsync(600);

  parts.stop();
  await vi.advanceTimersByTimeAsync(10_000);

  expect(asked).toEqual([0, 0]);
});
