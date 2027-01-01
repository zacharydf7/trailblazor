import { expect, test } from "@playwright/test";
import { readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { type BridgeWindow, attachWithButton, fixturesDirectory, fixtureUrl, fullScreenCalls, openViewer }
  from "./support.js";

const sizeOf = (fixture: string) => statSync(join(fixturesDirectory, `${fixture}.pdf`)).size;

test("getProperties_ShouldGiveWhatTheDocumentSays_WhenItSaysEverything", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "details");

  const properties = await viewer.host.evaluate((element: PdfViewerElement) => element.getProperties());

  expect(properties).toEqual({
    title: "Trail guide", author: "Ranger Ana", subject: "Day hikes", keywords: "trails, maps",
    creator: "Trail Writer 2", producer: "Trail PDF 1.4", created: "2027-01-05T09:30:00+02:00",
    modified: "2027-01-06T00:00:00+00:00", pdfVersion: "1.7", fileSize: sizeOf("details"),
  });
});

test("getProperties_ShouldGiveOnlyTheVersionAndSize_WhenTheDocumentSaysNothing", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const properties = await viewer.host.evaluate((element: PdfViewerElement) => element.getProperties());

  expect(Object.entries(properties).filter(([, value]) => value !== null))
    .toEqual([["pdfVersion", "1.7"], ["fileSize", sizeOf("letter")]]);
});

test("getProperties_ShouldGiveTheSize_WhenTheDocumentIsAFile", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  const bytes = [...readFileSync(join(fixturesDirectory, "details.pdf"))];

  const size = await viewer.host.evaluate(async (element: PdfViewerElement, content) => {
    await element.open({ kind: "file", file: new File([new Uint8Array(content)], "details.pdf") });
    return (await element.getProperties()).fileSize;
  }, bytes);

  expect(size).toBe(bytes.length);
});

test("getProperties_ShouldGiveTheSize_WhenTheServerDoesNotSendIt", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  const size = await viewer.host.evaluate(async (element: PdfViewerElement, url) => {
    await element.open({ kind: "url", url });
    return (await element.getProperties()).fileSize;
  }, `/unmeasured${fixtureUrl("details")}`);

  expect(size).toBe(sizeOf("details"));
});

test("getAttachments_ShouldListTheFilesWithTheirNamesAndDescriptions_WhenTheDocumentHasSome", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "details");

  const [attachments, text] = await viewer.host.evaluate(async (element: PdfViewerElement) => {
    const found = await element.getAttachments();
    return [found, new TextDecoder().decode(await element.getAttachmentData(found[0]!.id))] as const;
  });

  expect(attachments.map(({ fileName, description }) => [fileName, description]))
    .toEqual([["señales.txt", "Señales del camino"], ["ridge.xml", null]]);
  expect(text).toBe("Bring water.");
});

test("getAttachments_ShouldBeEmpty_WhenTheDocumentHasNone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });

  expect(await viewer.host.evaluate((element: PdfViewerElement) => element.getAttachments())).toEqual([]);
});

test("getAttachmentData_ShouldReject_WhenNoAttachmentHasTheId", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "details");

  await expect(viewer.host.evaluate((element: PdfViewerElement) => element.getAttachmentData("missing")))
    .rejects.toThrow("missing");
});

test("downloadAttachment_ShouldSaveTheFileUnderItsOwnName_WhenCalled", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "details");

  const [download] = await Promise.all([page.waitForEvent("download"),
    viewer.host.evaluate(async (element: PdfViewerElement) =>
      element.downloadAttachment((await element.getAttachments())[1]!.id))]);

  expect(download.suggestedFilename()).toBe("ridge.xml");
  expect(readFileSync(await download.path(), "utf8")).toBe("<map/>");
});

test("setFullScreen_ShouldFillTheScreenAndComeBackSayingSo_WhenAskedFromAClick", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await attachWithButton(viewer);
  await expect(viewer.host).toHaveAttribute("data-full-screen", "false");

  await page.getByText("Fill").click();

  await expect(viewer.host).toHaveAttribute("data-full-screen", "true");
  await expect(viewer.host.locator("[aria-live]")).toHaveText("Full screen on");
  expect(await page.evaluate(() => document.fullscreenElement?.localName)).toBe("tb-pdf-viewer");

  await page.evaluate(() => (window as unknown as BridgeWindow).bridge.setFullScreen(false));

  await expect(viewer.host).toHaveAttribute("data-full-screen", "false");
  await expect(viewer.host.locator("[aria-live]")).toHaveText("Full screen off");
  expect(await fullScreenCalls(viewer))
    .toEqual([["NotifyFullScreenChanged", { on: true }], ["NotifyFullScreenChanged", { on: false }]]);
});

test("setFullScreen_ShouldReportAFailedCommand_WhenTheBrowserRefuses", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await attachWithButton(viewer);
  const events = await viewer.recordEvents("tb-pdf-error");
  await viewer.host.evaluate((element: PdfViewerElement) => {
    element.requestFullscreen = () => Promise.reject(new TypeError("Not now"));
  });

  await page.getByText("Fill").click();

  await expect.poll(events).toEqual([{ code: "command", message: "Not now", documentFailed: false }]);
  expect(await fullScreenCalls(viewer)).toEqual([]);
});

test("attach_ShouldSayFullScreenIsUnavailable_WhenTheBrowserHasNone", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await page.evaluate(() => Object.defineProperty(document, "fullscreenEnabled", { value: false }));

  await attachWithButton(viewer);

  expect(await fullScreenCalls(viewer)).toEqual([["NotifyFullScreenUnavailable"]]);
});
