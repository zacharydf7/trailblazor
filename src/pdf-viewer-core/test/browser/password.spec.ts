import { expect, test } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { fixtureUrl, Viewer } from "./support.js";

/** Answers each password question with the next of `answers`, recording whether each said the last one was wrong. */
async function answerPasswords(viewer: Viewer, answers: (string | null)[]): Promise<() => Promise<boolean[]>> {
  await viewer.host.evaluate((element: PdfViewerElement, given) => {
    const asked: boolean[] = [];
    Object.assign(window, { asked });
    element.setPasswordProvider(async (incorrect) => {
      asked.push(incorrect);
      return given.shift() ?? null;
    });
  }, answers);
  return () => viewer.page.evaluate(() => (window as unknown as { asked: boolean[] }).asked);
}

function openEncrypted(viewer: Viewer): Promise<void> {
  return viewer.host.evaluate((element: PdfViewerElement, url) => void element.open({ kind: "url", url }),
    fixtureUrl("encrypted-user"));
}

test("passwordProvider_ShouldOpenTheDocument_WhenItGivesTheRightPassword", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const asked = await answerPasswords(viewer, ["user"]);

  await openEncrypted(viewer);

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  expect(await asked()).toEqual([false]);
});

test("passwordProvider_ShouldBeAskedAgainAndToldItWasWrong_WhenAPasswordIsWrong", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  const asked = await answerPasswords(viewer, ["wrong", "user"]);

  await openEncrypted(viewer);

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  expect(await asked()).toEqual([false, true]);
});

test("passwordProvider_ShouldNotFetchTheFileAgain_WhenAWrongPasswordIsRetried", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  let requests = 0;
  page.on("request", (request) => {
    if (request.url().endsWith("encrypted-user.pdf")) {
      requests++;
    }
  });
  const asked = await answerPasswords(viewer, ["wrong", "user"]);

  await openEncrypted(viewer);

  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
  expect(await asked()).toEqual([false, true]);
  expect(requests).toBe(1);
});

test("passwordProvider_ShouldFailTheDocumentWithPasswordRequired_WhenItGivesUp", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await answerPasswords(viewer, [null]);

  await openEncrypted(viewer);

  await expect(viewer.host).toHaveAttribute("data-document-state", "error");
  await expect(viewer.host).toHaveAttribute("data-error-code", "password-required");
});

test("passwordProvider_ShouldOpenTheNewDocument_WhenAnotherOpensWhileAQuestionWaits", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await viewer.host.evaluate((element: PdfViewerElement) => {
    Object.assign(window, { asked: 0 });
    element.setPasswordProvider(() => {
      (window as unknown as { asked: number }).asked++;
      return new Promise<string | null>(() => {});
    });
  });
  await openEncrypted(viewer);
  await expect.poll(() => page.evaluate(() => (window as unknown as { asked: number }).asked)).toBe(1);

  await viewer.open("letter");

  await expect(viewer.host).toHaveAttribute("data-page-count", "3");
  await expect(viewer.host).toHaveAttribute("data-document-state", "ready");
});
