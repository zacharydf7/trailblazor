import { describe, expect, it } from "vitest";
import type { TextRun } from "../../src/engine.js";
import { DocumentError } from "../../src/engine.js";
import type { SearchableText, SearchMatch, SearchOptions } from "../../src/search.js";
import {
  createMatcher, describeResult, DocumentSearch, findInPages, findMatches, noSearch, searchableText, textAround,
} from "../../src/search.js";

/** Runs that each end a line. */
function lines(...texts: string[]): TextRun[] {
  return texts.map((text) => ({ text, endsLine: true }));
}

/** Runs on one line, with no break between them. */
function runs(...texts: string[]): TextRun[] {
  return texts.map((text) => ({ text, endsLine: false }));
}

function find(text: TextRun[], query: string, options: SearchOptions = {}) {
  return findMatches(searchableText(text), createMatcher(query, options)!);
}

/** The text each match covers, read back from the runs through its parts. */
function matchedText(text: TextRun[], query: string, options: SearchOptions = {}): string[] {
  return find(text, query, options).map((parts) =>
    parts.map(({ run, start, end }) => text[run]!.text.slice(start, end)).join("|"));
}

describe("findMatches", () => {
  it("findMatches_ShouldIgnoreCase_WhenCaseSensitiveIsOff", () => {
    expect(matchedText(lines("Total total TOTAL"), "total")).toEqual(["Total", "total", "TOTAL"]);
  });

  it("findMatches_ShouldMatchOnlyTheSameCase_WhenCaseSensitiveIsOn", () => {
    expect(matchedText(lines("Total total TOTAL"), "total", { caseSensitive: true })).toEqual(["total"]);
  });

  it("findMatches_ShouldMatchInsideWords_WhenWholeWordIsOff", () => {
    expect(matchedText(lines("cat catalog concat"), "cat")).toEqual(["cat", "cat", "cat"]);
  });

  it("findMatches_ShouldSkipPartsOfWords_WhenWholeWordIsOn", () => {
    expect(find(lines("cat catalog concat cat_1 cat2"), "cat", { wholeWord: true }))
      .toEqual([[{ run: 0, start: 0, end: 3 }]]);
  });

  it("findMatches_ShouldMatchWordBesidePunctuation_WhenWholeWordIsOn", () => {
    expect(matchedText(lines("(cat), cat."), "cat", { wholeWord: true })).toEqual(["cat", "cat"]);
  });

  it("findMatches_ShouldTreatAccentedLettersAsPartOfWord_WhenWholeWordIsOn", () => {
    expect(find(lines("café cafe"), "caf", { wholeWord: true })).toEqual([]);
  });

  it("findMatches_ShouldNotCheckBoundary_WhenWholeWordQueryEndsInPunctuation", () => {
    expect(matchedText(lines("costs $5 or US$5"), "$5", { wholeWord: true })).toEqual(["$5", "$5"]);
  });

  it("findMatches_ShouldSplitMatchIntoParts_WhenItSpansRuns", () => {
    expect(find(runs("The to", "tal is", " 4"), "total")).toEqual([
      [{ run: 0, start: 4, end: 6 }, { run: 1, start: 0, end: 3 }],
    ]);
  });

  it("findMatches_ShouldMatchAcrossLineBreak_WhenQueryHasSpaceThere", () => {
    expect(find(lines("grand", "total"), "grand total")).toEqual([
      [{ run: 0, start: 0, end: 5 }, { run: 1, start: 0, end: 5 }],
    ]);
  });

  it("findMatches_ShouldMatchAnyRunOfWhitespace_WhenQueryHasOneSpace", () => {
    expect(matchedText(lines("grand \t  total"), "grand   total")).toEqual(["grand \t  total"]);
  });

  it("findMatches_ShouldNotJoinRuns_WhenLineEndsBetweenThem", () => {
    expect(find(lines("to", "tal"), "total")).toEqual([]);
  });

  it("findMatches_ShouldReturnNothing_WhenTextHasNoMatch", () => {
    expect(find(lines("Nothing to see here"), "total")).toEqual([]);
  });

  it("findMatches_ShouldReturnNothing_WhenPageHasNoText", () => {
    expect(find([], "total")).toEqual([]);
  });

  it.each(["a+b (c)", "$5.00", "[x]", "\\d", "^*?{2}|", "a.b"])(
    "findMatches_ShouldMatchCharactersLiterally_WhenQueryIs%s", (query) => {
      expect(matchedText(lines(`one ${query} two axb aab`), query)).toEqual([query]);
    });

  it("findMatches_ShouldCoverWholeLigature_WhenQueryMatchesItsLetters", () => {
    expect(find(lines("ﬁnd"), "find")).toEqual([[{ run: 0, start: 0, end: 3 }]]);
  });

  it("findMatches_ShouldCoverWholeLigature_WhenMatchEndsPartwayThroughIt", () => {
    expect(find(lines("oﬀ"), "of")).toEqual([[{ run: 0, start: 0, end: 2 }]]);
  });

  it("findMatches_ShouldMapOffsetsBackToRun_WhenEarlierCharacterIsNormalized", () => {
    expect(find(lines("ﬁne fine"), "fine")).toEqual([[{ run: 0, start: 0, end: 3 }], [{ run: 0, start: 4, end: 8 }]]);
  });

  it("findMatches_ShouldCoverLetterAndAccent_WhenTextHasCombiningAccent", () => {
    expect(find(lines("café au lait"), "café")).toEqual([[{ run: 0, start: 0, end: 5 }]]);
  });

  it("findMatches_ShouldMatchWideForms_WhenQueryHasOrdinaryLetters", () => {
    expect(matchedText(lines("ＡＢＣ"), "abc")).toEqual(["ＡＢＣ"]);
  });
});

