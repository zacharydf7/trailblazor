/** Fetches the bytes of a document from `begin` up to `end`. */
export type FetchPart = (begin: number, end: number, signal: AbortSignal) => Promise<Uint8Array>;

/** How long to wait before each new try of a part that failed. */
const retryDelays = [500, 1500, 3000];
/**
 * How long work may take, while some part won't load, before it's rejected. pdf.js doesn't say whether it needs that
 * part, but work that doesn't is expected to finish sooner.
 */
const patience = 5000;
/** How often to check whether work has run out of patience. */
const checkInterval = 250;

/**
 * Loads the parts of a document that pdf.js asks for. pdf.js asks for each part only once, so a part that failed would
 * leave everything that needs it waiting forever. This loader keeps trying instead: a few times at first, then again
 * whenever something is asked of the document or the browser is back online, until the part loads. Meanwhile, the work
 * waiting for it fails.
 */
export class PartLoader {
  readonly #fetchPart: FetchPart;
  readonly #onLoaded: (begin: number, data: Uint8Array) => void;
  readonly #onRecovered: () => void;
  readonly #stopped = new AbortController();
  /** The parts given up on until the next retry: where each ends, by where it begins. */
  readonly #failed = new Map<number, number>();
  /** How many parts are on their way or being tried again. */
  #loading = 0;
  #lastLoaded = 0;
  #lastError: unknown;

  /** onRecovered is called each time a part given up on has loaded after all. */
  constructor(fetchPart: FetchPart, onLoaded: (begin: number, data: Uint8Array) => void, onRecovered: () => void) {
    this.#fetchPart = fetchPart;
    this.#onLoaded = onLoaded;
    this.#onRecovered = onRecovered;
  }

  load(begin: number, end: number): void {
    void this.#load(begin, end, retryDelays);
  }

  /**
   * Tries again to load each part given up on, when the user asks or the connection is back. It tries a few times,
   * since a connection that has only just come back can need a moment to work.
   */
  retryFailed(): void {
    this.#retry(retryDelays);
  }

  /** Passes on the result of work that may need parts, or rejects if one it may be waiting for won't load. */
  whileLoading<T>(work: Promise<T>): Promise<T> {
    this.#retry([]);
    const started = performance.now();
    return new Promise((resolve, reject) => {
      const check = setInterval(() => {
        // A part that has just arrived may be the one this work needs, so the work gets time to use it.
        const waited = performance.now() - Math.max(started, this.#lastLoaded);
        if (this.#stopped.signal.aborted) {
          // Some work pdf.js was doing when its document closed never ends.
          clearInterval(check);
        } else if (this.#failed.size > 0 && this.#loading === 0 && waited >= patience) {
          clearInterval(check);
          reject(this.#lastError);
        }
      }, checkInterval);
      work.then(resolve, reject).finally(() => clearInterval(check));
    });
  }

  /** Stops loading for good. */
  stop(): void {
    this.#stopped.abort();
  }

  #retry(delays: readonly number[]): void {
    const failed = [...this.#failed];
    this.#failed.clear();
    for (const [begin, end] of failed) {
      void this.#load(begin, end, delays).then((loaded) => {
        if (loaded) {
          this.#onRecovered();
        }
      });
    }
  }

  /** Resolves to whether the part has loaded, rather than failed each time. */
  async #load(begin: number, end: number, delays: readonly number[]): Promise<boolean> {
    const { signal } = this.#stopped;
    this.#loading++;
    try {
      for (let tries = 0; tries <= delays.length; tries++) {
        if (tries > 0) {
          await new Promise((resolve) => setTimeout(resolve, delays[tries - 1]));
        }
        try {
          signal.throwIfAborted();
          this.#onLoaded(begin, await this.#fetchPart(begin, end, signal));
          this.#lastLoaded = performance.now();
          return true;
        } catch (error) {
          if (signal.aborted) {
            return false;
          }
          this.#lastError = error;
        }
      }
      this.#failed.set(begin, end);
      return false;
    } finally {
      this.#loading--;
    }
  }
}
