import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { expectRectsClose, openViewer } from "./support.js";

test("notes_ShouldBeButtonsNamedByTheirAuthors_WhenThePageHasThem", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const notes = viewer.pageElement(1).locator(".tb-pdf-note");

  // A sticky note with no text and a popup aren't notes.
  await expect(notes).toHaveCount(4);
  await expect(notes.nth(0)).toHaveAccessibleName("Note by Ranger Ana");
  await expect(notes.nth(0)).toHaveAccessibleDescription("Bring water.");
  await expect(notes.nth(1)).toHaveAccessibleName("Note");
  await expect(notes.nth(2)).toHaveAccessibleName("Note by Ranger Ana");
  await expect(notes.nth(2)).toHaveAccessibleDescription("Washed out");
  await expect(notes.nth(3)).toHaveAccessibleDescription("Steep section.");
  expectRectsClose(await viewer.boundsOnPage(notes.nth(0)), { x: 400, y: 122, width: 20, height: 20 }, 1);
  expectRectsClose(await viewer.boundsOnPage(notes.nth(2)), { x: 100, y: 642, width: 100, height: 50 }, 1);
});

test("note_ShouldDrawItsIcon_WhenTheDocumentDoesNot", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const notes = viewer.pageElement(1).locator(".tb-pdf-note");
  await expect(notes).toHaveCount(4);

  const backgrounds = await notes.evaluateAll((elements) =>
    elements.map((element) => getComputedStyle(element).backgroundColor));

  expect(backgrounds[0]).toBe("rgba(0, 0, 0, 0)");
  expect(backgrounds[1]).not.toBe("rgba(0, 0, 0, 0)");
  // A sticky note with no appearance is 22 units square from its top-left corner, as PDF readers draw its icon.
  expectRectsClose(await viewer.boundsOnPage(notes.nth(1)), { x: 400, y: 170, width: 22, height: 22 }, 1);
});

test("noteText_ShouldKeepItsLineBreaks_WhenTheyEndWithACarriageReturnAlone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(1);
  await note.hover();
  const text = note.locator(".tb-pdf-note__text");
  await expect(text).toBeVisible();

  // Each sentence starts a line of its own, though either would fit beside the other.
  const tops = await text.evaluate((element) => {
    const node = element.firstChild!;
    const content = node.textContent!;
    const range = element.ownerDocument.createRange();
    return ["Trail", "Gates"].map((word) => {
      range.setStart(node, content.indexOf(word));
      range.setEnd(node, content.indexOf(word) + word.length);
      return range.getBoundingClientRect().top;
    });
  });

  expect(tops[1]! - tops[0]!).toBeGreaterThan(10);
});

test("note_ShouldCoverItsFirstMarkedLine_WhenItCommentsOnMarkedText", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const highlight = viewer.pageElement(1).locator(".tb-pdf-note").nth(3);

  // The highlight marks two lines, 200 and then 100 units wide, but its note covers only the first.
  expectRectsClose(await viewer.boundsOnPage(highlight), { x: 100, y: 552, width: 200, height: 15 }, 1);
});

test("notes_ShouldComeAfterTheLinks_WhenThePageHasBoth", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  await expect(viewer.pageElement(1).locator(".tb-pdf-note")).toHaveCount(4);
  await expect(viewer.pageElement(1).locator(".tb-pdf-link")).toHaveCount(1);

  const layers = await viewer.pageElement(1).evaluate((element) =>
    [...element.children].map((child) => child.className).filter((name) => /tb-pdf-(links|notes)/.test(name)));

  expect(layers).toEqual(["tb-pdf-links", "tb-pdf-notes"]);
});

test("noteText_ShouldShowWhileHovered_WhenThePointerIsOverTheNote", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(2);
  const text = note.locator(".tb-pdf-note__text");
  await expect(text).toBeHidden();

  await note.hover();
  await expect(text).toBeVisible();
  await expect(text).toHaveText("Washed out");

  await page.mouse.move(5, 5);
  await expect(text).toBeHidden();
});

test("noteText_ShouldStayShown_WhenThePointerMovesFromTheNoteOntoIt", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(1);
  const text = note.locator(".tb-pdf-note__text");
  await note.hover();
  const noteBox = (await note.boundingBox())!;
  const textBox = (await text.boundingBox())!;

  // In small steps across the gap between them, as a real pointer moves.
  await page.mouse.move(textBox.x + textBox.width - 5, textBox.y + textBox.height / 2, { steps: 10 });

  expect(textBox.y).toBeGreaterThan(noteBox.y + noteBox.height);
  await expect(text).toBeVisible();
});

test("noteText_ShouldShow_WhenTheNoteHasKeyboardFocus", async ({ page, browserName }) => {
  test.skip(browserName === "webkit",
    "Safari's Tab skips buttons unless its \"Press Tab to highlight each item\" setting is on.");
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const notes = viewer.pageElement(1).locator(".tb-pdf-note");
  await expect(notes).toHaveCount(4);
  await page.locator(".tb-pdf-viewport").focus();

  // The page's link comes first.
  await page.keyboard.press("Tab");
  await page.keyboard.press("Tab");

  await expect(notes.nth(0)).toBeFocused();
  await expect(notes.nth(0).locator(".tb-pdf-note__text")).toBeVisible();
});

