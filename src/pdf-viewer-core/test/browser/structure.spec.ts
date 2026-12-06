import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import type { PdfViewerElement } from "../../src/viewer-element.js";
import { fixtureUrl, openViewer, Viewer } from "./support.js";

// The tagged fixture's page has the heading "Trail guide"; a paragraph; a list of Map and Compass; a table with the
// header row Trail and Miles, the rows 4 and 6, which Ridge heads across both, and the row "All trails" across both
// columns; the figure "Trail map"; and the formula "x squared plus one", whose text is x2+1.

/** Each structure element of the first page: its role, its level, its name, and the text of the runs it owns. */
function structure(page: Page) {
  return page.locator(".tb-pdf-page").first().evaluate((element) =>
    [...element.querySelectorAll(".tb-pdf-structure [role]")].map((part) => ({
      role: part.getAttribute("role"),
      level: part.getAttribute("aria-level"),
      name: part.getAttribute("aria-label"),
      text: (part.getAttribute("aria-owns") ?? "").split(" ").filter(Boolean)
        .map((id) => element.ownerDocument.getElementById(id)?.textContent?.trim() ?? `missing ${id}`).join(" "),
    })));
}

test("structure_ShouldGiveTheTagsTheirRolesAndTheirText_WhenTheDocumentIsTagged", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "tagged");

  await expect(page.locator(".tb-pdf-structure")).toHaveCount(1);
  expect(await structure(page)).toEqual([
    { role: "heading", level: "1", name: null, text: "Trail guide" },
    { role: "paragraph", level: null, name: null, text: "Pack water and a map." },
    { role: "list", level: null, name: null, text: "" },
    { role: "listitem", level: null, name: null, text: "Map" },
    { role: "listitem", level: null, name: null, text: "Compass" },
    { role: "table", level: null, name: null, text: "" },
    { role: "row", level: null, name: null, text: "" },
    { role: "columnheader", level: null, name: null, text: "Trail" },
    { role: "columnheader", level: null, name: null, text: "Miles" },
    { role: "row", level: null, name: null, text: "" },
    { role: "rowheader", level: null, name: null, text: "Ridge" },
    { role: "cell", level: null, name: null, text: "4" },
    { role: "row", level: null, name: null, text: "" },
    { role: "cell", level: null, name: null, text: "6" },
    { role: "row", level: null, name: null, text: "" },
    { role: "cell", level: null, name: null, text: "All trails" },
    { role: "img", level: null, name: "Trail map", text: "" },
    { role: "img", level: null, name: "x squared plus one", text: "" },
  ]);
  await expect(page.locator(".markedContent", { hasText: "x2+1" })).toHaveAttribute("aria-hidden", "true");
  await expect(page.locator(".tb-pdf-structure [role=cell][aria-colspan='2']")).toHaveCount(1);
  await expect(page.locator(".tb-pdf-structure [role=rowheader][aria-rowspan='2']")).toHaveCount(1);
});

test("taggedText_ShouldStayWhereThePageDrawsIt_WhenTheDocumentIsTagged", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "tagged");
  await expect(page.locator(".tb-pdf-structure")).toHaveCount(1);

  const pageBox = (await viewer.pageElement().boundingBox())!;
  const run = (await viewer.pageElement().locator(".markedContent span", { hasText: "Ridge" }).boundingBox())!;

  // The page draws Ridge 330 units in and with its baseline 80 down, on a page 612 by 792.
  expect((run.x - pageBox.x) / pageBox.width).toBeCloseTo(330 / 612, 2);
  expect((run.y + run.height - pageBox.y) / pageBox.height).toBeCloseTo(80 / 792, 1);
});

test("structure_ShouldBeThere_WhenThePagesTextIsReady", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "tagged");

  await expect(viewer.pageElement()).toHaveAttribute("data-text-state", "ready");

  // Counted once, not waited for: a test that waits for the text has the structure too.
  expect(await page.locator(".tb-pdf-structure").count()).toBe(1);
});

