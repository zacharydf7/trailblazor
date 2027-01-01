// Generates the PDF fixtures and a manifest of where their ink is, so tests can compare rendering to known geometry.
// Every page has red ink at a location known by construction. Run with: npm run fixtures (in src/pdf-viewer-core).
import { writeFile } from "node:fs/promises";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { standardEncryption } from "./standard-encryption.mjs";

const outputDirectory = dirname(fileURLToPath(import.meta.url));

/** Ink position in page space: origin at the crop box's top-left corner, y down, unrotated. */
const ink = { x: 100, y: 150, width: 200, height: 100 };

function page(media, options = {}) {
  return { media, ink, ...options };
}

const letter = [0, 0, 612, 792];

// A fixture is its pages, or an object with pages and options for the whole document.
const fixtures = {
  letter: [page(letter), page(letter, { ink: { x: 50, y: 400, width: 120, height: 300 } }), page(letter)],
  a4: [page([0, 0, 595, 842])],
  "crop-offset": [page(letter, { crop: [50, 100, 562, 692] })],
  "negative-origin": [page([-100, -200, 512, 592])],
  "rotate-90": [page(letter, { rotate: 90 })],
  "rotate-180": [page(letter, { rotate: 180 })],
  "rotate-270": [page(letter, { rotate: 270 })],
  "crop-offset-rotate-90": [page(letter, { crop: [50, 100, 562, 692], rotate: 90 })],
  "mixed-sizes": [page(letter), page([0, 0, 792, 612]), page([0, 0, 400, 500], { rotate: 90 })],
  "user-unit": [page([0, 0, 400, 500], { userUnit: 2 })],
  // A green form field and a blue square annotation, both with appearance streams.
  annotations: [page(letter, { annotated: true })],
  // The first page's links, top to bottom: a web page, the second page, the first page by a named destination, then
  // four that go nowhere (a page past the end, a missing name, a script and a font), the last page by a named action,
  // and the page before the first, which isn't there. pdf.js draws no ink for a link.
  links: { links: true, pages: [page(letter), page(letter)] },
  // Notes, top to bottom: a yellow sticky note by Ranger Ana; one with no appearance or author and two lines of text,
  // whose icon the viewer draws; a highlight over two lines, with a comment; and a blue square low on the page, with a
  // comment.
  // A sticky note with no text and a popup aren't notes, and a link to the page comes before them all.
  notes: { notes: true, pages: [page(letter)] },
  // An outline: Chapter 1 (page 1) with Section 1.1 (page 2), Chapter 2 (page 3), and Trail map, a web address.
  outline: { outline: true, pages: [page(letter), page(letter), page(letter)] },
  // An outline of 900 entries, which as JSON is larger than a Blazor Server hub's message size limit.
  "long-outline": { outline: 900, pages: [page(letter)] },
  // A document with every property the viewer shows, made in a zone two hours ahead of UTC and changed at a time given
  // without one, and two attached files: a text file whose name and description aren't ASCII, and one without a
  // description whose name has a folder in front of it.
  details: { details: true, pages: [page(letter)] },
  // Two pages of blocks, each in a layer of its own, with its place and color in `layerBlocks`: "Ink", the red ink;
  // "English" and "Spanish", in the same place, in a group named "Names" whose layers exclude each other, with Spanish
  // hidden at first; "Screen notes", which the document leaves out of print; and "Draft", which the document's own list
  // of layers leaves out. To the right of the names, the first page has a link to the second page, in the English
  // layer; a note, in the Spanish one; and a link to a web address, in no layer.
  layers: { layers: true, pages: [page(letter, { layered: true }), page(letter, { layered: true })] },
  // A document that says it reads from right to left.
  "right-to-left": { rightToLeft: true, pages: [page(letter), page(letter), page(letter)] },
  // Long enough for pdf.js to use range requests, and with filler so that loading one page fetches little of it.
  "range-large": Array.from({ length: 40 }, () => page(letter, { filler: 12_000 })),
  // Long enough that the continuous layout can mount only a few of its pages, and a canvas budget has to give some up.
  "thousand-pages": Array.from({ length: 1000 }, () => page(letter)),
  // The second page has thousands of separate text runs, which is what makes a text layer expensive.
  "dense-text": [page(letter), page(letter, { denseText: true })],
  // Red text in a font whose glyphs the document draws itself. Each glyph is three quarters of an em wide and tall, so
  // the four glyphs' ink is known by construction.
  "type3-font": {
    font: "type3",
    pages: [page(letter, { ink: { x: 100, y: 150, width: 150, height: 30 }, text: "ABBA" })],
  },
  // Red text in a TrueType font embedded in the document, whose glyphs are the Type 3 font's shapes, so their ink is
  // known by construction. pdf.js draws the blended second page and the masked third, whose soft mask hides all but
  // the first two glyphs, on canvases of its own. The last page's text is in Courier, which isn't embedded, so that
  // font is loaded only once the page is drawn.
  "embedded-font": {
    font: "embedded",
    pages: [
      page(letter, { ink: { x: 100, y: 150, width: 150, height: 30 }, text: "ABBA" }),
      page(letter, { ink: { x: 100, y: 150, width: 150, height: 30 }, text: "ABBA", graphicsState: "Multiply" }),
      page(letter, { ink: { x: 100, y: 150, width: 70, height: 30 }, text: "ABBA", graphicsState: "FirstHalf" }),
      page(letter, { fontName: "F2" }),
    ],
  },
  // Pages to recolor, the second turned a quarter. Below the red ink, each has inline images 100 units wide and 60 high,
  // at 100 and 300 across and 400 down: a blue "photo", and a "scan", white with a black band down its left quarter.
  // At 500 down is the scan again, all but the 40 units at its right end off the page's left edge. Ahead of them all, at
  // 600 down, comes the photo in a clipped, half-opaque transparency group, which pdf.js lists among the images it drew
  // on some canvases and not on others.
  images: [page(letter, { images: true }), page(letter, { images: true, rotate: 90 })],
  // A tagged page: the heading "Trail guide"; a paragraph; a list of two items; a table with a header row, two rows
  // that one cell, Ridge, heads across both, and a row of one cell across both columns; the figure "Trail map", which
  // is the page's red ink; and the formula "x squared plus one", which is text. Each tagged part is its own marked
  // content.
  tagged: [page(letter, { tagged: true })],
  // Twelve tagged pages, each with the heading "Section N" and the paragraph "Page N of the guide.", so a test can
  // tell which pages' structure is in the accessibility tree.
  "tagged-pages": Array.from({ length: 12 }, () => page(letter, { section: true })),
  // Japanese text in a font that isn't embedded, so reading it takes pdf.js's CMap files. The glyphs come from whatever
  // font the browser falls back to, so only the text layer is predictable.
  "cjk-cmap": { font: "cjk", pages: [page(letter)] },
  // Pages labeled i, ii and iii.
  "page-labels": { pageLabels: "/r", pages: [page(letter), page(letter), page(letter)] },
  // A line of text in each of the fourteen standard fonts, none embedded. The viewer ships Symbol and
  // ZapfDingbats, and the fonts on the user's device stand in for the others.
  "standard-fonts": { font: "standard14", pages: [page(letter)] },
  // Lines of Courier, 20 units high, whose characters are each 12 units wide, so a word's ink can be located from its
  // place in the line. Each line is [x, baseline, text], measured from the page's top-left corner. "gamma" is on
  // the first page twice and on the last page once.
  search: {
    font: "courier",
    pages: [
      page(letter, { lines: [[72, 100, "alpha beta gamma"], [72, 140, "Gamma rays"]] }),
      page(letter, { lines: [[72, 100, "nothing here"]] }),
      ...Array.from({ length: 3 }, () => page(letter, { lines: [[72, 100, "filler page"]] })),
      page(letter, { lines: [[72, 700, "the last gamma"]] }),
    ],
  },
  // Opens without a password, but its streams still have to be decrypted.
  "encrypted-owner": { ownerPassword: "owner", userPassword: "", pages: [page(letter)] },
  "encrypted-user": { ownerPassword: "owner", userPassword: "user", pages: [page(letter)] },
};

