# Test contract

The viewer's DOM is part of its public API. These attributes aren't stripped from production builds, so what you test is
what ships. Wait on them instead of using timers, and use them from any test framework.

Everything sits inside `<tb-pdf-viewer>`, in the light DOM, so ordinary selectors reach it. The viewer is an ARIA region
named "PDF viewer" unless the application gives it `aria-label` or `aria-labelledby`, and each page is a group named for
its place in the document, such as "Page 2 of 12", so `getByRole("region", { name: "PDF viewer" })` and
`getByRole("group", { name: "Page 2 of 12" })` find them. The viewer's scrolling area, `.tb-pdf-viewport`, is a tab
stop, so keyboard users can scroll through the pages with the arrow keys.

These names, and every other word the viewer shows or announces, are English by default. The element's `labels`
property changes them at once, and `TbPdfViewer` sets it from its `Labels` and the app's text, so a test of a
translated app finds pages by their translated names.

## Layouts

The viewer lays pages out in one of two ways, which the `layout` option sets and `data-layout` reports:

- **Continuous**, the default. Every page has a `.tb-pdf-page` element, in one column the user scrolls through, but only
  the pages near the view are *mounted*: they hold the page's canvas, its text layer, its structure and its regions.
  The others are empty placeholders of the page's size, with `data-mounted="false"`. A page's size is known once it
  has been loaded; until then a placeholder takes the size of the page the viewer opened or switched layout on. The
  current page follows the scrolling: it stays current while all of it is in view, and otherwise the page that takes
  up most of the view becomes current. A viewer that's hidden, such as in an inactive tab, keeps its place in the
  document, and a page turned to meanwhile is just below the viewer's top padding once it's shown again.
- **Single page**. Only the current page has an element, and it's mounted unless it couldn't be loaded. The viewer
  turns pages only when asked to, with `goToPage` or `turnPage`. Once the current page has painted, the pages before and
  after it are fetched and painted off screen, as far as the canvas budget allows, so a turn to either shows at once.
  `data-pages-ahead` lists them.

In either layout, the `spread` option shows pages side by side, which `data-spread` reports: `pairs` puts pages 1 and 2
together, then 3 and 4, and `pairs-with-cover` shows page 1 alone, then 2 and 3. A `.tb-pdf-spread` element then holds
each pair, and a page with none beside it, unless the document is too short for a pair. The single-page layout has an
element for both pages of the pair shown. Of two pages equally in view, scrolling makes the first the current one, and
`goToPage` the one asked for. `turnPage(true)` goes to the next page and `turnPage(false)` to the one before, passing
over the page beside the current one while all of that page's width is in view, except at either end of the document.

Each change of the current page is announced in `.tb-pdf-announcer`, a polite ARIA live region, as "Page 3 of 12". A
page turned to is announced at once, and a page the user scrolls to only once scrolling has rested on it for a quarter
of a second, so dragging the scrollbar across many pages announces only the last.

In the continuous layout, pages out of view keep their canvases only while all the canvases fit the `canvasBudget`
option, a number of bytes counting four a pixel, and the farthest are unmounted first. Pages in view always get one, so
a few large pages at a high zoom can take more. A page holding focus, such as one with a focused region, stays mounted
however far it scrolls. One canvas never has more than about 33 million pixels, or 16.7 million on iPhone and iPad,
beyond which browsers draw a blank canvas. A page too big for that is painted less sharply, and a `.tb-pdf-detail`
canvas draws the part in view and a margin around it at the screen's pixel ratio. It's drawn as soon as the page is
painted, and again once scrolling has rested for 150 ms with the view outside it. It's removed when the zoom or rotation
changes. `data-canvas-bytes` counts it, and `data-busy` is present while it's being drawn.

## Static and prerendered pages

Until a Blazor page is interactive, `TbPdfViewer` renders no toolbar and leaves `<tb-pdf-viewer>` empty. For a relative
or http(s) URL source, it shows `a.tb-pdf-fallback[data-part="fallback"]`, "Open the PDF", which links to the
document. A file input, stream or other URL source, such as a `data:` URL, shows no link.

