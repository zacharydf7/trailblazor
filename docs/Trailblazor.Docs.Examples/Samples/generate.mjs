// Writes the sample PDFs the PDF viewer examples show: the trail guide, a copy of it protected with the password
// "ridge", an invoice with two files attached, a rental agreement and a trail map with layers. Run with:
// node docs/Trailblazor.Docs.Examples/Samples/generate.mjs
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
  const { objects, add, catalog, pageTree, regular, bold } = newDocument();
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
  return serialize(objects, catalog, encrypt);
}

/** An empty document's objects: its catalog and page tree, to fill in once the pages are known, and its two fonts. */
function newDocument() {
  const objects = [];
  const add = (body) => objects.push(body) && objects.length;
  add.set = (id, body) => {
    objects[id - 1] = body;
  };
  const catalog = add("");
  const pageTree = add("");
  const regular = add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
  const bold = add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
  return { objects, add, catalog, pageTree, regular, bold };
}

/** The PDF file that holds the objects, with `trailerEntries` added to its trailer. */
function serialize(objects, catalog, trailerEntries) {
  let pdf = "%PDF-1.7\n";
  const offsets = objects.map((body, index) => {
    const offset = Buffer.byteLength(pdf);
    pdf += `${index + 1} 0 obj\n${body}\nendobj\n`;
    return offset;
  });
  const xref = Buffer.byteLength(pdf);
  pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`
    + offsets.map((offset) => `${String(offset).padStart(10, "0")} 00000 n \n`).join("")
    + `trailer\n<< /Size ${objects.length + 1} /Root ${catalog} 0 R${trailerEntries} >>\nstartxref\n${xref}\n%%EOF\n`;
  return pdf;
}

// A one-page form's parts. Each `y` is a baseline measured down from the top of the page, as a region's is. A rule is
// a decorative line, so it's tagged as an artifact.
const text = (x, y, words, { tag = "P", size = 11, bold = false } = {}) => ({ x, y, words, tag, size, bold });
const heading = (x, y, words) => text(x, y, words, { tag: "H2", size: 13, bold: true });
const rule = (x, y, width) => ({ x, y, width });

const invoice = [
  text(72, 88, "Invoice", { tag: "H1", size: 24, bold: true }),
  text(72, 120, "Pine Hollow Outfitters", { size: 13, bold: true }),
  text(72, 138, "18 Mill Road, Pine Hollow"),
  text(360, 120, "Invoice number"), text(460, 120, "PH-2048"),
  text(360, 138, "Issued"), text(460, 138, "June 2, 2026"),
  text(360, 156, "Due"), text(460, 156, "July 2, 2026"),
  heading(72, 196, "Bill to"),
  text(72, 216, "Ridge Trail Association"),
  text(72, 268, "Item", { bold: true }), text(300, 268, "Quantity", { bold: true }),
  text(390, 268, "Price", { bold: true }), text(480, 268, "Amount", { bold: true }),
  rule(72, 276, 468),
  text(72, 296, "Cedar trail signs"), text(300, 296, "12"), text(390, 296, "$48.00"), text(480, 296, "$576.00"),
  text(72, 318, "Boot brushes"), text(300, 318, "4"), text(390, 318, "$35.50"), text(480, 318, "$142.00"),
  text(72, 340, "Rope, 60 meters"), text(300, 340, "3"), text(390, 340, "$72.00"), text(480, 340, "$216.00"),
  rule(72, 352, 468),
  text(390, 374, "Subtotal"), text(480, 374, "$934.00"),
  text(390, 396, "Tax, 8%"), text(480, 396, "$74.72"),
  text(390, 422, "Total due", { bold: true }), text(480, 422, "$1,008.72", { bold: true }),
  text(72, 470, "Please pay within 30 days, and give the invoice number with your payment."),
];

// The invoice's data, as an electronic invoice carries it, and a note, both attached to the document.
const invoiceFiles = [
  {
    name: "PH-2048.xml", description: "The invoice's data, for accounting software", type: "text/xml",
    content: `<?xml version="1.0" encoding="UTF-8"?>
<invoice number="PH-2048" issued="2026-06-02" due="2026-07-02" currency="USD">
  <seller>Pine Hollow Outfitters</seller>
  <buyer>Ridge Trail Association</buyer>
  <line item="Cedar trail signs" quantity="12" price="48.00" amount="576.00" />
  <line item="Boot brushes" quantity="4" price="35.50" amount="142.00" />
  <line item="Rope, 60 meters" quantity="3" price="72.00" amount="216.00" />
  <total subtotal="934.00" tax="74.72" due="1008.72" />
</invoice>
`,
  },
  {
    name: "delivery-note.txt", description: "What was delivered, and when", type: "text/plain",
    content: "Delivered June 1, 2026 to the trail association's shed: 12 signs, 4 boot brushes and 3 ropes.\n",
  },
];

const agreement = [
  text(72, 88, "Equipment rental agreement", { tag: "H1", size: 22, bold: true }),
  text(72, 120, "Between Pine Hollow Outfitters, the owner, and Ridge Trail Association, the renter."),
  heading(72, 160, "1. Equipment"),
  text(72, 180, "The owner rents the renter two chainsaws and one brush cutter, in working order."),
  heading(72, 214, "2. Rental period"),
  text(72, 234, "The rental runs from June 8 to June 19, 2026, with returns by 5 p.m. on the last day."),
  heading(72, 268, "3. Payment"),
  text(72, 288, "The renter pays $420.00 when the equipment is collected."),
  heading(72, 322, "4. Damage"),
  text(72, 342, "The renter pays for repairs beyond normal wear, up to the cost of replacing the equipment."),
  heading(72, 400, "Signatures"),
  text(72, 424, "For the owner", { bold: true }), text(324, 424, "For the renter", { bold: true }),
  rule(72, 474, 216), rule(324, 474, 216),
  text(72, 490, "Signature", { size: 9 }), text(324, 490, "Signature", { size: 9 }),
  rule(72, 534, 120), rule(324, 534, 120),
  text(72, 550, "Date", { size: 9 }), text(324, 550, "Date", { size: 9 }),
];

/** A tagged document with one page that holds the parts, and any files attached to it. */
function buildForm(title, parts, { date, files = [] } = {}) {
  const { objects, add, catalog, pageTree, regular, bold } = newDocument();
  const tags = [];
  const stream = parts.map((part) => {
    const y = 792 - part.y;
    if (part.words === undefined) {
      return `/Artifact BMC 0.75 w ${part.x} ${y} m ${part.x + part.width} ${y} l S EMC`;
    }
    tags.push(part.tag);
    return `/${part.tag} << /MCID ${tags.length - 1} >> BDC BT /${part.bold ? "F2" : "F1"} ${part.size} Tf `
      + `${part.x} ${y} Td (${escape(part.words)}) Tj ET EMC`;
  }).join("\n");
  const contents = add(`<< /Length ${Buffer.byteLength(stream, "latin1")} >>\nstream\n${stream}\nendstream`);
  const page = add(`<< /Type /Page /Parent ${pageTree} 0 R /MediaBox [0 0 612 792] /Contents ${contents} 0 R `
    + `/Resources << /Font << /F1 ${regular} 0 R /F2 ${bold} 0 R >> >> /StructParents 0 >>`);
  const structure = addStructure(add, [page], [tags]);
  const made = date === undefined ? "" : ` /Author (Pine Hollow Outfitters) /CreationDate (${date})`;
  const info = add(`<< /Title (${escape(title)})${made} >>`);
  const attached = files.map(({ name, description, type, content }) => {
    const file = add(`<< /Type /EmbeddedFile /Subtype /${type.replace("/", "#2F")} /Length ${content.length} >>\n`
      + `stream\n${content}\nendstream`);
    const spec = add(`<< /Type /Filespec /F (${name}) /UF (${name}) /Desc (${escape(description)}) `
      + `/EF << /F ${file} 0 R >> >>`);
    return `(${name}) ${spec} 0 R`;
  });
  const names = files.length === 0 ? "" : ` /Names << /EmbeddedFiles << /Names [${attached.join(" ")}] >> >>`;
  add.set(catalog, `<< /Type /Catalog /Pages ${pageTree} 0 R${structure}${names} >>`);
  add.set(pageTree, `<< /Type /Pages /Kids [${page} 0 R] /Count 1 >>`);
  return serialize(objects, catalog, ` /Info ${info} 0 R`);
}

/** The operators that stroke or fill a path through the points, in page units from the bottom left, as a smooth curve
 * when `curve` is true: each point after the first is then three pairs, its two control points and itself. */
const path = (points, { paint, curve = false }) => {
  const [first, ...rest] = points;
  return [`${first.join(" ")} m`, ...rest.map((point) => `${point.join(" ")} ${curve ? "c" : "l"}`), paint].join("\n");
};
const ellipse = (x, y, width, height) => {
  const [cx, cy] = [width * 0.55, height * 0.55];
  return path([[x - width, y], [x - width, y + cy, x - cx, y + height, x, y + height],
    [x + cx, y + height, x + width, y + cy, x + width, y], [x + width, y - cy, x + cx, y - height, x, y - height],
    [x - cx, y - height, x - width, y - cy, x - width, y]], { paint: "S", curve: true });
};
const tent = (x, y) => path([[x - 9, y - 7], [x, y + 9], [x + 9, y - 7]], { paint: "f" });

// The map's places, each with its name in the two languages the map has.
const places = [
  { x: 120, y: 110, names: ["Trailhead", "Inicio del sendero"] },
  { x: 312, y: 216, names: ["Halfway spring", "Manantial"] },
  { x: 560, y: 166, names: ["Mirror Lake", "Lago Espejo"] },
  { x: 566, y: 404, names: ["Lookout", "Mirador"] },
];
const dot = ({ x, y }) => `${x - 3} ${y - 3} 6 6 re f`;
// Below and after its dot, clear of the trail.
const placeNames = (language) => places.map(({ x, y, names }) => ({ x: x + 8, y: y - 13, words: names[language] }));

// What's drawn under every layer: the ground, the lake, the trail and its places.
const mapBase = [
  "0.95 0.94 0.88 rg 36 36 720 500 re f",
  "0.62 0.78 0.9 rg",
  path([[500, 150], [500, 110, 660, 90, 690, 140], [715, 190, 640, 215, 590, 205], [540, 200, 500, 190, 500, 150]],
    { paint: "f", curve: true }),
  "0.55 0.16 0.1 RG 2.5 w [9 5] 0 d",
  path([[120, 110], [180, 190, 240, 130, 312, 216], [370, 290, 430, 250, 470, 330], [490, 370, 530, 360, 566, 404]],
    { paint: "S", curve: true }),
  "[] 0 d 0.55 0.16 0.1 rg", ...places.map(dot),
  "0.4 g 0.4 G 1 w 36 36 720 500 re S",
].join("\n");

// The map's layers, in the order its list has them. Only one language's names show at a time.
const mapLayers = [
  { name: "Contours", drawing: `0.62 0.45 0.25 RG 0.8 w\n${[[150, 92], [112, 68], [76, 46], [40, 24]]
    .map(([width, height]) => ellipse(566, 404, width, height)).join("\n")}` },
  { name: "Campsites", drawing: `0.1 0.42 0.2 rg\n${[[230, 196], [424, 312], [470, 128]]
    .map(([x, y]) => tent(x, y)).join("\n")}` },
  { name: "English", heading: "Names", words: placeNames(0) },
  { name: "Español", heading: "Names", hidden: true, words: placeNames(1) },
  { name: "Closures", hidden: true, drawing: `0.8 0.1 0.1 RG 3 w\n${path([[640, 250], [700, 320], [690, 430]],
    { paint: "S" })}`, words: [{ x: 600, y: 452, words: "Fire road closed" }] },
];

/** A tagged map on one wide page, with its layers and headings in the list a viewer shows. */
function buildMap() {
  const { objects, add, catalog, pageTree, regular, bold } = newDocument();
  const tags = [];
  const show = (x, y, words, font, tag) => {
    tags.push(tag);
    return `/${tag} << /MCID ${tags.length - 1} >> BDC 0.15 g BT /${font} Tf ${x} ${y} Td (${escape(words)}) Tj ET EMC`;
  };
  const groups = mapLayers.map(({ name }) => add(`<< /Type /OCG /Name (${name}) >>`));
  const layers = mapLayers.map(({ drawing = "", words = [] }, index) => [`/OC /L${index} BDC`,
    `/Artifact BMC ${drawing} EMC`, ...words.map((each) => show(each.x, each.y, each.words, "F2 11", "P")), "EMC"]
    .join("\n"));
  const stream = [show(36, 560, "Ridge Trail map", "F2 20", "H1"), `/Artifact BMC ${mapBase} EMC`, ...layers]
    .join("\n");
  const contents = add(`<< /Length ${Buffer.byteLength(stream, "latin1")} >>\nstream\n${stream}\nendstream`);
  const properties = groups.map((id, index) => `/L${index} ${id} 0 R`).join(" ");
  const page = add(`<< /Type /Page /Parent ${pageTree} 0 R /MediaBox [0 0 792 612] /Contents ${contents} 0 R `
    + `/Resources << /Font << /F1 ${regular} 0 R /F2 ${bold} 0 R >> /Properties << ${properties} >> >> `
    + "/StructParents 0 >>");
  const structure = addStructure(add, [page], [tags]);
  const refs = (wanted) => groups.filter((_, index) => wanted(mapLayers[index])).map((id) => `${id} 0 R`).join(" ");
  const names = refs(({ heading }) => heading !== undefined);
  const order = `${refs(({ name }) => name === "Contours" || name === "Campsites")} [(Names) ${names}] `
    + refs(({ name }) => name === "Closures");
  const info = add("<< /Title (Ridge Trail map) >>");
  add.set(catalog, `<< /Type /Catalog /Pages ${pageTree} 0 R${structure} /OCProperties << /OCGs [${refs(() => true)}] `
    + `/D << /Order [${order}] /OFF [${refs(({ hidden }) => hidden)}] /RBGroups [[${names}]] >> >> >>`);
  add.set(pageTree, `<< /Type /Pages /Kids [${page} 0 R] /Count 1 >>`);
  return serialize(objects, catalog, ` /Info ${info} 0 R`);
}

await writeFile(join(outputDirectory, "trail-map.pdf"), buildMap(), "latin1");
await writeFile(join(outputDirectory, "invoice.pdf"),
  buildForm("Invoice PH-2048", invoice, { date: "D:20260602091500-06'00'", files: invoiceFiles }), "latin1");
await writeFile(join(outputDirectory, "rental-agreement.pdf"),
  buildForm("Equipment rental agreement", agreement), "latin1");
await writeFile(join(outputDirectory, "trail-guide.pdf"), buildGuide(), "latin1");
await writeFile(join(outputDirectory, "protected-trail-guide.pdf"),
  buildGuide(standardEncryption("ridge-owner", "ridge")), "latin1");
