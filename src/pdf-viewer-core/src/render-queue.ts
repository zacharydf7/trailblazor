interface Waiting {
  priority: number;
  run: () => Promise<void>;
  settle: () => void;
}

/**
 * Runs renders one at a time, the most urgent first. A render waiting its turn can be dropped or given a new priority,
 * and its owner cancels one that has started. Each render's promise settles once it has run or been dropped, and never
 * rejects.
 */
export class RenderQueue<Key> {
  readonly #waiting = new Map<Key, Waiting>();
  readonly #done = new Map<Key, Promise<void>>();
  #running = false;

  /**
   * Queues a render, lower priorities first, and starts it at once if none is running. A key already waiting keeps its
   * place in line with the new priority and render, and gets the same promise.
   */
  schedule(key: Key, priority: number, run: () => Promise<void>): Promise<void> {
    const waiting = this.#waiting.get(key);
    if (waiting !== undefined) {
      waiting.priority = priority;
      waiting.run = run;
      return this.#done.get(key)!;
    }
    let settle!: () => void;
    const done = new Promise<void>((resolve) => settle = resolve);
    this.#waiting.set(key, { priority, run, settle });
    this.#done.set(key, done);
    this.#startNext();
    return done;
  }

  /** Gives a waiting render a new priority. */
  reprioritize(key: Key, priority: number): void {
    const waiting = this.#waiting.get(key);
    if (waiting !== undefined) {
      waiting.priority = priority;
    }
  }

  /** Drops a render that hasn't started, settling its promise. */
  drop(key: Key): void {
    const waiting = this.#waiting.get(key);
    if (waiting !== undefined) {
      this.#waiting.delete(key);
      this.#done.delete(key);
      waiting.settle();
    }
  }

  #startNext(): void {
    if (!this.#running && this.#waiting.size > 0) {
      let next: [Key, Waiting] | undefined;
      for (const entry of this.#waiting) {
        if (next === undefined || entry[1].priority < next[1].priority) {
          next = entry;
        }
      }
      const [key, { run, settle }] = next!;
      this.#waiting.delete(key);
      this.#done.delete(key);
      this.#running = true;
      // A render that fails still counts as finished, since its owner reports its own errors.
      void run().catch(() => {}).finally(() => {
        this.#running = false;
        settle();
        this.#startNext();
      });
    }
  }
}