## Viewer: `tb-pdf-viewer`

| Attribute | Values |
|---|---|
| `data-document-state` | `idle`, `loading`, `ready`, `error` |
| `data-error-code` | Present only in the `error` state: `invalid-pdf`, `network`, `password-required`, `password-incorrect`, `unknown` |
| `data-page-count` | Number of pages, once the document is open |
| `data-current-page` | The current page, starting at 1. In the continuous layout it changes as the user scrolls |
| `data-layout` | `continuous` or `single-page` |
| `data-spread` | `none`, `pairs` or `pairs-with-cover` |
| `data-reading-direction` | `rtl` or `ltr`, from the open document's `Direction` viewer preference; absent when it has none. In an `rtl` document, the first page of a pair is on the right. When the attribute is absent, it's on the right if the page around the viewer is right to left |
| `data-canvas-bytes` | The bytes the pages' canvases hold, at four a pixel, including a canvas being painted and those painted ahead in the single-page layout |
| `data-pages-ahead` | In the single-page layout, the pages painted off screen ahead of a turn, in page order, such as `1 3`. Absent when there are none |
| `data-zoom` | The zoom being displayed or rendered, with 1 meaning 100%. Absent until a page has been sized. The element's `zoom` property gives the same number |
| `data-busy` | Present while a document is loading, a page turn is under way, a page is being fetched to mount, a mounted page is rendering, drawing its part in view sharper or extracting its text, or a search is reading the pages, and absent once the viewer is idle. Style `tb-pdf-viewer[data-busy]` to show a loading indicator |
| `data-page-colors` | `dark` while the pages show as light text on dark paper, otherwise `original`. When the pages follow the theme, it changes with the CSS `color-scheme` around the viewer. The element's `pageColors` property sets which colors the pages show in: `original`, `dark` or `theme`. A page being repainted keeps `data-page-state` at `rendering` until it shows the new colors |
| `data-full-screen` | `true` while the viewer fills the screen, otherwise `false`. The element that fills the screen is the whole component, toolbar included, so `TbPdfViewer` sets this, and a `tb-pdf-viewer` used without .NET doesn't have it |
| `data-tool` | `select`, `draw-rect`, `none`. Unless the `drawOverRegions` option is on, `draw-rect` treats regions as `select` does: a press on a region selects it and a drag moves it. Only a press elsewhere on the page draws. The keys on regions work whether the option is on or off. `draw-rect` shows no resize handles |
| `data-tool-kind` | The kind the draw tool gives its regions. Present only while the draw tool is chosen with a kind |
| `data-readonly` | `true` while the user is kept from selecting, drawing and editing regions, otherwise `false`. `data-tool` keeps showing the chosen tool meanwhile |
| `data-region-hit-area` | `fill`, or `border` when only an unselected region's edges catch the pointer |
| `data-wheel-zoom` | `true` while Ctrl+wheel and pinches zoom the pages, `false` while they're left to the browser |
| `data-selected-region` | ID of the selected region, or empty. With several selected, the one selected last |
| `data-last-change` | Sequence number of the latest region change |
| `data-search-state` | `pending` while a search is reading the pages, `ready` once it has counted its matches and shown the current one, and absent while there's no search |
| `data-search-index` | The current match's position among all of them, counting from 1, or `0` when there are none. Present only while `data-search-state` is `ready` |
| `data-search-total` | How many matches the whole document has or, when the connection failed during the search, how many were found before it stopped. Present only while `data-search-state` is `ready` |
| `data-search-changes` | How many `tb-pdf-search-change` events the viewer has raised, starting at `0` |

`focus()` on the element moves focus to its scrolling area, `.tb-pdf-viewport`, since the element itself takes no focus.

## Page: `.tb-pdf-page`

