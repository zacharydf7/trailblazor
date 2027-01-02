import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { fetchDocument } from "../../src/engine.js";

const url = new URL("https://files.example/guide.pdf");
const size = 200_000;
const file = Uint8Array.from({ length: size }, (_, index) => index % 251);
const asked: RequestInit[] = [];
/** What the server sends for a range, which each test can change. */
let part: (begin: number, end: number) => Response;

/** A response, which unlike one a script makes says where it came from. */
function response(body: Uint8Array<ArrayBuffer>, init: ResponseInit, from = url.href): Response {
  return Object.defineProperty(new Response(body, init), "url", { value: from });
}

beforeEach(() => {
  asked.length = 0;
  part = (begin, end) => response(file.slice(begin, end), { status: 206 });
  vi.stubGlobal("location", new URL("https://app.example/"));
  vi.stubGlobal("fetch", async (_: URL, init: RequestInit) => {
    asked.push(init);
    const range = /^bytes=(\d+)-(\d+)$/.exec(new Headers(init.headers).get("Range") ?? "");
    return range === null
      ? response(file, { headers: { "Accept-Ranges": "bytes", "Content-Length": String(size) } })
      : part(Number(range[1]), Number(range[2]) + 1);
  });
});

afterEach(() => void vi.unstubAllGlobals());

/** Opens the document over ranges and fetches one of its parts. */
async function fetchPart(begin: number, end: number, source: { withCredentials?: boolean } = {}): Promise<Uint8Array> {
  const fetched = await fetchDocument(url, { kind: "url", url: url.href, ...source });
  return "fetchPart" in fetched ? fetched.fetchPart(begin, end, new AbortController().signal)
    : expect.unreachable("The document loaded whole.");
}

it("fetchPart_ShouldGiveThePart_WhenTheServerAnswersWithTheRange", async () => {
  expect(await fetchPart(65_536, 131_072)).toEqual(file.slice(65_536, 131_072));
});

it("fetchPart_ShouldCutOutThePart_WhenTheServerSendsTheWholeFile", async () => {
  part = () => response(file, { status: 200 });

  expect(await fetchPart(65_536, 131_072)).toEqual(file.slice(65_536, 131_072));
});

it("fetchPart_ShouldFail_WhenThePartComesIncomplete", async () => {
  part = (begin, end) => response(file.slice(begin, end - 1), { status: 206 });

  await expect(fetchPart(0, 100)).rejects.toMatchObject({ code: "network", message: expect.stringContaining("incomplete") });
});

it("fetchPart_ShouldFail_WhenThePartComesFromAnotherOrigin", async () => {
  part = (begin, end) => response(file.slice(begin, end), { status: 206 }, "https://mirror.example/guide.pdf");

  await expect(fetchPart(0, 100)).rejects.toMatchObject({ code: "network", message: expect.stringContaining("origin") });
});

it.each([[true, "include"], [false, "same-origin"]])(
  "fetchDocument_ShouldSendCredentialsAsAsked_WhenWithCredentialsIs%s", async (withCredentials, credentials) => {
    await fetchPart(0, 100, { withCredentials });

    expect(asked.map((init) => init.credentials)).toEqual([credentials, credentials]);
  });
