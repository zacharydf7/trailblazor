# Rich text corpus

HTML as a rich text editor receives it on paste, each sample paired with the canonical value it must read as
(`<name>.expected.html`). The .NET unit tests check `RichTextDocument.Parse` against every sample. The browser tests
paste every sample into the editor and check that its engine reads it as `RichTextDocument.Parse` does with the
editor's schema, so the two readers agree. A sample that also has a `<name>.layout.expected.html` is read a second
time with alignment and page breaks kept, in `RichTextLayoutTests` and the browser's `RichTextEditorLayoutTests`. A
sample that has a `<name>.direction.expected.html` is read once more with each paragraph's direction kept too, in
`RichTextDirectionTests` and the browser's `RichTextEditorDirectionTests`. A sample that has a
`<name>.language.expected.html` is read with tables and each paragraph's, list item's, cell's and run's language
kept, in `RichTextLanguageTests` and the browser's `RichTextEditorLanguageTests`.

| Sample | Source |
| --- | --- |
| `word-marks.html` | Copied from Word 16 on Windows: the six formats, a line break and accented text. |
| `word-lists.html` | Copied from Word 16 on Windows: a bulleted and a numbered list. |
| `web-page.html` | Copied from a web page in Chromium: a heading, styled bold, a link, a list, a table and a line break. |
| `word-structure.html` | Copied from Word 16 on Windows: two heading styles, a link and a nested numbered list. |
| `google-docs.html` | Hand-built from the HTML Google Docs puts on the clipboard. Replace it with a real copy. |
| `google-docs-structure.html` | Hand-built likewise: headings, a link, monospace text, nested and numbered lists, a rule. |
| `hostile.html` | Hand-built: scripts, event handlers, `javascript:` URLs and elements whose content never shows. |
| `loose.html` | Hand-built: markup a browser repairs, such as formatting left open across paragraphs and unclosed SVG. |
| `font-styles.html` | Hand-built: font shorthands and styles that are easy to misread, such as a shorthand resetting `font-family`, `var()` and oblique angles. |
| `images.html` | Hand-built: images in paragraphs, a list item, a quote, a link, bold text and preformatted text, with line breaks after them, alt text that has a line break or quotes, is empty or is missing, and sources that are relative, padded, missing, `http:` or `javascript:`. |
| `tables.html` | Hand-built: a caption, a header row, formats, links and line breaks in cells, paragraphs, lists, a rule, an image and a table inside cells, a spanning cell, an empty row, cells and rows left open, text between cells, a paragraph and a rule directly in a table with text before and after them, a heading after the cells, and a header cell outside the first row. |
| `code.html` | Hand-built: blocks of code with tabs and extra spaces, line breaks at their start and end, lines made by `<br>` and `<div>` elements inside, highlighted code from a web page, a link and bold text inside, a rule, an image and a mention inside, one in a list item, a quote and a cell, one around a table with text between its cells, an empty one, the old `<listing>` and `<xmp>`, and one left open. Its expected value is read with the default schema, so its code reads as paragraphs; `RichTextEditorCodeTests` reads it, and every other sample with a `<pre>`, with blocks of code kept. |
| `mentions.html` | Hand-built: mention spans with tags, extra space and line breaks inside, one inside another, one in a link, one with no id and a trigger its text doesn't start with, an id and text that need escaping, the attribute on an element that isn't a span, two for the same item side by side, one in bold in a list, one with spaces at its edges and an empty one. Its expected value is read with the default schema, so its mentions are plain text; `RichTextEditorMentionTests` reads it with mentions kept. |
| `word-layout.html` | Hand-built from the HTML Word puts on the clipboard: aligned paragraphs and a heading, `align` attributes, right-to-left text in spans that give its language, an aligned list item, and page breaks as a `<br>` with `page-break-before:always`, alone and inside a paragraph. |
| `google-docs-layout.html` | Hand-built from the HTML Google Docs puts on the clipboard: `text-align` on paragraphs, a heading and a list item, right-to-left text, and page breaks as an `<hr>` with `page-break-before:always`. Replace it with a real copy. |
| `layout-forms.html` | Hand-built: one of each form of alignment and page break the readers take or refuse, such as `data-tb-align` in capitals, `!important`, `-webkit-center`, `<center>`, `align` on a table and a cell, direction from a parent and from a style over `dir`, `break-after: PAGE`, page-break styles that leave a rule, and text and a block directly in a table, which take the direction and alignment around the table. |
| `languages.html` | Hand-built: one of each form of language the readers take or refuse, such as `lang` in capitals, `xml:lang` alone and beside `lang`, a language from a block around, from spans around all of a paragraph's letters and from spans around only some, an empty, malformed or padded tag, a private-use tag, `lang` on the body and on a list item, and text, a block and bold text directly in a table, which take the language around the table, with a twin for direction and alignment. Then a word in another language as Word writes it, runs inside format tags, some in the paragraph's language and some in another, a list with `lang` on the list, on one item and on a nested item, and a table with `lang` on it, on a cell and on a word in a cell. |
| `list-numbers.html` | Hand-built: numbered lists that start at a number the readers take or refuse, items with a `value`, nested lists, a heading or a rule between two items, with a nested list after it too, neighboring lists, and Word's list markers with a paragraph between them. |

The samples copied from Word keep everything Word wrote, except that the user folder in its file paths is renamed.
