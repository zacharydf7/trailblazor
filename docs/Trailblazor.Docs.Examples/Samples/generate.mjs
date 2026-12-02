// Writes the sample PDFs the PDF viewer examples show: the trail guide, and a copy of it protected with the password
// "ridge". Run with: node docs/Trailblazor.Docs.Examples/Samples/generate.mjs
import { writeFile } from "node:fs/promises";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { standardEncryption } from "../../../tests/PdfViewerFixtures/standard-encryption.mjs";

const outputDirectory = join(dirname(fileURLToPath(import.meta.url)), "..", "wwwroot");

const pages = [
  ["Ridge Trail Guide", [
    "The Ridge Trail climbs 600 meters in its first two kilometers, then follows the ridge to the lookout.",
    "Allow five hours for the round trip, and start early in summer, when the afternoons turn stormy.",
    "",
    "Before you go",
    "Bring two liters of water for each person. The spring at the halfway mark runs dry by August.",
    "Check the forecast the evening before. Lightning reaches the open ridge before it reaches the valley.",
    "Tell someone where you are going and when you expect to be back.",
    "",
    "In this guide",
    "Trail sections, page 2",
    "At the lookout, page 3",
  ]],
  ["Trail sections", [
    "Trailhead to the switchbacks: 1.2 km, steady climb through pine forest.",
    "Switchbacks to the saddle: 0.8 km, steep, loose rock after rain.",
    "Saddle to the lookout: 2.5 km, mostly level along the ridge, little shade.",
    "",
    "Water",
    "The halfway spring flows from May to July. Treat all water before drinking it.",
  ]],
  ["At the lookout", [
    "The lookout tower is open from 9 a.m. to 5 p.m. Its stairs close in high wind.",
    "On a clear day you can see three ranges to the west and the lake to the south.",
    "",
    "Coming down",
    "Return the way you came. The old fire road to the east is closed for repairs.",
    "Most falls happen on the way down, on the switchbacks, when people are tired.",
  ]],
];

// The first page's contents lines link to their pages: each is the line's index on that page and the page it goes to.
const contentsLinks = [{ line: 9, page: 2 }, { line: 10, page: 3 }];
// A sticky note beside the second page's Water heading, which has no appearance, so the viewer draws its icon.
const waterNote = { page: 2, line: 4, author: "Trail crew", text: "The spring was dry on our last visit, in July." };

function escape(text) {
  return text.replace(/[\\()]/g, (character) => `\\${character}`);
}

/**
 * A page's content stream and, when tagged, the tag of each part in the order of its marked content: the title is a
 * first-level heading, a line after a blank one a second-level heading, and other lines paragraphs. The page number
 * at the foot is an artifact, which isn't part of the structure.
 */
function content([title, lines], pageNumber, tagged) {
  const tags = [];
  const mark = (tag, text) => {
    if (!tagged) {
      return text;
    }
    tags.push(tag);
    return `/${tag} << /MCID ${tags.length - 1} >> BDC ${text} EMC`;
  };
  const titleText = mark("H1", `BT /F2 22 Tf 72 710 Td (${escape(title)}) Tj ET`);
  const body = lines.map((line, index) => {
    const heading = line !== "" && lines[index - 1] === "";
    const text = `BT /${heading ? "F2 14" : "F1 11"} Tf 72 ${660 - index * 22} Td (${escape(line)}) Tj ET`;
    return line === "" ? text : mark(heading ? "H2" : "P", text);
  });
  const footer = `BT /F1 9 Tf 72 48 Td (Page ${pageNumber} of ${pages.length}) Tj ET`;
  const stream = [titleText, ...body,
    tagged ? `/Artifact BMC ${footer} EMC` : footer].join("\n");
  return { stream, tags };
}

/**
 * Adds the structure tree of the tagged pages, each page's parts in a Document in page order, and returns the catalog's
 * entries for it. Each page's parent tree entry lists its parts in the order of their marked content.
 */
function addStructure(add, kids, pageTags) {
  const root = add("");
  const document = add("");
  const parts = pageTags.map((tags, index) => tags.map((tag, mcid) =>
    add(`<< /Type /StructElem /S /${tag} /P ${document} 0 R /Pg ${kids[index]} 0 R /K ${mcid} >>`)));
  const refs = (ids) => ids.map((id) => `${id} 0 R`).join(" ");
  add.set(document, `<< /Type /StructElem /S /Document /P ${root} 0 R /K [${refs(parts.flat())}] >>`);
  const nums = parts.map((ids, index) => `${index} [${refs(ids)}]`).join(" ");
  add.set(root, `<< /Type /StructTreeRoot /K ${document} 0 R /ParentTree << /Nums [${nums}] >> >>`);
  return ` /MarkInfo << /Marked true >> /StructTreeRoot ${root} 0 R /Lang (en-US)`;
}

// The guide's outline: each page's sections, by their titles and the page each is on.
const outlineEntries = [
  {
    title: "Ridge Trail Guide", page: 1,
    items: [{ title: "Before you go", page: 1 }, { title: "In this guide", page: 1 }],
  },
  { title: "Trail sections", page: 2, items: [{ title: "Water", page: 2 }] },
  { title: "At the lookout", page: 3, items: [{ title: "Coming down", page: 3 }] },
];

