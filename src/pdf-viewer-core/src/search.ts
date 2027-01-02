import type { TextRun } from "./engine.js";
import { DocumentError } from "./engine.js";
import type { ViewerLabels } from "./labels.js";
import { defaultLabels, formatLabel } from "./labels.js";

/** How a search matches text. */
export interface SearchOptions {
  /** Whether case has to match, so "Total" doesn't match "total". Off by default. */
  caseSensitive?: boolean;
  /** Whether a match has to be a whole word, so "cat" doesn't match "catalog". Off by default. */
  wholeWord?: boolean;
}

/** Where a search stands. */
export interface SearchResult {
  /** The text searched for, or empty when there's no search. */
  query: string;
  /** The current match's position among all of them, counting from 1, or 0 when there's none. */
  index: number;
  /** How many matches the whole document has. */
  total: number;
  /** The current match's page, or null when there's none. */
  page: number | null;
}

/** The result while there's no search. */
export const noSearch: SearchResult = Object.freeze({ query: "", index: 0, total: 0, page: null });

/** What the viewer announces for a search result, such as "4 of 17". */
export function describeResult({ index, total }: SearchResult, labels: ViewerLabels = defaultLabels): string {
  return total === 0 ? labels.noMatches : formatLabel(labels.searchResult, index, total);
}

/** The part of a match within one text run, as offsets into the run's own text, from start up to end. */
export interface MatchPart {
  run: number;
  start: number;
  end: number;
}

/** One match: the page it's on, and its parts, more than one when it spans runs. */
export interface SearchMatch {
  page: number;
  parts: readonly MatchPart[];
}

/** A match on a mounted page, as its highlight needs it. */
export interface PageMatch {
  /** The match's position among all of them, counting from 1. */
  index: number;
  current: boolean;
  parts: readonly MatchPart[];
}

/** A match as a list of results shows it, with the page's text around it on one line. */
export interface SearchMatchText {
  /** The match's position among all of them, counting from 1. */
  index: number;
  page: number;
  /** The text before the match. It starts with "…" where it leaves out more. */
  before: string;
  text: string;
  /** The text after the match. It ends with "…" where it leaves out more. */
  after: string;
}

/**
 * A page's text, ready to search: its runs joined, with a line break after each run that ends a line, and normalized
 * so that a ligature such as "ﬁ" matches "fi". Normalizing can change a run's length, so offsets are mapped back.
 */
export interface SearchableText {
  readonly text: string;
  /** Where each run starts in text. */
  readonly runStarts: Int32Array;
  /** Where each run ends in text, before any line break after it. */
  readonly runEnds: Int32Array;
  /**
   * For each run that normalizing changed, the offset in the run's own text that each unit of its normalized text came
   * from, followed by the run's own length.
   */
  readonly offsetMaps: ReadonlyMap<number, Int32Array>;
}

const startsWithWordCharacter = /^[\p{L}\p{M}\p{N}_]/u;
const endsWithWordCharacter = /[\p{L}\p{M}\p{N}_]$/u;
const ascii = /^[\x00-\x7f]*$/;
const characterWithMarks = /\P{M}\p{M}*|\p{M}+/gu;

export function searchableText(runs: readonly TextRun[]): SearchableText {
  const pieces: string[] = [];
  const runStarts = new Int32Array(runs.length);
  const runEnds = new Int32Array(runs.length);
  const offsetMaps = new Map<number, Int32Array>();
  let length = 0;
  runs.forEach(({ text, endsLine }, index) => {
    runStarts[index] = length;
    const { normalized, offsets } = normalizeRun(text);
    pieces.push(normalized);
    length += normalized.length;
    runEnds[index] = length;
    if (offsets !== undefined) {
      offsetMaps.set(index, offsets);
    }
    if (endsLine) {
      pieces.push("\n");
      length++;
    }
  });
  return { text: pieces.join(""), runStarts, runEnds, offsetMaps };
}

/**
 * Normalizes each character together with the accents and other marks that follow it, so "e" with a combining accent
 * matches "é", and every unit of the result maps back to the character it came from.
 */