test("structure_ShouldBeAbsent_WhenTheDocumentIsntTagged", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 });
  await expect(viewer.pageElement()).toHaveAttribute("data-text-state", "ready");

  await expect(page.locator(".tb-pdf-structure")).toHaveCount(0);
  await expect(viewer.pageElement().locator(".textLayer")).toContainText("Page 1");
});

test("structure_ShouldPointOnlyToItsOwnViewersText_WhenTwoViewersShowTheSameDocument", async ({ page }) => {
  const viewer = new Viewer(page);
  await viewer.goto();
  await page.evaluate(async (url) => {
    const second = document.createElement("tb-pdf-viewer") as PdfViewerElement;
    second.id = "second";
    document.body.append(second);
    await Promise.all([document.querySelector<PdfViewerElement>("#viewer")!.open({ kind: "url", url }),
      second.open({ kind: "url", url })]);
  }, fixtureUrl("tagged"));
  await expect(page.locator(".tb-pdf-structure")).toHaveCount(2);

  const owners = await page.evaluate(() => [...document.querySelectorAll("tb-pdf-viewer")].map((host) =>
    [...host.querySelectorAll("[aria-owns]")].flatMap((part) => part.getAttribute("aria-owns")!.split(" "))
      .every((id) => host.contains(document.getElementById(id)))));
  const ids = await page.evaluate(() => [...document.querySelectorAll(".markedContent[id]")].map(({ id }) => id));

  expect(owners).toEqual([true, true]);
  expect(new Set(ids).size).toBe(ids.length);
});

test("structure_ShouldBeFoundByRole_WhenATestUsesPlaywrightsRoleLocators", async ({ page }) => {
  await openViewer(page, { initialZoom: 1 }, "tagged");

  await expect(page.getByRole("heading", { level: 1, name: "Trail guide" })).toHaveCount(1);
  await expect(page.getByRole("rowheader", { name: "Ridge" })).toHaveCount(1);
  await expect(page.getByRole("img", { name: "x squared plus one" })).toHaveCount(1);
});

// The tagged-pages fixture has twelve pages, and page N has the heading "Section N".

test("structure_ShouldBeOnlyOnMountedPagesAndComeBackWithThePage_WhenTheDocumentIsLong", async ({ page }) => {
  const viewer = await openViewer(page, { initialZoom: 1 }, "tagged-pages");
  const headings = async (mounted: number[]) => {
    for (let pageNumber = 1; pageNumber <= 12; pageNumber++) {
      await expect(page.getByRole("heading", { name: `Section ${pageNumber}`, exact: true }))
        .toHaveCount(mounted.includes(pageNumber) ? 1 : 0);
    }
  };

  const mounted = await viewer.mountedPages();
  expect(mounted).toContain(1);
  expect(mounted).not.toContain(12);
  await headings(mounted);
  await expect(viewer.pageElement(12)).toHaveAttribute("role", "group");
  await expect(viewer.pageElement(12)).toHaveAttribute("aria-label", "Page 12 of 12");
  expect(await viewer.pageElement(12).evaluate((element) => element.childElementCount)).toBe(0);

  await viewer.goToPage(12);
  const mountedAtEnd = await viewer.mountedPages();

  expect(mountedAtEnd).toContain(12);
  expect(mountedAtEnd).not.toContain(1);
  await headings(mountedAtEnd);
  await expect(viewer.pageElement(1)).toHaveAttribute("aria-label", "Page 1 of 12");
  expect(await viewer.pageElement(1).evaluate((element) => element.childElementCount)).toBe(0);

  await viewer.goToPage(1);
  const mountedAgain = await viewer.mountedPages();

  expect(mountedAgain).toContain(1);
  await headings(mountedAgain);
});