describe("createMatcher", () => {
  it.each(["", "   ", "\n\t"])("createMatcher_ShouldReturnUndefined_WhenQueryIs%j", (query) => {
    expect(createMatcher(query, {})).toBeUndefined();
  });

  it("createMatcher_ShouldIgnoreSurroundingWhitespace_WhenGivenQuery", () => {
    expect(matchedText(lines("a total b"), "  total ")).toEqual(["total"]);
  });
});

describe("describeResult", () => {
  it("describeResult_ShouldSayPositionAndTotal_WhenThereAreMatches", () => {
    expect(describeResult({ query: "a", index: 4, total: 17, page: 2 })).toBe("4 of 17");
  });

  it("describeResult_ShouldSayNoMatches_WhenThereAreNone", () => {
    expect(describeResult({ query: "a", index: 0, total: 0, page: null })).toBe("No matches");
  });
});

/** One match on each of the pages given, in order. */
function matchesOn(...pages: number[]): SearchMatch[] {
  return pages.map((page) => ({ page, parts: [{ run: 0, start: 0, end: 1 }] }));
}

describe("DocumentSearch", () => {
  it("startAt_ShouldPickFirstMatchOnOrAfterPage_WhenOneFollows", () => {
    const search = new DocumentSearch("a", matchesOn(1, 3, 3, 5));

    search.startAt(2);

    expect(search.result).toEqual({ query: "a", index: 2, total: 4, page: 3 });
  });

  it("startAt_ShouldWrapToFirstMatch_WhenNoneFollowsPage", () => {
    const search = new DocumentSearch("a", matchesOn(1, 2));

    search.startAt(3);

    expect(search.result).toEqual({ query: "a", index: 1, total: 2, page: 1 });
  });

  it("startAt_ShouldLeaveNoMatchCurrent_WhenThereAreNoMatches", () => {
    const search = new DocumentSearch("a", []);

    search.startAt(1);

    expect(search.result).toEqual({ query: "a", index: 0, total: 0, page: null });
  });

  it("step_ShouldWrapToFirst_WhenMovingPastLast", () => {
    const search = new DocumentSearch("a", matchesOn(1, 2, 3));
    search.startAt(3);

    search.step(1);

    expect(search.result.index).toBe(1);
  });

  it("step_ShouldWrapToLast_WhenMovingBeforeFirst", () => {
    const search = new DocumentSearch("a", matchesOn(1, 2, 3));
    search.startAt(1);

    search.step(-1);

    expect(search.result.index).toBe(3);
  });

  it("step_ShouldStayWithNoMatch_WhenThereAreNoMatches", () => {
    const search = new DocumentSearch("a", []);
    search.startAt(1);

    search.step(1);

    expect(search.result.index).toBe(0);
  });

  it("matchesOn_ShouldNumberMatchesInDocumentOrderAndMarkCurrent_WhenPageHasSome", () => {
    const search = new DocumentSearch("a", matchesOn(1, 2, 2));
    search.startAt(2);
    search.step(1);

    expect(search.matchesOn(2).map(({ index, current }) => ({ index, current })))
      .toEqual([{ index: 2, current: false }, { index: 3, current: true }]);
    expect(search.matchesOn(4)).toEqual([]);
  });
});

