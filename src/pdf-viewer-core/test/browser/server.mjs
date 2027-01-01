// Static file server for browser tests, rooted at the repository. It supports range requests, as pdf.js expects.
import { createReadStream } from "node:fs";
import { stat } from "node:fs/promises";
import { createServer } from "node:http";
import { dirname, extname, join, normalize } from "node:path";
import { fileURLToPath } from "node:url";

const packageRoot = join(dirname(fileURLToPath(import.meta.url)), "..", "..");
const repositoryRoot = join(packageRoot, "..", "..");
const contentTypes = { ".html": "text/html", ".js": "text/javascript", ".mjs": "text/javascript", ".css": "text/css",
  ".pdf": "application/pdf", ".wasm": "application/wasm", ".json": "application/json" };

const port = Number(process.argv[2]);

createServer(async (request, response) => {
  const { pathname: requested } = new URL(request.url, "http://localhost");
  // Sends the same file as a server that hasn't measured it does: in chunks, without a Content-Length or ranges.
  const unmeasured = requested.startsWith("/unmeasured/");
  const pathname = unmeasured ? requested.slice("/unmeasured".length) : requested;
  // The harness is on 127.0.0.1, so this sends a request to the same file on another origin, localhost.
  if (pathname.startsWith("/elsewhere/")) {
    response.writeHead(302, { Location: `http://localhost:${port}${pathname.slice("/elsewhere".length)}` }).end();
    return;
  }
  // Answers another origin as a storage service might: Range is allowed through CORS, and no other header.
  const origin = request.headers.origin;
  const cors = origin !== undefined && origin !== `http://${request.headers.host}`
    ? { "Access-Control-Allow-Origin": origin, "Access-Control-Expose-Headers": "Accept-Ranges" }
    : {};
  if (request.method === "OPTIONS") {
    response.writeHead(204, { ...cors, "Access-Control-Allow-Headers": "Range" }).end();
    return;
  }
  let decoded;
  try {
    decoded = normalize(decodeURIComponent(pathname));
  } catch {
    // A malformed escape, which a test sends on purpose, is a bad request rather than a crash.
    response.writeHead(400).end();
    return;
  }
  const path = decoded.includes(join("tests", "PdfViewerFixtures"))
    ? join(repositoryRoot, decoded)
    : join(packageRoot, decoded);
  let info;
  try {
    info = await stat(path);
  } catch {
    response.writeHead(404).end();
    return;
  }
  if (unmeasured) {
    response.writeHead(200, { "Content-Type": contentTypes[extname(path)] });
    createReadStream(path).pipe(response);
    return;
  }
  const headers = { ...cors, "Content-Type": contentTypes[extname(path)] ?? "application/octet-stream",
    "Accept-Ranges": "bytes" };
  const range = /^bytes=(\d+)-(\d*)$/.exec(request.headers.range ?? "");
  if (range === null) {
    response.writeHead(200, { ...headers, "Content-Length": info.size });
    createReadStream(path).pipe(response);
    return;
  }
  const start = Number(range[1]);
  const end = range[2] === "" ? info.size - 1 : Math.min(Number(range[2]), info.size - 1);
  response.writeHead(206, { ...headers, "Content-Length": end - start + 1, "Content-Range": `bytes ${start}-${end}/${info.size}` });
  createReadStream(path, { start, end }).pipe(response);
}).listen(port, "127.0.0.1");
