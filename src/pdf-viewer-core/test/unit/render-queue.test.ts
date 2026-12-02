import { describe, expect, it } from "vitest";
import { RenderQueue } from "../../src/render-queue.js";

/** A render that finishes only when the test says so, recording when it starts. */
function controlledRender(name: string, started: string[]): { run: () => Promise<void>; finish: () => void } {
  let finish!: () => void;
  const finished = new Promise<void>((resolve) => finish = resolve);
  return {
    run: () => {
      started.push(name);
      return finished;
    },
    finish,
  };
}

/** Lets every settled promise's callbacks run. */
const settle = () => new Promise((resolve) => setTimeout(resolve));

describe("RenderQueue", () => {
  it("schedule_ShouldRunLowestPriorityFirst_WhenRendersWait", async () => {
    const started: string[] = [];
    const queue = new RenderQueue<string>();
    const first = controlledRender("first", started);
    queue.schedule("first", 0, first.run);
    queue.schedule("far", 30, controlledRender("far", started).run);
    queue.schedule("near", 10, controlledRender("near", started).run);

    first.finish();
    await settle();

    expect(started).toEqual(["first", "near"]);
  });

  it("schedule_ShouldKeepOneRenderAndPromise_WhenKeyIsScheduledAgainWhileWaiting", () => {
    const started: string[] = [];
    const queue = new RenderQueue<string>();
    queue.schedule("busy", 0, controlledRender("busy", started).run);

    const first = queue.schedule("page", 5, controlledRender("old", started).run);
    const second = queue.schedule("page", 5, controlledRender("new", started).run);

    expect(second).toBe(first);
  });

  it("drop_ShouldSettleRenderWithoutRunningIt_WhenRenderIsWaiting", async () => {
    const started: string[] = [];
    const queue = new RenderQueue<string>();
    const busy = controlledRender("busy", started);
    queue.schedule("busy", 0, busy.run);
    const dropped = queue.schedule("page", 1, controlledRender("page", started).run);

    queue.drop("page");
    busy.finish();

    await expect(dropped).resolves.toBeUndefined();
    expect(started).toEqual(["busy"]);
  });

  it("reprioritize_ShouldMoveRenderAhead_WhenGivenLowerPriority", async () => {
    const started: string[] = [];
    const queue = new RenderQueue<string>();
    const busy = controlledRender("busy", started);
    queue.schedule("busy", 0, busy.run);
    queue.schedule("a", 1, controlledRender("a", started).run);
    queue.schedule("b", 2, controlledRender("b", started).run);

    queue.reprioritize("b", 0);
    busy.finish();
    await settle();

    expect(started).toEqual(["busy", "b"]);
  });

  it("schedule_ShouldStartNextRender_WhenRenderFails", async () => {
    const started: string[] = [];
    const queue = new RenderQueue<string>();
    const failed = queue.schedule("failing", 0, () => Promise.reject(new Error("render failed")));
    const next = queue.schedule("next", 1, async () => { started.push("next"); });

    await failed;
    await next;

    expect(started).toEqual(["next"]);
  });
});