| Attribute | Values |
|---|---|
| `data-page-number` | The page number, starting at 1 |
| `data-mounted` | `true` while the page's canvas, text and regions are in the DOM, `false` for a placeholder. The single-page layout's page is mounted unless it couldn't be loaded |
| `data-page-state` | `pending` (no size to fit yet, usually because the viewer is hidden), `rendering`, `rendered`, `error`. On a placeholder, only `error`, for a page that couldn't be loaded |
| `data-text-state` | `pending`, `ready`, `error`. A page in `error` because part of the document wouldn't load can keep this at `pending`, and with it the viewer's `data-busy`, until that part loads, so wait for `data-page-state` to be `error` instead |
| `data-render-scale` | The zoom of the last finished render |
| `data-rotation` | Total clockwise rotation in degrees (`0`, `90`, `180` or `270`): the viewing rotation plus the page's own `/Rotate`, or the rotation `SetPageRotationAsync` gave the page in place of both |
| `data-page-width`, `data-page-height` | Size in the coordinates regions use: unrotated in `page` coordinates, as displayed in `display` coordinates |
| `data-region-count` | Number of regions on this page, leaving out decorative ones |

Apart from `data-page-number`, `data-mounted` and an `error` page state, these appear only while the page is mounted.

A page that couldn't be loaded, or painted for the first time, holds a `[data-part="page-failed"]` message in place of
its content, such as "Page 3 couldn't be shown.", with a `[data-part="retry"]` button that tries it again and moves focus
to the scrolling area. The message is announced when the current page fails, or when the user comes to a page that has
failed. If the page the document opens on can't load, the document fails instead. A page whose canvas can't be painted
again, such as after a zoom, keeps the old one and shows no message.

Text can take seconds to extract on some documents and doesn't hold up painting, so `data-page-state` can be `rendered`
while `data-text-state` is still `pending`. Zooming or rotating a finished page leaves `data-text-state` at `ready`.

A page counts as ready when `data-page-state` is `rendered` and `data-text-state` is `ready`. During a zoom the old
canvas stays visible, stretched, until the new one is ready. Only then does `data-render-scale` change, so check it if
your test depends on sharp pixels. At a zoom too big for one sharp canvas, the part in view is sharp once its
`.tb-pdf-detail` is drawn: `data-busy` stays present until then, except right after a scroll, before the 150 ms rest.

## Structure: `.tb-pdf-structure`

A tagged document's mounted pages each get a `.tb-pdf-structure` element by the time `data-text-state` is `ready`. It
holds an element for each part of the page's structure, with its role: `heading`, with `aria-level` for H1 to H6;
`paragraph`; `list` and `listitem`; `table`, `row`, `columnheader`, `rowheader` for a cell that heads its row, and
`cell`; `img`, named by a figure's or formula's alternate text; and others, such as `rowgroup` and `caption`. A cell or
header that spans more than one row or column has `aria-rowspan` or `aria-colspan`.

