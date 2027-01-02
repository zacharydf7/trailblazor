import type { Page } from "@playwright/test";
import { expect, test } from "@playwright/test";
import { openViewer } from "./support.js";

/** Selects the text from one element to the end of another, presses the copy keys and returns the copied plain text. */
async function copy(page: Page, from: string, to = from): Promise<string> {
  await page.evaluate(([start, end]) => {
    const last = document.querySelector(end!)!;
    getSelection()!.setBaseAndExtent(document.querySelector(start!)!, 0, last, last.childNodes.length);
    addEventListener("copy", (event) =>
      (window as unknown as { copied: string }).copied = event.clipboardData!.getData("text/plain"), { once: true });
  }, [from, to]);
  await page.keyboard.press("ControlOrMeta+c");
  return page.evaluate(() => (window as unknown as { copied: string }).copied);
}

test("copy_ShouldWriteLigaturesOut_WhenAPagesTextHoldsThem", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 });
  // Stands in for a run in a font that maps a ligature to a single character.
  await page.locator(".textLayer span").first().evaluate((run) => run.textContent = "the o\uFB03ce\0 \uFB01le");

  expect(await copy(page, ".textLayer span")).toBe("the office file");
  // A drag can end beside the page's text, such as on a region or between two pages.
  expect(await copy(page, ".textLayer span", ".tb-pdf-page")).toContain("the office file");
});

test("copy_ShouldBeLeftToTheBrowser_WhenTheSelectionIsNotOnAPage", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 });
  await page.evaluate(() => {
    const note = document.createElement("p");
    note.id = "note";
    note.textContent = "the o\uFB03ce";
    document.querySelector(".tb-pdf-viewport")!.append(note);
  });

  // The event has no text yet, since the browser sets it once the listeners have run.
  expect(await copy(page, "#note")).toBe("");
});