function normalizeRun(text: string): { normalized: string; offsets?: Int32Array } {
  if (ascii.test(text)) {
    return { normalized: text };
  }
  let normalized = "";
  const offsets: number[] = [];
  let offset = 0;
  for (const [character] of text.matchAll(characterWithMarks)) {
    const replacement = character.normalize("NFKC");
    for (let unit = 0; unit < replacement.length; unit++) {
      offsets.push(offset);
    }
    normalized += replacement;
    offset += character.length;
  }
  offsets.push(offset);
  return normalized === text ? { normalized } : { normalized, offsets: Int32Array.from(offsets) };
}

/**
 * The pattern a query matches, or undefined for a query with nothing but whitespace. Whitespace in the query matches
 * any run of whitespace, line breaks included, and every other character matches itself.
 */
export function createMatcher(query: string, { caseSensitive = false, wholeWord = false }: SearchOptions): RegExp
  | undefined {
  const words = query.normalize("NFKC").split(/\s+/u).filter((word) => word !== "");
  if (words.length === 0) {
    return undefined;
  }
  let source = words.map((word) => word.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")).join("\\s+");
  // A whole word can't continue a word on either side. An end that isn't a letter or digit needs no such check.
  if (wholeWord && startsWithWordCharacter.test(words[0]!)) {
    source = `(?<![\\p{L}\\p{M}\\p{N}_])${source}`;
  }
  if (wholeWord && endsWithWordCharacter.test(words.at(-1)!)) {
    source = `${source}(?![\\p{L}\\p{M}\\p{N}_])`;
  }
  return new RegExp(source, caseSensitive ? "gu" : "giu");
}

/** Every match on a page, in reading order, each as the parts of the runs it covers. */
export function findMatches(page: SearchableText, matcher: RegExp): MatchPart[][] {
  const matches: MatchPart[][] = [];
  for (const found of page.text.matchAll(matcher)) {
    const parts = partsOf(page, found.index, found.index + found[0].length);
    if (parts.length > 0) {
      matches.push(parts);
    }
  }
  return matches;
}

/** The runs a stretch of a page's text covers, leaving out the line breaks between them. */
function partsOf(page: SearchableText, start: number, end: number): MatchPart[] {
  const { runStarts, runEnds, offsetMaps } = page;
  const parts: MatchPart[] = [];
  for (let run = runContaining(runStarts, start); run < runStarts.length && runStarts[run]! < end; run++) {
    const from = Math.max(start, runStarts[run]!) - runStarts[run]!;
    const to = Math.min(end, runEnds[run]!) - runStarts[run]!;
    if (from < to) {
      const offsets = offsetMaps.get(run);
      parts.push(offsets === undefined ? { run, start: from, end: to }
        : { run, start: offsets[from]!, end: originalEnd(offsets, to) });
    }
  }
  return parts;
}

/**
 * The most characters a list of results shows before and after a match. Fewer come before it, so the match appears
 * early in the text.
 */
const textBeforeMatch = 30;
const textAfterMatch = 70;
const cutCharacter = /^[\uDC00-\uDFFF]|[\uD800-\uDBFF]$/g;

/** A match's own text and the whole words around it, with line breaks as spaces. */
export function textAround(page: SearchableText, parts: readonly MatchPart[])
  : Pick<SearchMatchText, "before" | "text" | "after"> {
  const first = parts[0]!;
  const last = parts.at(-1)!;
  const start = offsetInPage(page, first.run, first.start);
  const end = offsetInPage(page, last.run, last.end);
  const from = Math.max(0, start - textBeforeMatch);
  const to = Math.min(page.text.length, end + textAfterMatch);
  const oneLine = (text: string) => text.replace(cutCharacter, "").replace(/\s+/gu, " ");
  const before = oneLine(page.text.slice(from, start));
  const after = oneLine(page.text.slice(end, to));
  return {
    // A language written without spaces has no whole words to keep to.
    before: from === 0 ? before.trimStart() : `…${before.replace(/^\S* (?=\S)/u, "")}`,
    text: oneLine(page.text.slice(start, end)),
    after: to === page.text.length ? after.trimEnd() : `${after.replace(/(?<=\S) \S*$/u, "")}…`,
  };
}

/** Where an offset in a run's own text is in the page's. */
function offsetInPage({ runStarts, offsetMaps }: SearchableText, run: number, offset: number): number {
  const offsets = offsetMaps.get(run);
  return runStarts[run]! + (offsets === undefined ? offset : offsets.findIndex((original) => original >= offset));
}

/** The end of a character in a run's own text, so a match that ends partway through a ligature covers all of it. */
function originalEnd(offsets: Int32Array, end: number): number {
  const last = offsets[end - 1]!;
  let next = end;
  while (offsets[next]! === last) {
    next++;
  }
  return offsets[next]!;
}

/** The last run that starts at or before an offset. */
function runContaining(runStarts: Int32Array, offset: number): number {
  let low = 0;
  let high = runStarts.length - 1;
  while (low < high) {
    const middle = (low + high + 1) >> 1;
    if (runStarts[middle]! <= offset) {
      low = middle;
    } else {
      high = middle - 1;
    }
  }
  return low;
}

/**
 * Finds every match in a document, a page at a time in page order. Pages a little ahead are asked for early, so the
 * engine extracts their text while this one is searched. A page whose text can't be read counts as having none, and
 * is reported. When it's the network that fails, the search ends there, since every later page would fail as slowly.
 * Returns undefined once the signal aborts.
 */
export async function findInPages(pageCount: number, pageText: (page: number) => Promise<SearchableText>,
  matcher: RegExp, signal: AbortSignal, onPageFailed: (error: unknown) => void): Promise<SearchMatch[] | undefined> {
  const lookahead = 4;
  const matches: SearchMatch[] = [];
  for (let page = 1; page <= pageCount; page++) {
    for (let ahead = page + 1; ahead <= Math.min(page + lookahead, pageCount); ahead++) {
      pageText(ahead).catch(() => {});
    }
    let text: SearchableText | undefined;
    try {
      text = await pageText(page);
    } catch (error) {
      if (signal.aborted) {
        return undefined;
      }
      onPageFailed(error);
      if (error instanceof DocumentError && error.code === "network") {
        break;
      }
    }
    if (signal.aborted) {
      return undefined;
    }
    for (const parts of text === undefined ? [] : findMatches(text, matcher)) {
      matches.push({ page, parts });
    }
  }
  return matches;
}

/** A finished search: every match in document order, and which one is current. */
export class DocumentSearch {
  readonly query: string;
  readonly matches: readonly SearchMatch[];
  /** The index of each page's matches in matches. */
  readonly #byPage = new Map<number, number[]>();
  #current = -1;

  constructor(query: string, matches: readonly SearchMatch[]) {
    this.query = query;
    this.matches = matches;
    matches.forEach(({ page }, index) => {
      const onPage = this.#byPage.get(page);
      if (onPage === undefined) {
        this.#byPage.set(page, [index]);
      } else {
        onPage.push(index);
      }
    });
  }

  get current(): SearchMatch | undefined {
    return this.matches[this.#current];
  }

  get result(): SearchResult {
    return { query: this.query, index: this.#current + 1, total: this.matches.length, page: this.current?.page ?? null };
  }

  /** Makes the first match on or after a page current, or else the first match of all. */
  startAt(page: number): void {
    const after = this.matches.findIndex((match) => match.page >= page);
    this.#current = this.matches.length === 0 ? -1 : Math.max(after, 0);
  }

  /** Moves to the next or previous match, wrapping around at either end. */
  step(by: 1 | -1): void {
    const total = this.matches.length;
    if (total > 0) {
      this.#current = (this.#current + by + total) % total;
    }
  }

  /** Makes the match at position `index`, counting from 1, the current one, if there is such a match. */
  goTo(index: number): void {
    if (this.matches[index - 1] !== undefined) {
      this.#current = index - 1;
    }
  }

  matchesOn(page: number): PageMatch[] {
    return (this.#byPage.get(page) ?? []).map((index) =>
      ({ index: index + 1, current: index === this.#current, parts: this.matches[index]!.parts }));
  }
}