/** The layers fixture's blocks, each at a place from the page's top-left corner. */
const layerBlocks = [
  { layer: "Ink", color: "1 0 0", ...ink },
  { layer: "English", color: "0 0 1", x: 100, y: 300, width: 200, height: 60 },
  { layer: "Spanish", color: "0 1 0", x: 100, y: 300, width: 200, height: 60 },
  { layer: "Screen notes", color: "1 1 0", x: 100, y: 400, width: 200, height: 60 },
  { layer: "Draft", color: "1 0 1", x: 100, y: 500, width: 200, height: 60 },
];

/** Each font's object, and the string operand its sample text uses. */
/** The fourteen standard fonts, and the text each one shows: its own name, or three of its glyphs. */
const standardFonts = [
  ["Helvetica", "(Helvetica)"], ["Helvetica-Bold", "(Helvetica-Bold)"], ["Helvetica-Oblique", "(Helvetica-Oblique)"],
  ["Helvetica-BoldOblique", "(Helvetica-BoldOblique)"], ["Times-Roman", "(Times-Roman)"],
  ["Times-Bold", "(Times-Bold)"], ["Times-Italic", "(Times-Italic)"], ["Times-BoldItalic", "(Times-BoldItalic)"],
  ["Courier", "(Courier)"],
  ["Courier-Bold", "(Courier-Bold)"], ["Courier-Oblique", "(Courier-Oblique)"],
  ["Courier-BoldOblique", "(Courier-BoldOblique)"], ["Symbol", "(abg)"], ["ZapfDingbats", "(345)"],
];

