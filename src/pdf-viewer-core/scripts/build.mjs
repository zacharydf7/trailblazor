// Builds the viewer into dist/, copies it to Trailblazor.PdfViewer's static web assets, and writes the package's
// third-party notices from the pdf.js files it copies. The output is committed, so building the package needs no Node,
// and CI fails if a fresh build differs from what's committed.
import { build } from "esbuild";
import { cp, mkdir, readdir, readFile, rm, writeFile } from "node:fs/promises";
import { basename, dirname, join, relative } from "node:path";
import { fileURLToPath } from "node:url";

const pdfJsVersion = "6.5.438";
const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const dist = join(root, "dist");
const project = join(root, "..", "Trailblazor.PdfViewer");
const webAssets = join(project, "wwwroot");
const pdfJs = join(root, "node_modules", "pdfjs-dist");
// pdf.js's build for older browsers. Its other build calls methods newer than the oldest browsers Trailblazor supports.
const pdfJsBuild = join(pdfJs, "legacy", "build");

const { version } = JSON.parse(await readFile(join(pdfJs, "package.json"), "utf8"));
if (version !== pdfJsVersion) {
  throw new Error(`pdfjs-dist is ${version}, but the viewer ships ${pdfJsVersion}. Run npm ci.`);
}

await rm(dist, { recursive: true, force: true });
await mkdir(join(dist, "pdfjs", "wasm"), { recursive: true });

await build({
  entryPoints: [join(root, "src", "index.ts")],
  outfile: join(dist, "tb-pdf-viewer.js"),
  bundle: true,
  format: "esm",
  target: "es2022",
  minify: true,
  sourcemap: true,
});
await cp(join(root, "src", "tb-pdf-viewer.css"), join(dist, "tb-pdf-viewer.css"));

// pdf.js files ship byte for byte, except the worker. Scripting stays off, so its sandbox and QuickJS are left out. Of
// its standard fonts, only Symbol and ZapfDingbats ship: a PDF that doesn't embed one of the others uses the system's
// fonts.
await checkBundled();
await cp(join(pdfJsBuild, "pdf.min.mjs"), join(dist, "pdfjs", "pdf.min.mjs"));
await writeFile(join(dist, "pdfjs", "pdf.worker.min.mjs"), withoutLiberationSans(
  await readFile(join(pdfJsBuild, "pdf.worker.min.mjs"), "utf8")));
await cp(join(pdfJs, "LICENSE"), join(dist, "pdfjs", "LICENSE"));
await cp(join(root, "licenses"), join(dist, "pdfjs"), { recursive: true });
for (const folder of ["cmaps", "iccs"]) {
  await cp(join(pdfJs, folder), join(dist, "pdfjs", folder), { recursive: true });
}
for (const file of ["FoxitSymbol.pfb", "FoxitDingbats.pfb", "LICENSE_FOXIT"]) {
  await cp(join(pdfJs, "standard_fonts", file), join(dist, "pdfjs", "standard_fonts", file));
}
for (const file of await readdir(join(pdfJs, "wasm"))) {
  if (!file.toLowerCase().includes("quickjs")) {
    await cp(join(pdfJs, "wasm", file), join(dist, "pdfjs", "wasm", file));
  }
}

await rm(webAssets, { recursive: true, force: true });
await cp(dist, webAssets, { recursive: true });

/**
 * pdf.js's package doesn't say what its scripts bundle from other projects, so this reads the paths webpack leaves in
 * the scripts that aren't minified. It fails on a project whose license the notices don't have.
 */