/** Adds the outline's objects, each entry linked to its parent and siblings, and returns the outline's own object. */
function addOutline(add, kids) {
  const root = add("");
  const place = (entries, parent) => {
    const ids = entries.map(() => add(""));
    entries.forEach(({ title, page, items = [] }, index) => {
      const children = place(items, ids[index]);
      const siblings = [index > 0 && `/Prev ${ids[index - 1]} 0 R`,
        index < ids.length - 1 && `/Next ${ids[index + 1]} 0 R`];
      const nested = children.length === 0 ? []
        : [`/First ${children[0]} 0 R`, `/Last ${children.at(-1)} 0 R`, `/Count ${children.length}`];
      const links = [...siblings, ...nested].filter(Boolean).join(" ");
      add.set(ids[index], `<< /Title (${escape(title)}) /Parent ${parent} 0 R ${links} `
        + `/Dest [${kids[page - 1]} 0 R /Fit] >>`);
    });
    return ids;
  };
  const top = place(outlineEntries, root);
  add.set(root, `<< /Type /Outlines /First ${top[0]} 0 R /Last ${top.at(-1)} 0 R /Count ${top.length} >>`);
  return root;
}

/**
 * The guide as a PDF, encrypted when given an `encryption` from standardEncryption. The plain guide is tagged, so
 * screen readers get its headings; the protected copy isn't, since its tags' strings would have to be encrypted.
 */
function buildGuide(encryption) {
  const objects = [];
  const add = (body) => objects.push(body) && objects.length;
  add.set = (id, body) => {
    objects[id - 1] = body;
  };
  const catalog = add("");
  const pageTree = add("");
  const regular = add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
  const bold = add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
  const tagged = encryption === undefined;
  const pageTags = [];
  const kids = pages.map((page, index) => {
    const { stream, tags } = content(page, index + 1, tagged);
    pageTags.push(tags);
    // A stream is encrypted with a key made from its own object number.
    const data = encryption === undefined ? stream : encryption.encrypt(objects.length + 1, stream);
    const contents = add(`<< /Length ${Buffer.byteLength(data, "latin1")} >>\nstream\n${data}\nendstream`);
    return add(`<< /Type /Page /Parent ${pageTree} 0 R /MediaBox [0 0 612 792] /Contents ${contents} 0 R `
      + `/Resources << /Font << /F1 ${regular} 0 R /F2 ${bold} 0 R >> >>`
      + `${tagged ? ` /StructParents ${index}` : ""} >>`);
  });
  // Links hold no strings, so the protected copy needn't encrypt them.
  const links = contentsLinks.map(({ line, page }) => {
    const baseline = 660 - line * 22;
    return add(`<< /Type /Annot /Subtype /Link /Rect [72 ${baseline - 4} 212 ${baseline + 12}] /Border [0 0 0] `
      + `/Dest [${kids[page - 1]} 0 R /Fit] >>`);
  });
  const annots = links.map((id) => `${id} 0 R`).join(" ");
  objects[kids[0] - 1] = objects[kids[0] - 1].replace(/ >>$/, ` /Annots [${annots}] >>`);
  // The note's text and the outline's titles are strings, which the protected copy would have to encrypt, so only the
  // plain guide has them.
  if (encryption === undefined) {
    const top = 660 - waterNote.line * 22 + 16;
    const note = add(`<< /Type /Annot /Subtype /Text /Rect [130 ${top - 18} 148 ${top}] /F 4 `
      + `/T (${escape(waterNote.author)}) /Contents (${escape(waterNote.text)}) >>`);
    const notePage = kids[waterNote.page - 1];
    objects[notePage - 1] = objects[notePage - 1].replace(/ >>$/, ` /Annots [${note} 0 R] >>`);
  }
  const outline = encryption === undefined ? ` /Outlines ${addOutline(add, kids)} 0 R` : "";
  const structure = tagged ? addStructure(add, kids, pageTags) : "";
  objects[catalog - 1] = `<< /Type /Catalog /Pages ${pageTree} 0 R${outline}${structure} >>`;
  objects[pageTree - 1] = `<< /Type /Pages /Kids [${kids.map((id) => `${id} 0 R`).join(" ")}] /Count ${kids.length} >>`;
  const encrypt = encryption === undefined ? ""
    : ` /Encrypt ${add(encryption.dictionary)} 0 R /ID [${encryption.id} ${encryption.id}]`;

  let pdf = "%PDF-1.7\n";
  const offsets = objects.map((body, index) => {
    const offset = Buffer.byteLength(pdf);
    pdf += `${index + 1} 0 obj\n${body}\nendobj\n`;
    return offset;
  });
  const xref = Buffer.byteLength(pdf);
  pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`
    + offsets.map((offset) => `${String(offset).padStart(10, "0")} 00000 n \n`).join("")
    + `trailer\n<< /Size ${objects.length + 1} /Root ${catalog} 0 R${encrypt} >>\nstartxref\n${xref}\n%%EOF\n`;
  return pdf;
}

await writeFile(join(outputDirectory, "trail-guide.pdf"), buildGuide(), "latin1");
await writeFile(join(outputDirectory, "protected-trail-guide.pdf"),
  buildGuide(standardEncryption("ridge-owner", "ridge")), "latin1");