const fonts = {
  standard: {
    text: (pageNumber) => `(Page ${pageNumber} sample text)`,
    object: () => "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
  },
  type3: {
    object(add) {
      const square = add.stream("", "1000 0 0 0 750 750 d1 0 0 750 750 re f");
      const triangle = add.stream("", "1000 0 0 0 750 750 d1 0 0 m 750 0 l 375 750 l f");
      return "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 750 750] /FontMatrix [0.001 0 0 0.001 0 0] " +
        `/CharProcs << /A ${square} 0 R /B ${triangle} 0 R >> ` +
        "/Encoding << /Type /Encoding /Differences [65 /A /B] >> " +
        "/FirstChar 65 /LastChar 66 /Widths [1000 1000] /Resources << >> >>";
    },
  },
  // Its object is the page's whole font dictionary, naming the fonts F1 to F14, and each font after the first adds a
  // line below the first, 28 units apart.
  standard14: {
    text: () => standardFonts[0][1],
    resources: true,
    object: (add) => `<< ${standardFonts.map(([name], index) =>
      `/F${index + 1} ${add(`<< /Type /Font /Subtype /Type1 /BaseFont /${name} >>`)} 0 R`).join(" ")} >>`,
    moreLines: (x, baseline) => standardFonts.slice(1).map(([, text], index) =>
      `\nBT /F${index + 2} 18 Tf ${x} ${baseline - 28 * (index + 1)} Td ${text} Tj ET`).join(""),
  },
  courier: {
    object: () => "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>",
  },
  // Its object is the page's font dictionary: F1 is the embedded TrueType font, and F2 is Courier.
  embedded: {
    text: () => "(ABBA)",
    resources: true,
    object(add) {
      const data = trueTypeFont();
      const file = add.stream(`/Length1 ${data.length}`, data.toString("latin1"));
      const descriptor = add("<< /Type /FontDescriptor /FontName /Trailmark /Flags 32 /FontBBox [0 0 750 750] " +
        `/ItalicAngle 0 /Ascent 750 /Descent 0 /CapHeight 750 /StemV 80 /FontFile2 ${file} 0 R >>`);
      const trailmark = add("<< /Type /Font /Subtype /TrueType /BaseFont /Trailmark /FirstChar 65 /LastChar 66 " +
        `/Widths [1000 1000] /Encoding /WinAnsiEncoding /FontDescriptor ${descriptor} 0 R >>`);
      const courier = add("<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>");
      return `<< /F1 ${trailmark} 0 R /F2 ${courier} 0 R >>`;
    },
  },
  cjk: {
    // "Nihongo", the word for the Japanese language, as UTF-16 code units for the UniJIS-UTF16-H CMap.
    text: () => "<65E5672C8A9E>",
    object(add) {
      const descriptor = add("<< /Type /FontDescriptor /FontName /KozMinPr6N-Regular /Flags 4 " +
        "/FontBBox [0 -200 1000 900] /ItalicAngle 0 /Ascent 880 /Descent -120 /CapHeight 700 /StemV 80 >>");
      const descendant = add("<< /Type /Font /Subtype /CIDFontType0 /BaseFont /KozMinPr6N-Regular /DW 1000 " +
        `/CIDSystemInfo << /Registry (Adobe) /Ordering (Japan1) /Supplement 6 >> /FontDescriptor ${descriptor} 0 R >>`);
      return "<< /Type /Font /Subtype /Type0 /BaseFont /KozMinPr6N-Regular /Encoding /UniJIS-UTF16-H " +
        `/DescendantFonts [${descendant} 0 R] >>`;
    },
  },
};