test.describe("accessibility tree", () => {
  test.skip(({ browserName }) => browserName !== "chromium", "Only Chromium's debugging protocol gives the tree.");

  interface AxNode {
    nodeId: string;
    ignored: boolean;
    role?: { value: string };
    name?: { value: string };
    properties?: { name: string; value: { value: unknown } }[];
    childIds?: string[];
  }

  /** Chromium's computed accessibility tree for the page, with ways to read it. */
  async function accessibilityTree(page: Page) {
    const cdp = await page.context().newCDPSession(page);
    const { nodes } = await cdp.send("Accessibility.getFullAXTree") as { nodes: AxNode[] };
    await cdp.detach();
    const byId = new Map(nodes.map((node) => [node.nodeId, node]));
    const children = (node: AxNode) => (node.childIds ?? []).map((id) => byId.get(id))
      .filter((child) => child !== undefined);
    const text = (node: AxNode): string => node.role?.value === "StaticText" ? node.name?.value ?? ""
      : children(node).map(text).join("").trim();
    /** The nodes under a node that the browser exposes, through any it ignores. */
    const shownBelow = (node: AxNode): AxNode[] =>
      children(node).flatMap((child) => child.ignored ? shownBelow(child) : [child, ...shownBelow(child)]);
    const shown = nodes.filter((node) => !node.ignored);
    const withRole = (role: string) => shown.filter((node) => node.role?.value === role);
    const group = (name: string) => {
      const node = withRole("group").find((each) => each.name?.value === name);
      expect(node, `the group "${name}"`).toBeDefined();
      return node!;
    };
    return { byId, text, shownBelow, withRole, group };
  }

  test("structure_ShouldReachTheBrowsersAccessibilityTree_WhenTheDocumentIsTagged", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "tagged");
    await expect(page.locator(".tb-pdf-structure")).toHaveCount(1);
    await expect(viewer.pageElement()).toHaveAttribute("data-text-state", "ready");

    const { byId, text, withRole } = await accessibilityTree(page);

    const heading = withRole("heading").find((node) => text(node) === "Trail guide");
    expect(heading?.properties?.find(({ name }) => name === "level")?.value.value).toBe(1);
    expect(withRole("paragraph").map(text)).toContain("Pack water and a map.");
    const [list] = withRole("list");
    expect(list!.childIds!.map((id) => byId.get(id)!).filter((node) => node.role?.value === "listitem").map(text))
      .toEqual(["Map", "Compass"]);
    expect(withRole("columnheader").map(text)).toEqual(["Trail", "Miles"]);
    expect(withRole("rowheader").map(text)).toEqual(["Ridge"]);
    expect(withRole("cell").map(text)).toEqual(["4", "6", "All trails"]);
    expect(withRole("image").map((node) => node.name?.value)).toEqual(["Trail map", "x squared plus one"]);
    // The formula is read only as its alternate text.
    expect(withRole("StaticText").map((node) => node.name?.value)).not.toContain("x2+1");
  });

  test("unloadedPage_ShouldBeANamedGroupWithNothingInIt_WhenItIsFarFromTheView", async ({ page }) => {
    const viewer = await openViewer(page, { initialZoom: 1 }, "tagged-pages");
    const mounted = await viewer.mountedPages();

    const atStart = await accessibilityTree(page);
    expect(atStart.withRole("heading").map(atStart.text)).toEqual(mounted.map((number) => `Section ${number}`));
    expect(atStart.shownBelow(atStart.group("Page 12 of 12"))).toEqual([]);
    expect(atStart.shownBelow(atStart.group("Page 1 of 12")).map(atStart.text)).toContain("Section 1");

    await viewer.goToPage(12);
    const mountedAtEnd = await viewer.mountedPages();

    const atEnd = await accessibilityTree(page);
    expect(atEnd.withRole("heading").map(atEnd.text)).toEqual(mountedAtEnd.map((number) => `Section ${number}`));
    expect(atEnd.shownBelow(atEnd.group("Page 1 of 12"))).toEqual([]);
    const lastPage = atEnd.shownBelow(atEnd.group("Page 12 of 12"));
    expect(lastPage.filter((node) => node.role?.value === "heading").map(atEnd.text)).toEqual(["Section 12"]);
    expect(lastPage.filter((node) => node.role?.value === "paragraph").map(atEnd.text))
      .toEqual(["Page 12 of the guide."]);

    await viewer.goToPage(1);
    await viewer.mountedPages();

    const back = await accessibilityTree(page);
    const firstPage = back.shownBelow(back.group("Page 1 of 12"));
    expect(firstPage.filter((node) => node.role?.value === "heading").map(back.text)).toEqual(["Section 1"]);
  });
});