test("noteText_ShouldStayUntilPressedAgain_WhenTheNoteIsPressed", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(2);
  const text = note.locator(".tb-pdf-note__text");

  await note.click();
  await page.mouse.move(5, 5);
  await expect(text).toBeVisible();

  await note.click({ position: { x: 5, y: 5 } });
  await page.mouse.move(5, 5);
  await note.blur();
  await expect(text).toBeHidden();
});

test("noteText_ShouldHideUntilTheNoteIsLeft_WhenEscapeIsPressed", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(2);
  const text = note.locator(".tb-pdf-note__text");
  await note.click();
  await expect(text).toBeVisible();

  await note.press("Escape");
  await expect(text).toBeHidden();

  await page.mouse.move(5, 5);
  await note.blur();
  await note.hover();
  await expect(text).toBeVisible();
});

test("escape_ShouldBeUsedUp_OnlyWhenPressedOnANoteWhoseTextShows", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const notes = viewer.pageElement(1).locator(".tb-pdf-note");
  await expect(notes).toHaveCount(4);
  // As a dialog around the viewer hears it, once everything else has.
  await page.evaluate(() => {
    const record = window as unknown as { escapes: boolean[] };
    record.escapes = [];
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape") {
        record.escapes.push(event.defaultPrevented);
      }
    });
  });

  // On a note whose text shows, the key is used up.
  await notes.nth(2).click();
  await notes.nth(2).press("Escape");
  // With a note only hovered, and focus elsewhere, it isn't either.
  await page.locator(".tb-pdf-viewport").focus();
  await notes.nth(0).hover();
  await page.keyboard.press("Escape");

  expect(await page.evaluate(() => (window as unknown as { escapes: boolean[] }).escapes)).toEqual([true, false]);
});

test("noteText_ShouldHide_WhenEscapeIsPressedWhileTheNoteIsOnlyHovered", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(2);
  const text = note.locator(".tb-pdf-note__text");
  await page.locator(".tb-pdf-viewport").focus();
  await note.hover();
  await expect(text).toBeVisible();

  await page.keyboard.press("Escape");

  await expect(text).toBeHidden();
  await expect(page.locator(".tb-pdf-viewport")).toBeFocused();
});

test("noteText_ShouldStayOpenAndShowAgain_WhenEscapeIsPressedAfterTheNoteWasPressedOpenAndLeft", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const note = viewer.pageElement(1).locator(".tb-pdf-note").nth(2);
  const text = note.locator(".tb-pdf-note__text");
  await note.click();
  await page.mouse.move(5, 5);
  await note.blur();
  await expect(text).toBeVisible();

  await page.keyboard.press("Escape");
  await expect(text).toBeVisible();

  // Pressed again, it closes, and hovering shows it as before.
  await note.click();
  await page.mouse.move(5, 5);
  await note.blur();
  await expect(text).toBeHidden();
  await note.hover();
  await expect(text).toBeVisible();
});

test("noteText_ShouldOpenTowardTheMiddleOfThePage_WhenTheNoteIsNearAnEdge", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const notes = viewer.pageElement(1).locator(".tb-pdf-note");
  const pageBox = (await viewer.pageElement(1).boundingBox())!;

  // Near the top right, it opens below and to the left.
  await notes.nth(0).hover();
  const rightNote = (await notes.nth(0).boundingBox())!;
  const rightText = (await notes.nth(0).locator(".tb-pdf-note__text").boundingBox())!;
  expect(rightText.x + rightText.width).toBeCloseTo(rightNote.x + rightNote.width, 0);
  expect(rightText.y).toBeGreaterThan(rightNote.y + rightNote.height);

  // Near the bottom left, it opens above and to the right.
  await notes.nth(2).hover();
  const lowNote = (await notes.nth(2).boundingBox())!;
  const lowText = (await notes.nth(2).locator(".tb-pdf-note__text").boundingBox())!;
  expect(lowText.x).toBeCloseTo(lowNote.x, 0);
  expect(lowText.y + lowText.height).toBeLessThan(lowNote.y);
  expect(lowText.y).toBeGreaterThan(pageBox.y);
});

test("notes_ShouldTakeTheirNamesFromTheLabels_WhenTheLabelsChange", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "notes");
  const notes = viewer.pageElement(1).locator(".tb-pdf-note");
  await expect(notes).toHaveCount(4);

  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.labels = { note: "Notiz", noteBy: "Notiz von {0}" };
  });

  await expect(notes.nth(0)).toHaveAccessibleName("Notiz von Ranger Ana");
  await expect(notes.nth(1)).toHaveAccessibleName("Notiz");
});

test("notes_ShouldNotShow_WhenThePageHasNone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "links");
  await expect(viewer.pageElement(1).locator(".tb-pdf-link")).toHaveCount(4);

  await expect(viewer.pageElement(1).locator(".tb-pdf-notes")).toHaveCount(0);
});