function buildPdf({ pages, font = "standard", ownerPassword, userPassword, pageLabels, links, outline, notes,
  details, layers, rightToLeft }) {
  const objects = [];
  const encryption = ownerPassword === undefined ? undefined : standardEncryption(ownerPassword, userPassword);
  const add = (body) => objects.push(body) && objects.length;
  add.set = (id, body) => { objects[id - 1] = body; };
  // A stream is encrypted with a key made from its own object number.
  add.stream = (entries, content) => {
    const data = encryption === undefined ? content : encryption.encrypt(objects.length + 1, content);
    const dictionary = [entries, `/Length ${data.length}`].filter(Boolean).join(" ");
    return add(`<< ${dictionary} >>\nstream\n${data}\nendstream`);
  };
  const catalogId = add("");
  const pagesId = add("");
  const fontId = add("");
  // The graphics states that pages pick with `graphicsState`, if any page does.
  const graphicsStatesId = pages.some(({ graphicsState }) => graphicsState) ? add("") : undefined;
  // The images fixture's transparency group.
  const fadedId = pages.some(({ images }) => images) ? add.stream("/Type /XObject /Subtype /Form /BBox [100 132 200 192] "
    + "/Group << /S /Transparency /I true >>", inlineImage(100, 132, "2860a0")) : undefined;
  const layerIds = layers ? layerBlocks.map(({ layer }) => add(`<< /Type /OCG /Name (${layer})`
    + `${layer === "Screen notes" ? " /Usage << /Print << /PrintState /OFF >> >>" : ""} >>`)) : [];
  // Page dictionaries sit together, ahead of the content. pdf.js visits every page in the tree when opening a document,
  // so scattering them would make it fetch the whole file, however few pages are displayed.
  const firstPageId = objects.length + 1;
  const contentIds = pages.map((_, index) => firstPageId + pages.length + index);
  const firstAnnotationId = firstPageId + pages.length * 2;
  const annotationsOnPage = pages.some(({ annotated }) => annotated);
  const pageIds = pages.map((definition, index) => {
    const contentId = contentIds[index];
    const attributes = [
      `/MediaBox [${definition.media.join(" ")}]`,
      definition.crop && `/CropBox [${definition.crop.join(" ")}]`,
      definition.rotate && `/Rotate ${definition.rotate}`,
      definition.userUnit && `/UserUnit ${definition.userUnit}`,
      definition.annotated && `/Annots [${firstAnnotationId} 0 R ${firstAnnotationId + 2} 0 R]`,
      links && index === 0
        && `/Annots [${Array.from({ length: 9 }, (_, link) => `${firstAnnotationId + link} 0 R`).join(" ")}]`,
      layers && index === 0
        && `/Annots [${[0, 1, 2].map((offset) => `${firstAnnotationId + offset} 0 R`).join(" ")}]`,
      notes && `/Annots [${[0, 2, 3, 5, 6, 7, 9].map((offset) => `${firstAnnotationId + offset} 0 R`).join(" ")}]`,
      (definition.tagged || definition.section) && `/StructParents ${index}`,
    ].filter(Boolean);
    return add(`<< /Type /Page /Parent ${pagesId} 0 R ${attributes.join(" ")} ` +
      `/Resources << /Font ${fonts[font].resources ? `${fontId} 0 R` : `<< /F1 ${fontId} 0 R >>`} ` +
      `${graphicsStatesId ? `/ExtGState ${graphicsStatesId} 0 R ` : ""}` +
      `${layers ? `/Properties << ${layerIds.map((id, layer) => `/L${layer} ${id} 0 R`).join(" ")} >> ` : ""}` +
      `${fadedId ? `/ExtGState << /Half << /ca 0.5 >> >> /XObject << /Faded ${fadedId} 0 R >> ` : ""}>> ` +
      `/Contents ${contentId} 0 R >>`);
  });
  pages.forEach((definition, index) => add.stream("", pageContent(definition, index + 1, fonts[font])));
  if (annotationsOnPage) {
    addAnnotation(add, "/Subtype /Widget /FT /Tx /T (field)", [100, 500, 200, 550], "0 1 0 rg");
    addAnnotation(add, "/Subtype /Square", [300, 500, 400, 550], "0 0 1 rg");
  }
  if (links) {
    const targets = ["/A << /S /URI /URI (https://example.com/trails) >>", `/Dest [${pageIds[1]} 0 R /Fit]`,
      "/Dest (first)", "/Dest [99 /Fit]", "/Dest (nowhere)", "/A << /S /URI /URI (javascript:alert\\(1\\)) >>",
      `/Dest [${fontId} 0 R /Fit]`, "/A << /S /Named /N /LastPage >>", "/A << /S /Named /N /PrevPage >>"];
    targets.forEach((target, index) => add(`<< /Type /Annot /Subtype /Link /Rect [72 ${692 - index * 40} 272 `
      + `${712 - index * 40}] /Border [0 0 0] ${target} >>`));
  }
  if (notes) {
    // Each addAnnotation is two objects, the annotation and its appearance.
    addAnnotation(add, "/Subtype /Text /Contents (Bring water.) /T (Ranger Ana)", [400, 650, 420, 670], "1 0.85 0 rg");
    // Lines that end with a carriage return alone, as Acrobat writes them.
    add("<< /Type /Annot /Subtype /Text /Rect [400 600 422 622] /F 4 "
      + "/Contents (Trail closes at dusk.\\rGates lock at 8.) >>");
    addAnnotation(add, "/Subtype /Square /Contents (Washed out) /T (Ranger Ana)", [100, 100, 200, 150], "0 0 1 rg");
    add("<< /Type /Annot /Subtype /Text /Rect [400 550 422 572] /F 4 /Contents () >>");
    add(`<< /Type /Annot /Subtype /Popup /Rect [430 600 530 650] /Parent ${firstAnnotationId + 2} 0 R >>`);
    addAnnotation(add, "/Subtype /Highlight /Contents (Steep section.) "
      + "/QuadPoints [100 240 300 240 100 225 300 225 100 215 200 215 100 200 200 200]", [100, 200, 300, 240],
      "1 1 0 rg");
    add(`<< /Type /Annot /Subtype /Link /Rect [100 720 250 735] /Border [0 0 0] /Dest [${pageIds[0]} 0 R /Fit] >>`);
  }
  if (layers) {
    const [, english, spanish] = layerIds;
    add(`<< /Type /Annot /Subtype /Link /Rect [320 470 420 490] /Border [0 0 0] /OC ${english} 0 R `
      + `/Dest [${pageIds[1]} 0 R /Fit] >>`);
    add(`<< /Type /Annot /Subtype /Text /Rect [320 440 342 462] /F 4 /OC ${spanish} 0 R /Contents (Norte) >>`);
    add("<< /Type /Annot /Subtype /Link /Rect [440 470 540 490] /Border [0 0 0] "
      + "/A << /S /URI /URI (https://example.com/map) >> >>");
  }
  add.set(fontId, fonts[font].object(add));
  if (graphicsStatesId) {
    // A luminosity mask, white over x 100 to 170 and black elsewhere, which shows only that part of what's drawn.
    const mask = add.stream("/Type /XObject /Subtype /Form /BBox [0 0 612 792] " +
      "/Group << /S /Transparency /CS /DeviceRGB >>", "0 g 0 0 612 792 re f 1 g 100 0 70 792 re f");
    add.set(graphicsStatesId, "<< /Multiply << /BM /Multiply >> " +
      `/FirstHalf << /SMask << /S /Luminosity /G ${mask} 0 R >> >> >>`);
  }
  const structure = pages.some(({ tagged }) => tagged) ? addStructure(add, pageIds[0])
    : pages.some(({ section }) => section) ? addSections(add, pageIds) : "";
  const encryptId = encryption && add(encryption.dictionary);
  const acroForm = annotationsOnPage ? ` /AcroForm << /Fields [${firstAnnotationId} 0 R] >>` : "";
  let names = links ? ` /Names << /Dests << /Names [(first) [${pageIds[0]} 0 R /Fit]] >> >>` : "";
  let info = "";
  if (details) {
    info = ` /Info ${add("<< /Title (Trail guide) /Author (Ranger Ana) /Subject (Day hikes) /Keywords (trails, maps) "
      + "/Creator (Trail Writer 2) /Producer (Trail PDF 1.4) /CreationDate (D:20270105093000+02'00') "
      + "/ModDate (D:20270106) >>")} 0 R`;
    const notesFile = add.stream("/Type /EmbeddedFile", "Bring water.");
    const mapFile = add.stream("/Type /EmbeddedFile", "<map/>");
    const notesSpec = add(`<< /Type /Filespec /F (notes.txt) /UF ${utf16("señales.txt")} `
      + `/Desc ${utf16("Señales del camino")} /EF << /F ${notesFile} 0 R >> >>`);
    const mapSpec = add(`<< /Type /Filespec /F (maps/ridge.xml) /EF << /F ${mapFile} 0 R >> >>`);
    names = ` /Names << /EmbeddedFiles << /Names [(a) ${notesSpec} 0 R (b) ${mapSpec} 0 R] >> >>`;
  }
  let outlines = "";
  if (outline === true) {
    const [root, chapter1, section, chapter2, map] = [add(""), add(""), add(""), add(""), add("")];
    add.set(root, `<< /Type /Outlines /First ${chapter1} 0 R /Last ${map} 0 R /Count 4 >>`);
    add.set(chapter1, `<< /Title (Chapter 1) /Parent ${root} 0 R /Next ${chapter2} 0 R /First ${section} 0 R `
      + `/Last ${section} 0 R /Count 1 /Dest [${pageIds[0]} 0 R /Fit] >>`);
    add.set(section, `<< /Title (Section 1.1) /Parent ${chapter1} 0 R /Dest [${pageIds[1]} 0 R /Fit] >>`);
    add.set(chapter2, `<< /Title (Chapter 2) /Parent ${root} 0 R /Prev ${chapter1} 0 R /Next ${map} 0 R `
      + `/Dest [${pageIds[2]} 0 R /Fit] >>`);
    add.set(map, `<< /Title (Trail map) /Parent ${root} 0 R /Prev ${chapter2} 0 R `
      + `/A << /S /URI /URI (https://example.com/map) >> >>`);
    outlines = ` /Outlines ${root} 0 R`;
  } else if (outline) {
    const root = add("");
    const entries = Array.from({ length: outline }, () => add(""));
    entries.forEach((id, index) => add.set(id, `<< /Title (Trail ${index + 1}) /Parent ${root} 0 R `
      + `/Dest [${pageIds[0]} 0 R /Fit]${index > 0 ? ` /Prev ${entries[index - 1]} 0 R` : ""}`
      + `${index < outline - 1 ? ` /Next ${entries[index + 1]} 0 R` : ""} >>`));
    add.set(root, `<< /Type /Outlines /First ${entries[0]} 0 R /Last ${entries.at(-1)} 0 R /Count ${outline} >>`);
    outlines = ` /Outlines ${root} 0 R`;
  }
  const [inkLayer, english, spanish, screenNotes] = layerIds.map((id) => `${id} 0 R`);
  const optionalContent = layers ? ` /OCProperties << /OCGs [${layerIds.map((id) => `${id} 0 R`).join(" ")}] /D << `
    + `/Order [${inkLayer} [(Names) ${english} ${spanish}] ${screenNotes}] /OFF [${spanish}] `
    + `/RBGroups [[${english} ${spanish}]] >> >>` : "";
  const preferences = rightToLeft ? " /ViewerPreferences << /Direction /R2L >>" : "";
  // One numbering style for the whole document, starting at its first page.
  const labels = pageLabels ? ` /PageLabels << /Nums [0 << /S ${pageLabels} >>] >>` : "";
  objects[catalogId - 1] =
    `<< /Type /Catalog /Pages ${pagesId} 0 R${acroForm}${labels}${names}${outlines}${optionalContent}${preferences}`
    + `${structure} >>`;
  objects[pagesId - 1] = `<< /Type /Pages /Count ${pageIds.length} /Kids [${pageIds.map((id) => `${id} 0 R`).join(" ")}] >>`;

  let output = "%PDF-1.7\n";
  const offsets = objects.map((body, index) => {
    const offset = output.length;
    output += `${index + 1} 0 obj\n${body}\nendobj\n`;
    return offset;
  });
  const xrefOffset = output.length;
  const entries = offsets.map((offset) => `${String(offset).padStart(10, "0")} 00000 n \n`).join("");
  const encrypt = encryption ? ` /Encrypt ${encryptId} 0 R /ID [${encryption.id} ${encryption.id}]` : "";
  output += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n${entries}`;
  output += `trailer\n<< /Size ${objects.length + 1} /Root ${catalogId} 0 R${info}${encrypt} >>\n`;
  output += `startxref\n${xrefOffset}\n%%EOF\n`;
  return Buffer.from(output, "latin1");
}

/** Text as a PDF string in UTF-16, which any character can be written in. */
function utf16(text) {
  const units = Array.from({ length: text.length }, (_, index) => text.charCodeAt(index).toString(16).padStart(4, "0"));
  return `<FEFF${units.join("")}>`;
}

/**
 * Adds the tagged page's structure tree, whose parts hold the page's marked content by number, in taggedContent's
 * order, and returns the catalog's entries for it.
 */
function addStructure(add, pageId) {
  const ref = (id) => `${id} 0 R`;
  const [root, document, list, table, headerRow, row, nextRow, lastRow] =
    Array.from({ length: 8 }, () => add(""));
  const leaf = (role, mcid, parent, extra = "") =>
    add(`<< /Type /StructElem /S /${role} /P ${ref(parent)} /Pg ${ref(pageId)} /K ${mcid}${extra} >>`);
  const leaves = [leaf("H1", 0, document), leaf("P", 1, document), leaf("LI", 2, list), leaf("LI", 3, list),
    leaf("TH", 4, headerRow), leaf("TH", 5, headerRow),
    leaf("TH", 6, row, " /A << /O /Table /Scope /Row /RowSpan 2 >>"),
    leaf("TD", 7, row), leaf("Figure", 8, document, " /Alt (Trail map)"),
    leaf("Formula", 9, document, " /Alt (x squared plus one)"),
    leaf("TD", 10, lastRow, " /A << /O /Table /ColSpan 2 >>"), leaf("TD", 11, nextRow)];
  const group = (id, role, parent, kids) =>
    add.set(id, `<< /Type /StructElem /S /${role} /P ${ref(parent)} /K [${kids.map(ref).join(" ")}] >>`);
  group(document, "Document", root, [leaves[0], leaves[1], list, table, leaves[8], leaves[9]]);
  group(list, "L", document, leaves.slice(2, 4));
  group(table, "Table", document, [headerRow, row, nextRow, lastRow]);
  group(headerRow, "TR", table, leaves.slice(4, 6));
  group(row, "TR", table, leaves.slice(6, 8));
  group(nextRow, "TR", table, [leaves[11]]);
  group(lastRow, "TR", table, [leaves[10]]);
  const parentTree = `<< /Nums [0 [${leaves.map(ref).join(" ")}]] >>`;
  add.set(root, `<< /Type /StructTreeRoot /K ${ref(document)} /ParentTree ${parentTree} >>`);
  return ` /MarkInfo << /Marked true >> /StructTreeRoot ${ref(root)} /Lang (en-US)`;
}

/** Adds a structure tree of each page's heading and paragraph, in page order, and returns the catalog's entries. */
function addSections(add, pageIds) {
  const ref = (id) => `${id} 0 R`;
  const [root, document] = [add(""), add("")];
  const leaves = pageIds.map((pageId) => [["H1", 0], ["P", 1]].map(([role, mcid]) =>
    add(`<< /Type /StructElem /S /${role} /P ${ref(document)} /Pg ${ref(pageId)} /K ${mcid} >>`)));
  add.set(document, `<< /Type /StructElem /S /Document /P ${ref(root)} /K [${leaves.flat().map(ref).join(" ")}] >>`);
  const parentTree = `<< /Nums [${leaves.map((pair, index) => `${index} [${pair.map(ref).join(" ")}]`).join(" ")}] >>`;
  add.set(root, `<< /Type /StructTreeRoot /K ${ref(document)} /ParentTree ${parentTree} >>`);
  return ` /MarkInfo << /Marked true >> /StructTreeRoot ${ref(root)} /Lang (en-US)`;
}

/**
 * A page of the tagged-pages fixture: its red ink, as an artifact outside the structure, then its heading and its
 * paragraph, as marked content 0 and 1.
 */
function sectionContent(left, top, pageNumber, { x, y, width, height }) {
  return `/Artifact BMC 1 0 0 rg ${left + x} ${top - y - height} ${width} ${height} re f EMC\n0 0 0 rg `
    + `/H1 << /MCID 0 >> BDC BT /F1 24 Tf ${left + 72} ${top - 72} Td (Section ${pageNumber}) Tj ET EMC\n`
    + `/P << /MCID 1 >> BDC BT /F1 12 Tf ${left + 72} ${top - 108} Td (Page ${pageNumber} of the guide.) Tj ET EMC`;
}

/** The tagged page's content: each part as marked content numbered in the order addStructure gives the parts. */
function taggedContent(left, top, { x, y, width, height }) {
  const text = (role, mcid, size, textX, baseline, words) =>
    `/${role} << /MCID ${mcid} >> BDC BT /F1 ${size} Tf ${left + textX} ${top - baseline} Td (${words}) Tj ET EMC\n`;
  return text("H1", 0, 24, 72, 60, "Trail guide") + text("P", 1, 12, 72, 90, "Pack water and a map.")
    + text("LI", 2, 12, 90, 115, "Map") + text("LI", 3, 12, 90, 132, "Compass")
    + text("TH", 4, 12, 330, 60, "Trail") + text("TH", 5, 12, 430, 60, "Miles")
    + text("TH", 6, 12, 330, 80, "Ridge") + text("TD", 7, 12, 430, 80, "4")
    + `/Figure << /MCID 8 >> BDC 1 0 0 rg ${left + x} ${top - y - height} ${width} ${height} re f EMC\n0 0 0 rg `
    + text("Formula", 9, 12, 400, 200, "x2+1") + text("TD", 10, 12, 330, 120, "All trails")
    + text("TD", 11, 12, 430, 100, "6");
}

/** Adds an annotation and its appearance stream, a solid block of the given color, as two consecutive objects. */
function addAnnotation(add, subtype, [left, bottom, right, top], color) {
  const width = right - left;
  const height = top - bottom;
  const annotationId = add("");
  const appearanceId = add.stream(`/Type /XObject /Subtype /Form /BBox [0 0 ${width} ${height}]`,
    `${color} 0 0 ${width} ${height} re f`);
  return add.set(annotationId, `<< /Type /Annot ${subtype} /Rect [${left} ${bottom} ${right} ${top}] /F 4 ` +
    `/AP << /N ${appearanceId} 0 R >> >>`);
}

/** An image 100 units wide and 60 high, one row of the pixels given as hexadecimal colors. */
function inlineImage(left, bottom, pixels) {
  return `q 100 0 0 60 ${left} ${bottom} cm BI /W ${pixels.length / 6} /H 1 /CS /RGB /BPC 8 /F /AHx ID ${pixels}> EI Q\n`;
}

function pageContent(definition, pageNumber, font) {
  const [left, , , top] = definition.crop ?? definition.media;
  const { x, y, width, height } = definition.ink;
  const bottom = top - y - height;
  const fontName = definition.fontName ?? "F1";
  if (definition.tagged) {
    return taggedContent(left, top, definition.ink);
  }
  if (definition.section) {
    return sectionContent(left, top, pageNumber, definition.ink);
  }
  if (definition.layered) {
    return layerBlocks.map((block, layer) => `/OC /L${layer} BDC ${block.color} rg ${left + block.x} `
      + `${top - block.y - block.height} ${block.width} ${block.height} re f EMC`).join("\n");
  }
  if (definition.text !== undefined) {
    // The text is the page's ink: red, and sized so that glyphs three quarters of an em tall fill the ink's height.
    const state = definition.graphicsState ? `/${definition.graphicsState} gs ` : "";
    return `${state}1 0 0 rg BT /${fontName} ${height / 0.75} Tf ${left + x} ${bottom} Td (${definition.text}) Tj ET`;
  }
  if (definition.lines !== undefined) {
    return `1 0 0 rg ${left + x} ${bottom} ${width} ${height} re f\n0 0 0 rg` + definition.lines
      .map(([lineX, baseline, text]) => `\nBT /F1 20 Tf ${left + lineX} ${top - baseline} Td (${text}) Tj ET`).join("");
  }
  if (definition.images) {
    const scan = `000000${"ffffff".repeat(3)}`;
    return `1 0 0 rg ${left + x} ${bottom} ${width} ${height} re f\n`
      + "q 100 132 100 60 re W n /Half gs /Faded Do Q\n" + inlineImage(100, 332, "2860a0")
      + inlineImage(300, 332, scan) + inlineImage(-60, 232, scan);
  }
  const textBaseline = top - y - height - 40;
  const filler = definition.filler ? `% ${"x".repeat(definition.filler)}\n` : "";
  return `${filler}1 0 0 rg ${left + x} ${bottom} ${width} ${height} re f\n` +
    `0 0 0 rg BT /${fontName} 18 Tf ${left + x} ${textBaseline} Td ${font.text(pageNumber)} Tj ET` +
    (font.moreLines?.(left + x, textBaseline) ?? "") +
    (definition.denseText ? denseText(left, top) : "");
}
/**
 * A TrueType font whose A is a square and B a triangle, each three quarters of an em wide and tall on an advance of a
 * whole em, as the Type 3 font's are. It has only the tables pdf.js needs; pdf.js makes up the rest.
 */
function trueTypeFont() {
  const u16 = (...values) => {
    const buffer = Buffer.alloc(values.length * 2);
    values.forEach((value, index) => buffer.writeUInt16BE(value & 0xffff, index * 2));
    return buffer;
  };
  const u32 = (value) => {
    const buffer = Buffer.alloc(4);
    buffer.writeUInt32BE(value >>> 0);
    return buffer;
  };
  const deltas = (values) => values.map((value, index) => value - (values[index - 1] ?? 0));
  // One contour of on-curve points only, each coordinate a 16-bit step from the one before.
  const glyph = (points) => {
    const xs = points.map(([x]) => x);
    const ys = points.map(([, y]) => y);
    return Buffer.concat([u16(1, 0, 0, Math.max(...xs), Math.max(...ys), points.length - 1, 0),
      Buffer.alloc(points.length, 1), u16(...deltas(xs)), u16(...deltas(ys))]);
  };
  // Glyph 0 is the empty .notdef. Each glyph is padded to an even length, since the short loca format halves offsets.
  const square = glyph([[0, 0], [750, 0], [750, 750], [0, 750]]);
  const triangle = glyph([[0, 0], [750, 0], [375, 750]]);
  const glyphs = [Buffer.alloc(0), square, triangle]
    .map((data) => data.length % 2 === 0 ? data : Buffer.concat([data, Buffer.alloc(1)]));
  let end = 0;
  const tables = {
    // A format 4 subtable for Windows Unicode: one segment maps A and B to glyphs 1 and 2, and a last one closes it.
    cmap: Buffer.concat([u16(0, 1, 3, 1), u32(12), u16(4, 32, 0, 4, 4, 1, 0, 0x42, 0xffff, 0, 0x41, 0xffff, 1 - 0x41, 1,
      0, 0)]),
    glyf: Buffer.concat(glyphs),
    head: Buffer.concat([u32(0x10000), u32(0x10000), u32(0), u32(0x5f0f3cf5), u16(3, 1000), Buffer.alloc(16),
      u16(0, 0, 750, 750, 0, 8, 2, 0, 0)]),
    hhea: Buffer.concat([u32(0x10000), u16(750, 0, 0, 1000, 0, 0, 750, 1, 0, 0, 0, 0, 0, 0, 0, glyphs.length)]),
    hmtx: u16(...glyphs.flatMap(() => [1000, 0])),
    loca: u16(0, ...glyphs.map((data) => (end += data.length) / 2)),
    maxp: Buffer.concat([u32(0x10000), u16(glyphs.length, 4, 1, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0)]),
  };
  const tags = Object.keys(tables).sort();
  let position = 12 + tags.length * 16;
  const records = [];
  const bodies = [];
  for (const tag of tags) {
    const data = tables[tag];
    const padded = Buffer.concat([data, Buffer.alloc((4 - data.length % 4) % 4)]);
    let checksum = 0;
    for (let offset = 0; offset < padded.length; offset += 4) {
      checksum = (checksum + padded.readUInt32BE(offset)) >>> 0;
    }
    records.push(Buffer.from(tag, "latin1"), u32(checksum), u32(position), u32(data.length));
    bodies.push(padded);
    position += padded.length;
  }
  const searchRange = 16 * 2 ** Math.floor(Math.log2(tags.length));
  return Buffer.concat([u32(0x10000), u16(tags.length, searchRange, Math.log2(searchRange / 16),
    tags.length * 16 - searchRange), ...records, ...bodies]);
}

/** 3,000 short runs in the lower part of the page, far enough apart that pdf.js keeps each as its own text item. */
function denseText(left, top) {
  let content = "";
  for (let index = 0; index < 3_000; index++) {
    const x = left + 20 + (index % 30) * 19;
    const y = top - 330 - Math.floor(index / 30) * 4.5;
    content += `\nBT /F1 4 Tf ${x} ${y} Td (w${index}) Tj ET`;
  }
  return content;
}

const manifest = {};
for (const [name, fixture] of Object.entries(fixtures)) {
  const document = Array.isArray(fixture) ? { pages: fixture } : fixture;
  await writeFile(join(outputDirectory, `${name}.pdf`), buildPdf(document));
  manifest[name] = document.pages.map(({ ink: rect }) => rect);
}
await writeFile(join(outputDirectory, "manifest.json"), `${JSON.stringify(manifest, null, 2)}\n`);