pdf.js wraps each marked-content sequence of a page's text, in any PDF, in a `span.markedContent` in the text layer.
A tagged sequence's span has an id that starts with `tb-pdf-run-` and a number no other page shares, and the part of
the structure it belongs to owns it with `aria-owns`. The spans of a figure or formula with alternate text have
`aria-hidden` instead, so only that text is read. A document without tags gets no structure. A page that isn't mounted
keeps only its group and its name, such as "Page 9 of 12", with no text or structure inside, and its structure is
built again when it mounts. Assert on the accessibility tree, such as Playwright's `GetByRole(AriaRole.Heading, new()
{ Level = 1 })`, or on these roles, not on where the elements sit in the DOM.

## Region: `[data-region-id]`

| Attribute | Values |
|---|---|
| `data-region-id` | The ID your application gave it, or a generated version 4 UUID for regions the user draws |
| `data-region-kind` | The application's own category, if it gave one |
| `data-region-shape` | `rect`, or `line` for a line from the rectangle's top-left corner to its bottom-right |
| `data-app-*` | One attribute per entry in the region's app data, such as `data-app-section="3"` |
| `hidden` | Present when the region is hidden, which leaves it neither visible nor reachable by pointer or keyboard |
| `data-decorative` | Present when the region is decorative |
| `class` | `tb-pdf-region`, followed by the region's own CSS classes |
| `data-page-rect` | `x,y,width,height` in the coordinates regions use |
| `data-locked`, `data-selectable` | `true` or `false`: the region's own `Locked` and `Selectable`. A region with `data-decorative` can't be selected or moved, whatever they say |
| `data-editable-when-read-only` | `true` if the user can still select and edit the region while the viewer is read-only, otherwise `false` |
| `data-focus-order` | The region's focus order, `0` unless the application gave one. Arrow keys move focus from lower to higher, in reading order where they tie |
| `aria-selected` | `true` or `false` |
| `tabindex` | `0` on the one region Tab reaches on the page, and `-1` on the others |

A region with guides holds a `[data-part="guide"]` element for each, in the order the app gave them, with `data-axis`
(`vertical` or `horizontal`, in the unrotated coordinates regions use) and `data-fraction`, such as `0.25`. Guides are
`aria-hidden` and take no pointer input, and a line region has none.

Regions also have `role="option"` and an accessible name, so `getByRole("option", { name: "..." })` works. A region
without a label is named "Region 3 on page 2" or similar, with a number no other region on its page has. Which region
gets which number depends on the order regions were shown, so use `data-region-id` for identity, as names can also be
localized or repeated.

A decorative region has no role and no accessible name. It has `aria-hidden="true"` and no number, so adding or
removing one doesn't rename the others, and the user can't focus, select or press it. A page whose regions are all decorative has no
`listbox`.

Regions appear only on mounted pages. A region whose `page` is `null` appears on the current page, at the same
coordinates, and is clipped where that page is smaller than its rectangle. If one of these regions has focus when the
user scrolls to another page, they all stay on the page they're on until focus leaves them, so scrolling doesn't take
focus away. To read any region in the document, mounted or not, call `getRegion(id)` or `getRegions()` on the
element; both include decorative regions. `data-region-count` gives the number on a mounted page, without
decorative ones. The regions these return are frozen, so change one
with `updateRegion`. `scrollRegionIntoView(id)` scrolls only as far as it takes to show a region, and first turns to
its page if that isn't mounted, or isn't the current one in the single-page layout.

To set up a test's regions in one step, call `setRegions(list)`, which makes the list the only regions, or
`applyRegions({ upsert, remove })`, which adds or replaces some and removes others. Either one raises at most one
`tb-pdf-regions-changed` event, listing only what actually differed, and none when nothing did.

The selected region's handles are `[data-handle="nw|n|ne|e|se|s|sw|w"]`, with `data-handle-for` set to its ID. Handles
are real elements, so a test can drag them with the real mouse. They appear only when exactly one region is selected.

`selectRegions(ids)` selects several regions, each with `aria-selected="true"`. `selectedRegionIds` on the element lists
them in the order selected.

`moveRegionBy(id, deltaX, deltaY)` moves a region as an arrow key with the move modifier does. The distance is in
page units as displayed, so positive x is right and positive y is down on screen at any rotation. The region stays on
its page, a locked or hidden region doesn't move, and the move is reported as the user's `nudge`. It resolves to the
region as it is afterward.

Setting `readOnly` on the element to `true` keeps the user from selecting, drawing and editing. Regions, the selection
and the chosen tool stay as they are, and methods such as `updateRegion` and `selectRegion` still work. A region with
`editableWhenReadOnly` set is the exception: the user can still select, move, resize and delete it, whichever tool is
chosen.

Set `keyboardScope` on the element to another element, such as one of the application's panels, and the keys that move
and resize regions also work while focus is there, acting on the selected region. They also work while nothing has
focus, and when something in that element has canceled the key's default action. Keys pressed in a field that uses arrow
keys itself, such as a text box, are left alone, and so is a key the application stops from propagating before it
reaches that element, or before it reaches the document for a key pressed while nothing has focus. Keys pressed in a
viewer belong to it, even inside another viewer's scope, and when several viewers could act on one key, one of them does
and the others don't. All the keys on regions work with both the select and draw tools. While a rectangle is being
drawn, from its first corner on, they leave the regions alone, though arrow keys still move focus. Escape on a region
with nothing selected is left to the application. When a key moves or resizes a region, `.tb-pdf-announcer`, a polite
ARIA live region, gives its new position or size, for example "Heading moved to 101, 100" or "Heading resized to 200 by
101". `announce(message)` puts the application's own message there, such as one for an undo. The region moves on the
page at once, but `data-page-rect` and the store change only when the run of keys ends, which reports the run as one
`tb-pdf-regions-changed` event. A run ends when the move modifier is released, a key other than an arrow or modifier key
is pressed, the pointer is pressed, the window loses focus, or the tool or read-only mode changes. An arrow key that
switches between moving and resizing, or that edits another region, ends the run and starts another.

## Search: `[data-match-index]`

`search(query, { caseSensitive, wholeWord })` on the element searches every page, mounted or not, and resolves to
`{ query, index, total, page }` once it has moved to the first match on or after the current page, or else the first
of all. `nextMatch()` and `previousMatch()` move on, wrapping around at either end, and resolve once the match is shown.
`goToMatch(index)` moves to the match at position `index`, counting from 1, or stays at the current one if there's no
match there. `getSearchMatches(start, count)` resolves to at most `count` matches, starting at position `start`, each as
`{ index, page, before, text, after }` with the text around it on one line, cut at whole words with "…". It waits for
a search that is still reading the pages. `clearSearch()` ends the search.

- **Announcements.** The viewer's polite live region announces each result, such as "4 of 17", or "No matches". When
  the match is on another page, this announcement replaces that page's "Page 6 of 12".
- **Matching.** Whitespace in the query matches any run of whitespace, so a phrase can match across a line break.
  Compatibility characters such as the ligature "ﬁ" match their plain letters, and a letter followed by a combining
  accent matches the accented letter. A word hyphenated across a line break doesn't match the word written whole.
- **Ending.** `clearSearch()`, an empty or blank query, and another document each end the search.
- **Replacing.** A search that a newer one replaces resolves with the newer one's result, and reports and announces
  nothing of its own.
- **State.** `searchResult` on the element gives the result while `data-search-state` is `ready`, and `null` otherwise.
  `data-search-changes` counts the `tb-pdf-search-change` events, so a test can wait for the next one.
- **Text.** A page's text is read only when a search first needs it, and kept until the document closes. A page whose
  text can't be read raises `tb-pdf-error` with code `page` and counts as having no matches; a later search tries it
  again. If it's the connection that fails, the search stops at that page with the matches it has, so the error comes
  once.

Each match is highlighted on mounted pages by `mark.tb-pdf-match` elements inside the text layer, with
`data-match-index` set to its position, counting from 1. A match that spans runs of text has one mark per run. The
current match's marks also have `data-current="true"`. Marks move with the text at any zoom or rotation, and a page
mounted later gets its marks once its text is ready. `--tb-pdf-match-color` and `--tb-pdf-match-outline` restyle them,
and `--tb-pdf-current-match-color` and `--tb-pdf-current-match-outline` restyle the current match's. Every match has an
outline, thicker on the current one, so none relies on color alone. In forced colors the outlines are `CanvasText`, and
`Highlight` on the current match.

## Link: `.tb-pdf-link`

A page's links are `a` elements in its `.tb-pdf-links` layer, positioned in percent of the page, and only a page with
links has the layer. A link to a web address has its `href`, `target="_blank"` and `data-link-url`. A link to another
page has `data-link-page` with the page's number, and choosing it turns to that page. A link that belongs to a hidden
layer of the document is `hidden`. Find a visible link by its role and name, such as
`getByRole("link", { name: "Go to page 2" })`.

## Note: `.tb-pdf-note`

A page's notes are `button` elements in its `.tb-pdf-notes` layer, after its links, positioned in percent of the page,
and only a page with notes has the layer. A comment on marked text covers its first marked line only. Each note holds its
text in `.tb-pdf-note__text`, which is the note's description. The text shows on hover, on keyboard focus, or while the
note has `data-open`, which pressing the note toggles. Escape, wherever focus is, removes `data-open` and sets
`data-dismissed` on each note the pointer or focus is on, which hides its text until the pointer and focus have left it.
`data-icon` marks a sticky note the document doesn't draw, whose icon the viewer draws. Every note has `data-text-left`
and `data-text-above` when its text opens that way. A note that belongs to a hidden layer of the document is `hidden`.
Find a visible note by its role and name, such as `getByRole("button", { name: "Note by Trail crew" })`.

## Draft: `[data-draft-id]`

A drawn region becomes a draft when a `tb-pdf-region-drawn` listener cancels the event, and stays one until something
decides whether to keep it. The Blazor component cancels the event whenever `OnRegionDrawn` has a handler. Otherwise a
drawn region is added at once and never shows as a draft.

| Attribute | Values |
|---|---|
| `data-draft-id` | The ID the region will have if it's kept, a generated version 4 UUID |
| `data-page-rect` | `x,y,width,height` in the coordinates regions use |
| `data-region-kind` | The kind the draw tool gives its regions, if it has one |
| `class` | `tb-pdf-draft`, followed by the CSS classes the draw tool gives its regions |

A draft is drawn dashed, in the color and border width the draw tool gives its regions. The rectangle that follows the
pointer during a draw looks the same.

A draft is visible, but it isn't a region. It has no `data-region-id`, isn't counted in `data-region-count`, isn't
returned by `getRegions()`, and can't be selected, moved or resized. Because it carries its draw tool's
`data-region-kind`, a selector on that attribute alone matches drafts too; add `[data-region-id]` to match only regions.
Like a region, it appears only while its page is mounted.

`commitDraft(id)` on the element adds the draft as a region and reports it as a change the user made.
`discardDraft(id)` drops it. Each returns whether there was such a draft. Adding a region with a draft's ID, through
`addRegion`, `upsertRegion`, `setRegions` or `applyRegions`, also commits the draft, with the values given instead of
those drawn. Closing the document discards its drafts.

The rectangle that follows the pointer during a draw is `.tb-pdf-draft[data-draft="true"]`. It has no ID, and it's gone
when the pointer is released. `startKeyboardDraw()` on the element shows the same rectangle for drawing from the
keyboard, and returns whether it started; it's gone once Enter keeps it or the drawing is canceled. After a click
with the draw tool, it shows from that click's point to the pointer until a second click draws it or Escape lets it
go.

## Page space

By default, every public rectangle uses page space: PDF user-space units, measured from the top-left corner of the
unrotated crop box, with y growing downward. A rectangle stays attached to the page's content at any zoom or rotation.
To turn it into PDF user space, where y grows upward, use `pdfX = cropLeft + x` and `pdfY = cropTop - y`.

With the `display` coordinates option, rectangles are measured from the top-left corner of the page as presented after
rotation, and are scaled by its UserUnit. A rectangle keeps its numbers when the page rotates, so it moves relative to
the content.

Three methods on the element give geometry without reading attributes. `getPageInfo(page)` resolves to
`{ page, label, width, height, rotation }` for any page, mounted or not. The size is in the coordinates regions use,
and `label` is the page's label, or `null` if the document defines none. `pageToClient(page, { x, y })` returns where a
point on a mounted page is in the browser viewport, as `clientX` and `clientY` would report it, or `undefined` for a
page that isn't mounted. Use it to aim the real mouse at page coordinates. `clientToPage(page, { x, y })` does the
reverse: it turns a viewport position, such as a corner of an element's bounding box, into the coordinates regions use.

## Printing: `.tb-pdf-print`

While a print is being prepared and its dialog is open, the viewer appends `.tb-pdf-print` to the `body` of the
document it's in, outside `<tb-pdf-viewer>`, and that document's root element has `data-tb-pdf-printing`. That's the
page's own document, or a dock panel's window when the viewer's panel is popped out. `.tb-pdf-print` holds one
`.tb-pdf-print__page` for each page, each with an `img` of the page as displayed, with the layers the document prints,
and only print shows it. Both go once the dialog closes. A browser test can't drive the dialog, so replace that window's
`print` with a function that reads them.

## Events

These are bubbling `CustomEvent`s on `<tb-pdf-viewer>`.

| Event | Detail |
|---|---|
| `tb-pdf-document-loaded` | `{ pageCount, pageLabels, loadedWholeSize }`, where `pageLabels` has each page's label in page order, or is `null` if the document defines none. `loadedWholeSize` is the size in bytes of a document over 256 KB from an http or https URL that loaded whole because the server didn't offer range requests; otherwise it's `null` |
| `tb-pdf-page-rendered` | `{ page, scale }` |
| `tb-pdf-page-change` | `{ page }`, when the current page changes, whether a page turn or the user's scrolling changed it |
| `tb-pdf-region-drawn` | `{ region }`, the region the user finished drawing, with the draw tool's defaults applied. It's raised before the region is added, and it can be canceled. Unless a listener calls `preventDefault()`, the region is added at once and `tb-pdf-regions-changed` follows. A listener that cancels it keeps the region as a draft, and commits or discards it later |
| `tb-pdf-delete-requested` | `{ region }`, the region the user pressed Delete on. It can be canceled. Unless a listener calls `preventDefault()`, the region is removed at once and `tb-pdf-regions-changed` follows. A listener that cancels it decides for itself, and removes the region if it agrees. The Blazor component cancels it whenever `OnDeleteRequested` has a handler. A locked region raises nothing |
| `tb-pdf-regions-changed` | `{ sequence, origin, added, updated, removed }`, where `origin` is `user` or `api`. One event reports one change, however many regions it touched. `added` and `removed` list regions, the removed ones as they were. `updated` lists `{ region, previous, gesture }`, where `previous` is the region before the change. `gesture` is set when the user changed the rectangle: `move` for dragging the region or putting it down with a click, `resize` for dragging a handle, putting one down with a click, or a run of arrow keys with the move modifier and Shift, `nudge` for a run of arrow keys with the move modifier or a call to `moveRegionBy` |
| `tb-pdf-selection-change` | `{ sequence, origin, ids, primaryId }`. `ids` has every selected region in the order selected, and `primaryId` is the last of them, or `null` |
| `tb-pdf-search-change` | `{ query, index, total, page }`, when a search has counted its matches, after each move to another match, even when there's one match or none, and when the search ends, with an empty `query`, `0` for `index` and `total`, and a `null` `page` |
| `tb-pdf-wheel-zoom` | `{ zoom }`, once a zoom with Ctrl and the wheel has rested for 300 ms, or a two-finger pinch that zoomed has ended, with the zoom it ended at |
| `tb-pdf-zoom-change` | `{ zoom, mode }`, when the zoom shown changes, whether set as a number, by a fit mode, or by the viewer's size changing under a fit mode. `mode` is `fit-width`, `fit-page` or `null` |
| `tb-pdf-page-colors-change` | `{ dark }`, when the pages turn dark or back to the document's own colors, or the dark colors change |
| `tb-pdf-pixel-ratio-change` | None, when the window's pixel ratio changes, as when the browser zooms or the window moves to a sharper monitor. The pages are drawn again after it. Call `thumbnail` again for an image at the new ratio |
| `tb-pdf-layers-change` | None, when layers are shown or hidden, or go back to how the document has them. The pages are drawn again after it |
| `tb-pdf-error` | `{ code, message, documentFailed }`, where `code` is one of the `data-error-code` values when `documentFailed` is true. Otherwise it's `page` or `render` for a page that failed, or `command` for a rejected command from .NET. When a page failed because a part of the document wouldn't load, the viewer fetches or paints it again once that part loads, or when the user presses its Retry button. For a URL source, `network` also covers any error that the other codes don't |

Region changes fire when a gesture finishes, never during a drag. `sequence` counts every change to regions and
selection, so it tells which of two events is newer.

## Writing tests

- **Sharp pixels at high zoom.** For a screenshot of a page too big for one sharp canvas, wait for `.tb-pdf-detail` and
  for `data-busy` to clear. After scrolling, wait out the 150 ms rest first, or wait for the detail to move.
- **Clicks pick things up.** Unless the `clickEditing` option is off, a click without a drag, which may move up to 2
  page units, on a selected region or one of its handles picks it up, and with the draw tool a click on the page sets a
  rectangle's first corner. What it picked up follows the pointer, but `data-page-rect` stays as it was and no event is
  raised until the release of the next press on the same page puts it down. Escape, a press outside the pages or on
  another page, or a turn of the pages lets it go. So does a press on another region or a key the viewer acts on, for
  a carried region.
- **Don't retry.** The viewer's own suites run without test-level retries, and yours can too if they wait on the
  attributes above.
- **Bring a page in before acting on it.** In the continuous layout, a page far from the view has no canvas, text or
  regions. Call `goToPage(n)` or `scrollRegionIntoView(id)` to bring the page in, then wait for the page as usual. A
  test written for one page at a time can set the `single-page` layout instead.
- **Wait for the tool.** On Blazor Server, a button that switches tools goes through the circuit, so a drag that starts
  at once can begin with the old tool. Wait for `data-tool` to show the new value first, and `data-tool-kind` when draw
  tools differ only in kind. The same goes for `ReadOnly` and `data-readonly`.
- **Read the outline and thumbnails.** `getOutline()` gives the document's outline, and `thumbnail(page, width)` an
  object URL of a page's image, which stays valid until the document closes. `thumbnail(page, width, true)` draws it in
  the colors the page shows in, dark ones included, and with the layers it shows.
- **Read the properties and attachments.** `getProperties()` gives what the document says about itself, with its dates
  as ISO 8601 text and null for what it doesn't say. `getAttachments()` lists the attached files, each with an `id`
  that `getAttachmentData(id)` and `downloadAttachment(id)` take.
- **Read and change the layers.** `getLayers()` gives the document's layers as they show now, each `{ id, name, visible,
  items }`, with a null `id` for a heading over `items`, and a null `name` too for the heading over those the document
  doesn't list. `setLayersVisible(ids, visible)` shows or hides some, or rejects and changes none for an ID no layer
  has, and `resetLayers()` puts them back. Both resolve once the page shown has been drawn again.
- **Style every region.** The element's `regionStyle` property takes `{ color, fill, borderWidth, borderStyle }` for the
  regions whose own style leaves them out.
- **Wait for the password.** A document waiting for its password stays `data-document-state="loading"` until the
  provider set with `setPasswordProvider(incorrect => Promise<string | null>)` answers. `null` gives up, with
  `password-required`, and with no provider the document fails at once. The viewer itself never reports
  `password-incorrect`: it asks again.
- **Wait for the search to change.** A search or a move started through the circuit hasn't reached the viewer at
  once, and `data-search-state` can still show the previous search as `ready`. Wait for `data-search-changes` to change
  before reading the result.
- **Use the real mouse.** Don't use Playwright's `force: true`. A click that can't reach a region is a real defect.
- **Press an edge when regions use the border hit area.** The center of an unselected region doesn't catch the pointer,
  so Playwright's `click()` on its locator reports it as covered. Press near its edge, or, with the select tool, select
  it first. A further click on a selected region picks it up, though; see Clicks pick things up, above.
- **Read positions from the page.** Don't hard-code pixel coordinates, because they break at the first change of page
  size, zoom or viewport. For .NET, `Trailblazor.PdfViewer.Testing.Playwright` does this for you; see the [testing
  guide](testing.md).
- **Assert page units for geometry.** `data-page-rect` is exact at any zoom. On-screen measurements need a tolerance of
  about 1 CSS pixel.
- **Wait for the draft when a handler decides on drawn regions.** With `OnRegionDrawn` handled, a finished draw leaves
  `[data-draft-id]` and no region. The region appears, under the same ID, only once the handler keeps it.
- **After a drag, the DOM is right immediately, but .NET hears about it slightly later.** Use retrying assertions on
  anything Razor renders from a change event.
- **In bUnit, use the fake viewer.** Regions belong to JavaScript, so bUnit can't find them in the markup.
  `Trailblazor.PdfViewer.Testing` keeps them in memory instead; see the [testing
  guide](testing.md#component-tests-with-bunit).