/** The text around the first match, as "before[text]after". */
function around(text: TextRun[], query: string): string {
  const page = searchableText(text);
  const { before, text: found, after } = textAround(page, findMatches(page, createMatcher(query, {})!)[0]!);
  return `${before}[${found}]${after}`;
}

describe("textAround", () => {
  it("textAround_ShouldJoinTheLinesAround_WhenThePageIsShort", () => {
    expect(around(lines("The grand", "to\ttal", "of it "), "to tal")).toBe("The grand [to tal] of it");
  });

  it("textAround_ShouldCutAtWholeWords_WhenThePageHasMoreText", () => {
    const words = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen";

    expect(around(lines(`${words} total ${words}`), "total"))
      .toBe("…fourteen fifteen sixteen [total] one two three four five six seven eight nine ten eleven twelve…");
  });

  it("textAround_ShouldCutBetweenCharacters_WhenTheTextHasNoSpaces", () => {
    const [before, after] = around(lines(`${"😀".repeat(40)}合計${"計".repeat(90)}`), "合計").split("[合計]");

    expect(before).toBe(`…${"😀".repeat(15)}`);
    expect(after).toBe(`${"計".repeat(70)}…`);
  });

  it("textAround_ShouldShowTheMatchAsThePageHasIt_WhenItStartsInsideALigature", () => {
    expect(around(runs("an of", "ﬁce", " door"), "ice")).toBe("an of[fice] door");
  });
});

describe("findInPages", () => {
  const texts = [lines("a total"), lines("nothing"), lines("total total")].map(searchableText);
  const pageText = (page: number): Promise<SearchableText> => Promise.resolve(texts[page - 1]!);

  it("findInPages_ShouldListEveryMatchInPageOrder_WhenPagesHaveText", async () => {
    const matches = await findInPages(3, pageText, createMatcher("total", {})!, new AbortController().signal,
      () => {});

    expect(matches!.map(({ page }) => page)).toEqual([1, 3, 3]);
  });

  it("findInPages_ShouldReturnUndefined_WhenSignalAbortsWhileReading", async () => {
    const abort = new AbortController();
    const reading = (page: number) => {
      if (page === 2) {
        abort.abort();
      }
      return pageText(page);
    };

    expect(await findInPages(3, reading, createMatcher("total", {})!, abort.signal, () => {})).toBeUndefined();
  });

  it("findInPages_ShouldReportPageAndSearchTheRest_WhenPageTextCannotBeRead", async () => {
    const failure = new Error("Page 1 is broken.");
    const failures: unknown[] = [];
    const reading = (page: number) => page === 1 ? Promise.reject(failure) : pageText(page);

    const matches = await findInPages(3, reading, createMatcher("total", {})!, new AbortController().signal,
      (error) => failures.push(error));

    expect(matches!.map(({ page }) => page)).toEqual([3, 3]);
    expect(failures).toEqual([failure]);
  });

  it("findInPages_ShouldStopAndKeepTheMatchesSoFar_WhenTheNetworkFails", async () => {
    const failure = new DocumentError("network", "Failed to fetch");
    const failures: unknown[] = [];
    const reading = (page: number) => page === 2 ? Promise.reject(failure) : pageText(page);

    const matches = await findInPages(3, reading, createMatcher("total", {})!, new AbortController().signal,
      (error) => failures.push(error));

    expect(matches!.map(({ page }) => page)).toEqual([1]);
    expect(failures).toEqual([failure]);
  });

  it("noSearch_ShouldHaveNoQueryOrMatches_WhenRead", () => {
    expect(noSearch).toEqual({ query: "", index: 0, total: 0, page: null });
  });
});
