import { expect, it } from "vitest";
import { readProperties } from "../../src/engine.js";

const none = { title: null, author: null, subject: null, keywords: null, creator: null, producer: null, created: null,
  modified: null, pdfVersion: null, fileSize: null };

/** XMP metadata with these entries, under the lowercase names pdf.js reads them by. */
const xmp = (entries: Record<string, string | string[]>) => ({ get: (name: string) => entries[name] ?? null });

it("readProperties_ShouldBeAllNull_WhenTheDocumentSaysNothing", () => {
  expect(readProperties({}, null, null)).toEqual(none);
});

it("readProperties_ShouldTrimTextAndLeaveOutBlankOnes_WhenTheDocumentGivesThem", () => {
  expect(readProperties({ Title: " Trail guide\n", Author: "  ", PDFFormatVersion: "1.7" }, null, 1480))
    .toEqual({ ...none, title: "Trail guide", pdfVersion: "1.7", fileSize: 1480 });
});

it("readProperties_ShouldFillInFromTheMetadata_WhenTheInformationDictionaryLeavesSomethingOut", () => {
  const metadata = xmp({ "dc:title": "Another title", "dc:creator": ["Ana", "Ben"], "dc:description": "Day hikes",
    "pdf:keywords": "trails", "xmp:creatortool": "Trail Writer", "pdf:producer": "Trail PDF",
    "xmp:createdate": "2027-01-05T09:30:00+02:00", "xmp:modifydate": "2027-01-06" });

  expect(readProperties({ Title: "Trail guide" }, metadata, null)).toEqual({ ...none, title: "Trail guide",
    author: "Ana, Ben", subject: "Day hikes", keywords: "trails", creator: "Trail Writer", producer: "Trail PDF",
    created: "2027-01-05T09:30:00+02:00", modified: "2027-01-06T00:00:00+00:00" });
});

it.each([
  ["D:20270105093015-05'30'", "2027-01-05T09:30:15-05:30"],
  ["D:20270105093015+14'00", "2027-01-05T09:30:15+14:00"],
  ["D:20270105093015Z", "2027-01-05T09:30:15+00:00"],
  ["D:2027", "2027-01-01T00:00:00+00:00"],
  ["20270105", "2027-01-05T00:00:00+00:00"],
  ["2027-01-05T09:30:15.250Z", "2027-01-05T09:30:15+00:00"],
  ["D:20270230", null],
  ["D:20270105093015+14'30'", null],
  ["D:20270105093015+15'00'", null],
  ["January 5, 2027", null],
])("readProperties_ShouldGiveTheDate_WhenGiven%s", (date, expected) => {
  expect(readProperties({ CreationDate: date }, null, null).created).toBe(expected);
});
