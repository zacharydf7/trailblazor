import { expect, it, vi } from "vitest";
import { DocumentSession } from "../../src/document-session.js";
import type { EngineDocument, EnginePage } from "../../src/engine.js";
import type { Rotation } from "../../src/geometry.js";
import { normalizeRotation } from "../../src/geometry.js";

/** A page that only knows its own rotation, which is all a session asks a page for. */
function pageRotatedBy(own: Rotation): EnginePage {
  const geometry = (viewRotation: Rotation) =>
    ({ width: 600, height: 800, rotation: normalizeRotation(own + viewRotation) });
  return { geometry } as EnginePage;
}

const session = () => new DocumentSession({ pageCount: 3, pageLabels: null, loadedWholeSize: null } as EngineDocument);

it("getOutline_ShouldReadItAgain_WhenItFailedBefore", async () => {
  const getOutline = vi.fn<EngineDocument["getOutline"]>().mockRejectedValueOnce(new Error("The connection is down."))
    .mockResolvedValue([]);
  const documentSession = new DocumentSession({ getOutline } as Partial<EngineDocument> as EngineDocument);
  await expect(documentSession.getOutline()).rejects.toThrow("The connection is down.");

  expect(await documentSession.getOutline()).toEqual([]);
  await documentSession.getOutline();

  expect(getOutline).toHaveBeenCalledTimes(2);
});

it("viewRotation_ShouldBeViewingRotation_WhenPageHasNoRotationOfItsOwnSet", () => {
  expect(session().viewRotation(pageRotatedBy(90), 1, 180)).toBe(180);
});

it.each([[0, 270, 270], [90, 270, 180], [270, 90, 180], [180, 180, 0]] as const)(
  "viewRotation_ShouldReachRotationSetForPage_WhenPageIsRotatedBy%iAndSetTo%i", (own, set, expected) => {
    const documentSession = session();
    documentSession.setPageRotation(2, set);

    expect(documentSession.viewRotation(pageRotatedBy(own), 2, 90)).toBe(expected);
  });

it("viewRotation_ShouldLeaveOtherPagesAlone_WhenOnePageHasRotationSet", () => {
  const documentSession = session();
  documentSession.setPageRotation(2, 270);

  expect(documentSession.viewRotation(pageRotatedBy(0), 1, 90)).toBe(90);
});

it("setPageRotation_ShouldReturnPageToViewingRotation_WhenGivenNull", () => {
  const documentSession = session();
  documentSession.setPageRotation(2, 270);

  documentSession.setPageRotation(2, null);

  expect(documentSession.viewRotation(pageRotatedBy(0), 2, 90)).toBe(90);
});