async function checkBundled() {
  const covered = ["brotli", "core-js", "jbig2", "openjpeg", "qcms"];
  for (const file of ["pdf.mjs", "pdf.worker.mjs"]) {
    const source = await readFile(join(pdfJsBuild, file), "utf8");
    const bundled = new Set(Array.from(
      source.matchAll(/\.\/(?:node_modules|external)\/((?:@[^/\s]+\/)?[^/\s]+)\//g), ([, name]) => name));
    if (bundled.size === 0) {
      throw new Error(`pdf.js's ${file} no longer names what it bundles, so the notices can't be checked.`);
    }
    const missing = [...bundled].filter((name) => !covered.includes(name));
    if (missing.length > 0) {
      throw new Error(`pdf.js's ${file} bundles ${missing.join(", ")}, whose license the notices don't have.`);
    }
  }
}

/**
 * For text in Helvetica or Arial on a device with neither, pdf.js's worker names its own Liberation Sans files. Those
 * are under the GPL, so they don't ship, and without their names the browser uses its own sans-serif font instead of
 * asking for them.
 */
function withoutLiberationSans(worker) {
  const path = /,path:"LiberationSans-\w+\.ttf"/g;
  const found = worker.match(path)?.length ?? 0;
  if (found !== 4) {
    throw new Error(`pdf.js's worker names ${found} Liberation Sans files where the build takes out 4.`);
  }
  return "/* Changed by Trailblazor.PdfViewer: the paths of the Liberation Sans fonts, which it doesn't ship, are taken " +
    `out. */\n${worker.replace(path, "")}`;
}

/**
 * Each part of pdf.js the package ships: the shipped files it covers, as paths under pdfjs/ or folder prefixes, and its
 * license files. Every shipped file has to belong to exactly one part, so the notices list what ships and no more.
 */
const parts = [
  {
    name: "pdf.js",
    description: "Mozilla's PDF library: its display layer and its worker, in the build for older browsers. They " +
      "include core-js, and the worker Google's Brotli decoder.",
    source: "https://github.com/mozilla/pdf.js",
    files: ["pdf.min.mjs", "pdf.worker.min.mjs", "LICENSE", "LICENSE_CORE_JS", "LICENSE_BROTLI"],
    licenses: ["LICENSE", "LICENSE_CORE_JS", "LICENSE_BROTLI"],
  },
  {
    name: "JBIG2 decoder",
    description: "PDFium's JBIG2 decoder, compiled to WebAssembly by pdf.js, with a JavaScript fallback.",
    source: "https://pdfium.googlesource.com/pdfium",
    files: ["wasm/jbig2.wasm", "wasm/jbig2_nowasm_fallback.js", "wasm/LICENSE_JBIG2", "wasm/LICENSE_PDFJS_JBIG2"],
    licenses: ["wasm/LICENSE_JBIG2", "wasm/LICENSE_PDFJS_JBIG2"],
  },
  {
    name: "OpenJPEG",
    description: "The OpenJPEG JPEG 2000 decoder, compiled to WebAssembly by pdf.js, with a JavaScript fallback.",
    source: "https://github.com/uclouvain/openjpeg",
    files: ["wasm/openjpeg.wasm", "wasm/openjpeg_nowasm_fallback.js", "wasm/LICENSE_OPENJPEG",
      "wasm/LICENSE_PDFJS_OPENJPEG"],
    licenses: ["wasm/LICENSE_OPENJPEG", "wasm/LICENSE_PDFJS_OPENJPEG"],
  },
  {
    name: "qcms",
    description: "Mozilla's color management library, compiled to WebAssembly by pdf.js.",
    source: "https://github.com/FirefoxGraphics/qcms",
    files: ["wasm/qcms_bg.wasm", "wasm/LICENSE_QCMS", "wasm/LICENSE_PDFJS_QCMS"],
    licenses: ["wasm/LICENSE_QCMS", "wasm/LICENSE_PDFJS_QCMS"],
  },
  {
    name: "Adobe CMaps",
    description: "Adobe's character maps, which read text in CJK fonts that aren't embedded.",
    source: "https://github.com/adobe-type-tools/cmap-resources",
    files: ["cmaps/"],
    licenses: ["cmaps/LICENSE"],
  },
  {
    name: "ICC profile",
    description: "A compact CMYK color profile that pdf.js uses for documents without their own.",
    source: "https://github.com/saucecontrol/Compact-ICC-Profiles",
    files: ["iccs/"],
    licenses: ["iccs/LICENSE"],
  },
  {
    name: "Symbol fonts",
    description: "PDFium's stand-ins for the Symbol and ZapfDingbats fonts, for documents that don't embed them.",
    source: "https://pdfium.googlesource.com/pdfium",
    files: ["standard_fonts/FoxitSymbol.pfb", "standard_fonts/FoxitDingbats.pfb", "standard_fonts/LICENSE_FOXIT"],
    licenses: ["standard_fonts/LICENSE_FOXIT"],
  },
];

const copyleft = new RegExp("GNU (Lesser |Affero )?General Public License|Mozilla Public License|" +
  "European Union Public Licen[cs]e|\\b(A|L)?GPL\\b|\\bMPL\\b|EUPL|CDDL|\\bEPL\\b|CC-BY-SA", "i");

async function writeNotices() {
  const shipped = (await readdir(join(webAssets, "pdfjs"), { recursive: true, withFileTypes: true }))
    .filter((entry) => entry.isFile())
    .map((entry) => relative(join(webAssets, "pdfjs"), join(entry.parentPath, entry.name)).replaceAll("\\", "/"));
  for (const file of shipped) {
    const owners = parts.filter((part) =>
      part.files.some((path) => path.endsWith("/") ? file.startsWith(path) : file === path));
    if (owners.length !== 1) {
      throw new Error(`pdfjs/${file} belongs to ${owners.length} parts of the notices; it needs exactly one.`);
    }
  }
  for (const path of parts.flatMap((part) => part.files).filter((path) => !path.endsWith("/"))) {
    if (!shipped.includes(path)) {
      throw new Error(`The notices name pdfjs/${path}, which isn't shipped.`);
    }
  }
  for (const file of shipped.filter((path) => basename(path).startsWith("LICENSE"))) {
    if (copyleft.test(await readFile(join(webAssets, "pdfjs", file), "utf8"))) {
      throw new Error(`pdfjs/${file} looks like a copyleft license, which the package can't ship.`);
    }
  }
  let notices = "# Third-party notices\n\n" +
    `Trailblazor.PdfViewer is under the MIT license. It ships these parts of pdf.js ${pdfJsVersion} in\n` +
    "`wwwroot/pdfjs`, served at `_content/Trailblazor.PdfViewer/pdfjs/`. They are unmodified, except that\n" +
    "`pdf.worker.min.mjs` leaves out the paths of the Liberation Sans fonts, which the package doesn't ship.\n" +
    "Each is under the license whose text follows it. `src/pdf-viewer-core/scripts/build.mjs` writes this file\n" +
    "from the files it ships.\n";
  for (const part of parts) {
    const files = part.files.filter((path) => !part.licenses.includes(path)).map((path) => `\`${path}\``).join(", ");
    notices += `\n## ${part.name}\n\n${part.description} Source: ${part.source}\n\nFiles: ${files}\n`;
    for (const license of part.licenses) {
      const text = (await readFile(join(webAssets, "pdfjs", license), "utf8")).replaceAll("\r\n", "\n").trimEnd();
      notices += `\n\`${license}\`:\n\n\`\`\`text\n${text}\n\`\`\`\n`;
    }
  }
  await writeFile(join(project, "THIRD-PARTY-NOTICES.md"), notices);
}

await writeNotices();
