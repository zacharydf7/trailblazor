// Writes minified copies of every script and stylesheet in a folder to another: node minify.mjs <from> <to>
import { build } from "esbuild";
import { mkdir, readdir, readFile, rm, writeFile } from "node:fs/promises";
import { join } from "node:path";

const [from, to] = process.argv.slice(2);
const files = (await readdir(from)).filter((file) => /\.(js|css)$/.test(file));

// Each file stays a file of its own, since scripts keep state that a second, bundled copy wouldn't share. With no
// target, esbuild doesn't rewrite newer syntax for older browsers.
const minify = async (type, options) => {
  const { outputFiles, warnings } = await build({
    entryPoints: files.filter((file) => file.endsWith(type)).map((file) => join(from, file)),
    outdir: to,
    write: false,
    logLevel: "warning",
    ...options,
  });
  if (warnings.length > 0) {
    process.exit(1);
  }
  return outputFiles;
};
// A stylesheet keeps its values as written, since an app may read a token's text: full minifying makes 200ms .2s.
const copies = [...await minify(".js", { minify: true }), ...await minify(".css", { minifyWhitespace: true })];

await mkdir(to, { recursive: true });
for (const file of await readdir(to)) {
  if (!files.includes(file)) {
    await rm(join(to, file));
  }
}
// One build can run this several times, and ASP.NET Core sends a file whose time changed after it was listed in full.
for (const { path, contents } of copies) {
  const written = await readFile(path).catch(() => null);
  if (!written?.equals(contents)) {
    await writeFile(path, contents);
  }
}
