import { expect, it } from "vitest";
import type { LinkAnnotation } from "../../src/engine.js";
import { pageLinks } from "../../src/engine.js";

const view: [number, number, number, number] = [0, 0, 600, 800];

/** A link to a named destination, 20 units tall, `top` units from the top of the page. */
const linkTo = (dest: string, top: number): LinkAnnotation =>
  ({ subtype: "Link", rect: [72, 780 - top, 272, 800 - top], dest });

/** Resolves destinations only when told to, recording which were asked for. */
function heldDestinations() {
  const asked: string[] = [];
  const answers = new Map<string, (page: number | null) => void>();
  const resolve = (destination: unknown) => new Promise<number | null>((answer) => {
    asked.push(destination as string);
    answers.set(destination as string, answer);
  });
  return { asked, resolve, answer: (destination: string, page: number | null) => answers.get(destination)!(page) };
}

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

it("pageLinks_ShouldAskForEveryDestinationAtOnce_WhenThePageLinksToOtherPages", async () => {
  const destinations = heldDestinations();

  const links = pageLinks([linkTo("a", 0), linkTo("b", 40), linkTo("c", 80)], view, 1, 5, destinations.resolve);
  await settle();

  expect(destinations.asked).toEqual(["a", "b", "c"]);
  ["a", "b", "c"].forEach((destination, index) => destinations.answer(destination, index + 2));
  expect((await links).map((link) => "page" in link && link.page)).toEqual([2, 3, 4]);
});

it("pageLinks_ShouldKeepTheAnnotationsOrder_WhenLaterDestinationsResolveFirst", async () => {
  const destinations = heldDestinations();
  const annotations: LinkAnnotation[] = [
    linkTo("first", 0),
    { subtype: "Widget", rect: [72, 700, 272, 720] },
    { subtype: "Link", rect: [72, 680, 272, 700], url: "https://example.com/" },
    linkTo("nowhere", 140),
    linkTo("last", 180),
    { subtype: "Link", rect: [72, 580, 272, 600], action: "NextPage" },
  ];

  const links = pageLinks(annotations, view, 1, 5, destinations.resolve);
  await settle();
  destinations.answer("last", 5);
  destinations.answer("nowhere", null);
  destinations.answer("first", 3);

  expect(await links).toEqual([
    { rect: { x: 72, y: 0, width: 200, height: 20 }, page: 3 },
    { rect: { x: 72, y: 100, width: 200, height: 20 }, url: "https://example.com/" },
    { rect: { x: 72, y: 180, width: 200, height: 20 }, page: 5 },
    { rect: { x: 72, y: 200, width: 200, height: 20 }, page: 2 },
  ]);
});
