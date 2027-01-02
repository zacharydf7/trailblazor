# Testing an application that uses the viewer

The viewer's pages and regions are real DOM elements, described in the [test contract](test-contract.md). For .NET tests
that use Playwright, `Trailblazor.PdfViewer.Testing.Playwright` wraps that contract, so your tests don't have to work
out screen positions, parse attributes or know which ones to wait on. For component tests,
`Trailblazor.PdfViewer.Testing` puts a fake viewer in the browser's place; see
[component tests with bUnit](#component-tests-with-bunit).

```csharp
using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing.Playwright;

var viewer = new TbPdfViewerLocator(page);        // or new TbPdfViewerLocator(locator) for one of several viewers
await viewer.WaitForReadyAsync();

await page.GetByRole(AriaRole.Button, new() { Name = "Draw heading" }).ClickAsync();
await viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");
await viewer.DrawAsync(new PageRect(100, 150, 200, 40));

await Expect(viewer.Regions("heading")).ToHaveCountAsync(1);
```

## What the kit does

| Member | Use |
|---|---|
| `Page(n)`, `Region(id)`, `Regions(kind)`, `DecorativeRegions`, `Drafts`, `Selected` | Locators for a page and for the regions on the mounted pages. `Regions` leaves out drafts and decorative regions, which `DecorativeRegions` finds; `Region(id)` finds either |
| `WaitForReadyAsync(page)` | Waits until the document is open and the page is rendered with its text ready |
| `WaitForToolAsync(tool, kind)` | Waits until a tool chosen from .NET has reached the browser |
| `PageRectAsync(id)` | A region's rectangle as a `PageRect`, parsed without depending on the test machine's culture |
| `DrawAsync(rect, page)` | Draws a rectangle with the real mouse, on the page you give, or else the current one. The page must be mounted |
| `DragRegionByAsync(id, x, y)` | Drags a region on a mounted page with the real mouse so that its rectangle moves by that much |
| `ClickRegionAsync(id)` | Clicks a region where it catches the pointer, including with the border hit area |
| `ResizeRegionAsync(id, rect)` | Drags the selected region's handles with the real mouse until it has that rectangle |
| `PressSelectKeyAsync(id)` | Focuses a region and presses Enter, which selects it, even where a click would draw, as with the draw tool while `DrawOverRegions` is on |
| `PressDeleteKeyAsync(id)` | Focuses a region and presses Delete |
| `ScrollToPageAsync(page)` | Scrolls the continuous layout until a page is current and ready |
| `WaitForPointerTargetAsync(target, x, y)` | Waits until a point is over an element, for a gesture the kit has no method for |
| `RunAndWaitForChangeAsync(action)` | Runs an action and waits until the viewer has recorded a region change |
| `TextRectAsync(text, page)` | Where a run of the document's own text is, for drawing around it |
| `Matches`, `CurrentMatch` | Locators for the search's highlights on the mounted pages, and the current match's |
| `RunAndWaitForSearchAsync(action)` | Runs an action that searches or moves between matches, waits until the viewer reports the outcome, and returns it |
| `SearchResultAsync()` | Where the search stands, as a `PdfSearchResult`, or null without one. Waits while a search reads the pages, but not for one that hasn't reached the browser yet |
| `OutsideViewers()` | On any locator: leaves out elements in a viewer's pages, though not its toolbar or side panel |

Rectangles and distances are in the coordinates your regions use, page or display, so a test reads like the
application code it checks and works at any zoom, rotation or viewport.

The pointer methods scroll what they press into view, then wait until the point is really over their target, because a
tooltip or dialog can cover it for a moment. If a region never catches the pointer, they throw a `TimeoutException`
naming it: check the tool, read-only mode and anything drawn on top. For a region on a page that isn't mounted, they
throw an `InvalidOperationException` at once instead, so bring the page in first (see **Long documents** below).
`DrawAsync` first waits for the draw tool and for read-only mode to be off.

## The document's text is in the page

The viewer puts the document's text in the DOM as its text layer, so that users can select it. `GetByText` and
`GetByRole` with a name can then match the PDF's words instead of your application's. A tagged document's headings,
lists and tables are in the accessibility tree too, so a role alone, such as `GetByRole(AriaRole.Heading, new()
{ Level = 1 })`, `AriaRole.Table` or `AriaRole.List`, can match them. Add `OutsideViewers()` when your application shows
text, or has headings, lists or tables, that a document might also have:

```csharp
await Expect(page.GetByText("Invoice total").OutsideViewers()).ToBeVisibleAsync();
```

## Recipes

- **Selection.** `ClickRegionAsync(id)`, then assert on `viewer.Selected` or on what your application shows. Clicking
  an empty part of the page clears the selection.
- **Clicks without a drag.** In the browser, a click on a region that's already selected, or on a handle, picks
  it up, and the next click on the page puts it down, so a second `ClickRegionAsync(id)` followed by a page click
  moves the region, since Playwright's `ClickAsync` doesn't move between press and release. Press Escape to let go of
  what a click picked up. `ClickEditing = false` turns this off. The bUnit fake doesn't model any of this.
- **Keyboard.** Focus the region, then press keys: `await viewer.Region(id).FocusAsync();` and
  `await page.Keyboard.PressAsync("Alt+ArrowRight");` to move it. Arrow keys alone move focus between regions, and
  Space or Enter selects. `data-page-rect` changes at once, and .NET hears of it shortly after.
  `PressSelectKeyAsync(id)` focuses a region and presses Enter, and `PressDeleteKeyAsync(id)` presses Delete on it. All
  of these work with the select and draw tools. To draw from the keyboard, choose the draw tool, focus the viewer and
  press `D`, then arrow keys and `Enter`.
- **Tagged documents.** A tagged PDF's headings, lists, tables and figures are in the accessibility tree, so find them
  by role: `page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = "Trail guide" })` or
  `page.GetByRole(AriaRole.Rowheader, new() { Name = "Ridge" })`. Only mounted pages have them.
- **Touch and pen.** Give the browser context `HasTouch = true`. `page.Touchscreen.TapAsync(x, y)` works as a click,
  so two taps draw a rectangle with the draw tool, and a tap on a selected region, then another on the page, moves it.
  Playwright has no finger drag, pinch or pen. In Chromium, a session from `page.Context.NewCDPSessionAsync(page)`
  sends finger drags and pinches with `Input.dispatchTouchEvent`, and a pen with `Input.dispatchMouseEvent` and
  `pointerType: "pen"`. A touch context makes the pointer coarse, so handles are 44 pixels and reach outward from the
  region, which shows in screenshots.
- **Long documents.** In the continuous layout, the default, only the pages near the view are mounted, with their
  canvas, text and regions; the rest are placeholders (`data-mounted="false"`). Before acting on a page far from the
  view, bring it in as a user would: through your application's own controls, the toolbar's Next page button, or
  `ScrollToPageAsync(50)`, which scrolls there and waits for the page. With a `Spread`, the page beside it may be the
  current one. `WaitForReadyAsync()` waits only for the current page, so pass the other page's number before acting on
  it. You can also call the element's method, such as
  `await viewer.Host.EvaluateAsync("(host, n) => host.goToPage(n)", 50);`, then `WaitForReadyAsync(50)`. Locators such
  as `Regions` and the text layer now cover every mounted page, so scope a count to one page with
  `viewer.Page(n).Locator(...)` or read its `data-region-count`. A test written for one page at a time can give the
  viewer `Layout="PdfLayout.SinglePage"`.
- **Rotation.** Nothing changes: `DrawAsync` and `DragRegionByAsync` take the same values at every rotation. With page
  coordinates, a rectangle stays on the same content when the page turns.
- **Drawn regions your application confirms.** With an `OnRegionDrawn` handler, a finished draw adds a draft to
  `viewer.Drafts`, and no region appears until the handler keeps it.
- **Opening another document.** Until the new document starts loading, the old one still counts as open, so first wait
  on something only the new document has, such as its `data-page-count`, or else pass `WaitForReadyAsync` a page the
  old document doesn't have mounted.
- **Protected documents.** `WaitForReadyAsync` waits until the document opens, so answer the prompt first:
  `var prompt = page.Tb().Dialog("Password needed");`,
  `await prompt.Element.Tb().TextField("Password").EnterAsync("secret");` and `await prompt.ChooseAsync("Open");`,
  then wait.
- **Dock panel windows.** When your application's `TbDockManager` has `AllowPopOut`, pop the viewer's panel out as a
  user would, with `Trailblazor.Testing.Playwright`:
  `var window = (await page.Tb().Dock("Documents").PopOutAsync("Viewer")).Page;`. Then make a
  `new TbPdfViewerLocator(window)` and call its `WaitForReadyAsync`. Press keys, resize the viewport and replace `print`
  in that window, not in the page that opened it.
- **Search.** Start it as a user does, from the find bar or your application's own controls, inside
  `RunAndWaitForSearchAsync`, which returns the result once the viewer has reported it. Then assert on
  `viewer.CurrentMatch` if you need the highlight. The viewer turns or scrolls to the current match even when it's on a
  page far from the view, so its highlight can be found once the result is ready.
- **Assertions on .NET state.** The DOM is right as soon as a gesture ends, and the change reaches .NET over the circuit
  slightly later. Use Playwright's retrying `Expect` on anything Razor renders from a viewer event.

## Component tests with bUnit

In a bUnit test there's no browser, so there's no viewer for your component to talk to. `Trailblazor.PdfViewer.Testing`
gives it a fake one. The fake keeps the regions, drafts, selection, tool and read-only state in memory and follows the
same rules as the real viewer, so your component gets the same events, in the same order and with the same sequence
numbers. You can test how it reacts to the user without a browser or JavaScript mocks.

```csharp
this.AddTrailblazor();                            // Trailblazor.Testing's setup, with an interactive renderer
var viewer = Services.AddFakePdfViewer();        // before rendering
var page = Render<RegionEditor>();
await viewer.LoadDocumentAsync(pageCount: 3);

await viewer.SimulateDrawAsync(new PageRect(100, 150, 200, 40));

Assert.Single(page.Instance.Regions);
```

- **Setup.** The viewer asks bUnit's renderer whether the page is interactive, and shows only a link to the document
  when it isn't. `AddTrailblazor()` makes the renderer interactive; without it, call bUnit's `SetRendererInfo`.
  Without the fake, under bUnit's loose JavaScript interop, the viewer renders but never opens a document, and the
  first call that needs an answer from the browser, such as selecting a region, throws an error that says to add it.
- **One viewer or several.** `AddFakePdfViewer()` returns the fake for your test's one viewer and finds that viewer
  each time you use it, so you can take it before rendering. Its other members throw before any viewer has rendered,
  and when more than one is on display. For a page with several, `AddFakePdfViewers()` returns the fakes, with `All`
  holding a fake for each viewer that has rendered, in order, including any since disposed.
- **Values to start with.** Set `DocumentBytes`, `PageText`, `Outline`, `Properties`, `Attachments`,
  `AttachmentBytes`, `Layers`, `PageWidth`, `PageHeight` or `FitZoom` on `AddFakePdfViewer()`'s fake before rendering,
  and each viewer that renders starts with them. Set afterward, they change only the viewer on display, and a viewer
  that renders again starts from the values set before the first render, or the defaults. With `AddFakePdfViewers()`,
  set them on each fake in `All` once its viewer has rendered.
- **Opening.** A document doesn't open by itself. After your component sets a source, call `LoadDocumentAsync`, or
  `FailDocumentAsync` to test how it handles a document that can't open. The viewer then says so over the pages
  (`[data-part=open-failed]`) and announces it, which `Commands` shows as an `AnnounceAsync` entry. The viewer's Retry
  button and `PdfViewerController.ReloadAsync` open the source again, and `IsOpening` is then true until you call
  `LoadDocumentAsync` or `FailDocumentAsync` again. `ReportErrorAsync` reports an error that leaves the document open,
  such as a page that couldn't be painted.
- **The user.** `SimulateDrawAsync`, `SimulateClickAsync`, `SimulateEditAsync` (a move, resize or nudge),
  `SimulateDragRegionByAsync`, `SimulateSelectKeyAsync` and `SimulateDeleteKeyAsync` act as the user does. Each
  completes once your component has handled what it caused, including an `OnRegionDrawn` handler that waits on a dialog.
  When the test has to close that dialog, start the draw without awaiting it.
- **What can't happen.** The `Simulate` methods throw when the user couldn't do what they ask, such as moving a locked
  region, drawing while the viewer is read-only, or resizing a region that isn't the one selected.
- **Failing handlers.** When your handler throws, such as an `OnDocumentLoaded` that fails, the fake's call throws
  that exception, so the test fails where it made the call. In the browser it goes to the nearest `ErrorBoundary`, as
  an event handler's does.
- **Commands.** As in the browser, a command that names a region the viewer doesn't have, or that the viewer refuses,
  fails with a `JSException`, and a command that needs a document waits for one that is opening.
- **Search.** Set `PageText`, one string per page, and the controller's `SearchAsync`, `NextMatchAsync`,
  `PreviousMatchAsync`, `GoToMatchAsync` and `ClearSearchAsync` match it as the browser does, with the same results and
  `OnSearchChanged` events. Moving to a match on a page that isn't mounted makes that page current, and so does one on
  the other page of a pair in the single-page layout. `GetSearchMatchesAsync` and the side panel's list give each match
  all of its page's text; the browser cuts long text short.
- **Stream sources.** A `PdfSource.FromStream` source opens as if the server's endpoint were set up, and the fake
  never calls its function.
- **State.** `Regions`, `Drafts`, `SelectedRegionIds`, `Tool`, `ReadOnly`, `Layout`, `Spread`, `CurrentPage`,
  `PageColors`, `RegionStyle` and `SearchResult` show what the viewer has, and `Commands` lists what your code sent
  through the controller, such as zoom changes, and what the toolbar asked for, such as `DownloadAsync`,
  `PrintAsync`, `StartKeyboardDrawAsync` and `ChooseFile`. `Regions` includes decorative regions, which the Playwright
  locator's `Regions` leaves out.
- **Pages side by side.** `NextPageAsync`, `PreviousPageAsync` and the toolbar's arrows go a pair at a time, as if each
  pair fits the view. `SimulateScrollToPageAsync` makes the first page of the pair current.
- **Outline and thumbnails.** `Outline`, empty unless a test sets one, is what `GetOutlineAsync` and the side panel
  show. `GetThumbnailUrlAsync` gives `fake-thumbnail:{page}:{width}`. `GetShownThumbnailUrlAsync`, which the side
  panel uses, gives the same with `:dark` after it while the pages are dark.
- **Properties and attachments.** `Properties`, whose values are null unless a test sets them, is what
  `GetPropertiesAsync` and the properties dialog show, and `Attachments`, empty by default, is what
  `GetAttachmentsAsync` and the side panel list. `AttachmentBytes` holds each file's bytes by attachment ID, for
  `CopyAttachmentToAsync`. A download shows in `Commands`, as `DownloadAttachmentAsync` with the ID.
- **Layers.** Set `Layers`, empty by default, to the document's layers, each shown or hidden as it is when the document
  opens. Read it to see which show now, after the side panel's boxes, `SetLayersVisibleAsync` or `ResetLayersAsync`
  changed them. Changing an ID that no layer has reports `PdfErrorCode.Command` to `OnError`. Some documents let only
  one of a set of layers show at a time. The fake doesn't know that, so showing one never hides another.
- **Full screen.** `IsFullScreen` tells whether the viewer fills the screen. The toolbar's button and
  `SetFullScreenAsync` change it, and `SimulateLeaveFullScreenAsync` leaves as the user's Escape does. Set
  `FullScreenAvailable` to `false` on `AddFakePdfViewer()`'s fake before rendering for a browser that can't fill the
  screen: the viewer then has no button for it, and `SetFullScreenAsync` reports `PdfErrorCode.Command` to `OnError`.
  In a browser test, read `data-full-screen` on the Playwright locator's `Host`.
- **Dark pages.** `PagesAreDark` tells whether the pages show dark, and `SetDarkThemeAsync(true)` stands in for the
  app's dark theme when `PageColors` is `Theme`. `ChangeDarkColorsAsync` gives dark pages other dark colors. Both raise
  the controller's `PagesRecolored`, as a change of layers does. In a browser test, read `data-page-colors` on the
  Playwright locator's `Host`.
- **Zoom.** The controller's zoom methods change the fake's zoom, between 10% and 1000%, and report it through
  `OnZoomChanged` and `PdfViewerController.Zoom`. A fit mode works out to `FitZoom`, 1 unless a test sets another.
- **Passwords.** `SimulatePasswordRequiredAsync` asks for the opening document's password, as a protected file does,
  and passing `true` says the last one was wrong. `Commands` records the component's answer, `SubmitPasswordAsync`
  with the password or `CancelPasswordAsync`. Finish with `LoadDocumentAsync`, or
  `FailDocumentAsync(PdfErrorCode.PasswordRequired)` for a password that's given up.
- **Pages.** `Pages` lists the page groups the viewer has, each with its accessible name, such as "Page 3 of 12", and
  whether it's mounted. In the continuous layout, the fake counts the current page and the pages on either side of it
  as mounted, and the user can act only on regions there. With a `Spread`, it's the current pair and the pairs on
  either side. The fake's `SimulateScrollToPageAsync` scrolls another page in, as the user does, and the controller's
  `GoToPageAsync` makes a page current. So does its `ScrollRegionIntoViewAsync`, for a page that isn't mounted or, in
  the single-page layout, the other page of the pair.
- **Your own changes.** When your code changes the regions, the viewer may answer later, for example with a selection
  that ended because its region was removed. `SettleAsync` waits until your component has heard all of it.
- **Late reports.** The fake reports a change by the time the call that made it returns, while a browser's report can
  arrive after your code has moved on. `HoldChangeReports` holds back the selection and region changes the fake
  reports, and `ReleaseChangeReportsAsync` sends them in order, so a test can set `SelectedRegionId` again, or simulate
  the user, before an earlier report arrives.

The library runs the same scenarios against the fake and in a browser, to check that the fake behaves like the viewer it
stands in for.

### The same gestures in both kits

Most gestures have a method in each kit, so a test moves between bUnit and Playwright with few changes. Both throw at
once for a region whose page isn't mounted. The fake also throws for any other gesture the user couldn't make, such as
moving a locked region; in the browser most such gestures do nothing, or time out when the pointer can't reach the
region. After a control that turns pages through the circuit, wait for the page with `WaitForReadyAsync(page)` before
acting on its regions, since the turn may not have started when the next gesture runs.

| Gesture | bUnit fake | Playwright locator |
|---|---|---|
| Draw a rectangle | `SimulateDrawAsync(rect)`, on the current page | `DrawAsync(rect, page)` |
| Draw a rectangle from the keyboard | `Commands` records `StartKeyboardDrawAsync`; use `SimulateDrawAsync` for the region | Focus the viewer, then press `D`, arrow keys and `Enter` |
| Click a region | `SimulateClickAsync(id)` | `ClickRegionAsync(id)` |
| Click an empty part of the page | `SimulateClickAsync(null)` | An ordinary click on the page; with the draw tool it also sets a first corner, which Escape lets go |
| Draw a rectangle with two clicks | `SimulateDrawAsync(rect)` | Two clicks on `Page(n)`, with a `Position` for each corner |
| Move or resize a region with clicks | `SimulateEditAsync(id, rect, EditGesture.Move)` or `EditGesture.Resize` | `ClickRegionAsync(id)` on the selected region, or a click on its handle, `Host.Locator("[data-handle=se]")`, then a click on `Page(n)` with a `Position` |
| Move a region by a distance | `SimulateDragRegionByAsync(id, x, y)` | `DragRegionByAsync(id, x, y)` |
| Resize the selected region | `SimulateEditAsync(id, rect, EditGesture.Resize)` | `ResizeRegionAsync(id, rect)` |
| Nudge a region with the keyboard | `SimulateEditAsync(id, rect, EditGesture.Nudge)` | Focus it, then press `Alt+Arrow` keys |
| Select a region with the keyboard | `SimulateSelectKeyAsync(id)` | `PressSelectKeyAsync(id)` |
| Press Delete on a region | `SimulateDeleteKeyAsync(id)` | `PressDeleteKeyAsync(id)` |
| Clear the selection with Escape | `SimulateClickAsync(null)`, which clears it the same way unless the viewer is read-only | Focus a region, then press `Escape` |
| Scroll to a page | `SimulateScrollToPageAsync(page)` | `ScrollToPageAsync(page)` |
| Press outside the viewer | `SimulatePressOutsideAsync()` | An ordinary click elsewhere on the page |
| Fill the screen | Click the Full screen button | Click the Full screen button, then wait for `data-full-screen` |
| Leave full screen | `SimulateLeaveFullScreenAsync()` as Escape does, or click the button again | Click the button again |
| Find text on a page | `PageText`, which you set to each page's text | `TextRectAsync(text, page)`, which returns where the text is drawn |

## What can change

The test contract and this kit are part of the library's public API. The contract covers the attributes, classes,
element methods and events it lists. Until version 1.0 any of them can change in any release. Everything else in the
viewer's DOM, such as the canvas, pdf.js's own text-layer markup and the viewer's other class names, can change at any
time, so don't select on it.
