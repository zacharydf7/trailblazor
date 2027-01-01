# Contributing

## Definition of done

An issue is done when all of these hold:

- The change has tests that fail when the change is undone. Anything bUnit or a plain unit test can check accurately
  is tested there: markup, ARIA attributes, text, parameters, events, announcements, and browser and dialog calls
  checked through the fakes in `Trailblazor.Testing`. The docs site's pages render in bUnit too
  (`tests/Trailblazor.Tests/Docs`). Playwright tests, which run in chromium, firefox and webkit, cover only what needs a
  real browser: JavaScript interop, real focus and keyboard behavior, layout, scrolling and positioning, the top layer,
  computed styles, and axe.
- `dotnet build` passes with warnings as errors, and `dotnet test` passes locally in every browser. CI runs the
  browser tests in chromium on each push to save minutes, and in all three every Monday or when run by hand;
  `TRAILBLAZOR_BROWSERS=chromium` narrows a local run the same way. `TRAILBLAZOR_EXAMPLES=data-grid,kanban` skips every
  page of the other examples, in the test host and on the docs site, so the classes that check each example
  (`AxeTests`, `ExampleLayoutTests`, `ZoomTests` and the rest) can run for just the examples a change touched; CI runs
  them all. Four browser test classes run at once; end the `dotnet test` command with `-- --max-threads 2` to change
  that for one run. On a 16-thread computer, running two at once took over a third longer and failed no less often.
  Don't build in another worktree while many browser tests run, or tests that pass alone can time out. If five minutes
  pass with no test finishing, the run stops and writes a hang dump and a `TestResults/*_hang.log` that lists the
  tests still running. In CI, when a
  test step's only failures are browser tests in at most 10 test methods (30 in the jobs that run only weekly or by
  hand, for the other browsers and render modes), `tests/Trailblazor.BrowserTests/rerun-failed.sh` runs those methods
  once more, and the step passes if they all pass.
  A unit test failure, a hang or a crash fails the step with no retry. The run's summary lists each retried test.
  Every Tuesday, and when started by hand, the Flake tally workflow counts the tests retried in CI's finished
  runs on main in the last week and writes the counts to its own summary. A test retried in three or more of those
  runs fails the workflow, so it gets fixed rather than hidden.
  `TRAILBLAZOR_RENDER_MODE=webassembly` (or `auto`) runs the test host's pages in that render mode instead of on the
  server; a class whose tests need the server, as the circuit tests do, overrides `NeedsTheServer`, and a single test
  that needs it opens its page with `?mode=server`. The weekly run, and one started by hand, also run the browser tests
  in Chromium in each of those modes, and in WebKit on macOS, which is closer to Safari; `TRAILBLAZOR_BROWSERS=webkit`
  on a Mac runs that leg locally, with keyboard navigation turned on (System Settings > Keyboard), since macOS
  otherwise tabs only to text fields. To run a few test classes on CI's Ubuntu or macOS without a whole run, start the
  Browser tests workflow by hand, such as with
  `gh workflow run browser-tests.yml --ref my-branch -f classes="SettleTests" -f browser=firefox`. The `os`, `mode` and
  `popped` inputs choose where and how the classes run, and `times` how many times (3 unless set). `TRAILBLAZOR_POPPED=1`
  runs each test that opens an interactive page against that page inside a dock panel that shows in a browser window of
  its own. CI runs the suites listed in `ci.yml` that way, in the browsers of the run, and a test in them that can't run
  there skips itself with `Assert.SkipWhen(Popped, ...)` and one of the reasons in `BrowserTest`.
- CI's browsers run on Linux, where a few things differ. The system's font is wider there (DejaVu Sans), so a test or
  an example must not count on how wide its text runs: a box that has to hold some text gets a width in `ch`, or room
  to spare. While one page of Firefox holds a mouse button down, clicks and moves meant for the browser's other pages
  go astray. So a test class that holds one down, itself or through one of the testing library's drags, either
  overrides `HoldsTheMouse`, which gives each of its tests a Firefox of its own, or is in the `PointerDrags`
  collection, which runs with no other test. `MouseHoldTests` fails for a class that does neither. In WebKit on
  Linux, Shift+Tab moves nothing after a click, a download's suggested name has an underscore for each space, and a
  click focuses a button, which it doesn't in Safari. To run tests as CI does, use an Ubuntu 24.04 container (the
  release `ci.yml` names) with the .NET SDK, the browsers from Playwright's `install --with-deps`, and the
  `fonts-dejavu-core` package.
- An object a component hands its script to call back derives from `ScriptListener`, takes the component's
  `DispatchExceptionAsync`, and runs each `[JSInvokable]` method through `Run`, with a fallback answer when the
  script waits for one. A failure, the app's callback's included, then goes to the renderer, where an error
  boundary catches it, and not back to the script. A component that is itself what its script calls uses
  `ScriptListener.RunAsync`, as the dialog's frame does. `ScriptListenerContractTests` fails for an object that
  does neither.
- A script works on an element that may be in another browser window, so it asks that element for its window:
  `element.ownerDocument` for the focused element and for finding others, and `viewOf`, `watchSizes` and `frames` from
  `pages.js` for sizes, size changes and animation frames. A script with only an id uses `findById`, and one that
  watches the whole page uses `onEachPage`. One that shows something for the whole app, as the toaster and a dialog do,
  moves it to `currentPage()`, the window the user is working in, and passes `onPagesChange` a function that
  checks again whenever a window opens or closes or the user moves to another one. A script opens a window with
  `viewOf(element).open`, since only the window a click was in may open one, and checks an element's kind by
  `localName` or `nodeType`, not `instanceof`, since an element made in another window isn't an instance of the
  page's classes. `ScriptWindowsTests` fails when a script asks the page's own `document` or `window` instead; a
  script or a line whose subject is the page goes in its lists, with the reason.
- A script function that gives .NET a handle returns it through `keepHandle` from `handles.js`, with the component's own
  element, or through `keepPageHandle` when it serves the whole page. When Blazor resumes the page on a new circuit,
  that lets go of the handles the old circuit can't dispose of. The element has left the page by then, so `dispose` has
  to undo everything even when a popup is no longer open. `ScriptHandlesTests` fails for a function that does neither.
- The scripts pass TypeScript's checker with the settings in `jsconfig.json`. CI runs
  `npx --yes --package typescript@7.0.2 tsc -p jsconfig.json`, and an editor that reads `jsconfig.json` shows the same
  errors as you type. Where the checker can't know what a value is, such as an event's target or an element a selector
  found, a JSDoc comment names its type: `/** @type {HTMLInputElement} */`. A browser API that TypeScript doesn't
  declare yet goes in `src/browser-globals.d.ts`.
- An interactive component has a driver in both `Trailblazor.Testing` (bUnit) and `Trailblazor.Testing.Playwright`,
  with the same names: a bUnit read such as `Text` is `TextAsync()` in Playwright. `DriverParityTests` fails when
  either package lacks one or their names differ; a component without a driver goes in its exemption list, with the
  reason. Every driver has `Element` for its component's root: an `IElement` in bUnit and an `ILocator` in
  Playwright. The test fails for a driver without one, and a locator for the whole page rather than one component
  goes in its own exemption list, with the reason.
- A component with a public `EventCallback` renders a count that goes up once the app's callback has finished, such as
  a field's `data-commits` or a button's `data-clicks`, and its Playwright helper waits on it. A component with
  `OpenChanged` also renders `data-open-commits`, which counts each open and close once `OpenChanged` has finished.
  `CallbackCountTests` fails for a component whose source, or a base class's, renders no such count, unless it's
  listed with the reason, such as where its callbacks are counted instead.
- A component can be counted: it takes a `TelemetryName` (its own, from a base class, or through its items), and when
  given one it counts `trailblazor.control.shown` as it first renders and `trailblazor.control.used` for each thing a
  user does with it. Only layout pieces, such as a stack or a spacer, go without. Its docs page says what it counts.
- A new component has a behavior checklist in `docs/behavior`, written before it's built, and a change to a component's
  behavior updates its checklist. See [the format](docs/behavior/README.md).
- The docs site is updated: a new or changed component, parameter or behavior has its page, interactive example, API
  table, accessibility notes and testing notes brought up to date, and the docs examples pass the axe checks. The
  page's Testing section shows a whole test of one of its examples, in bUnit and in Playwright: see
  [the test a page shows](#the-test-a-page-shows).
- Beside the axe checks, `DarkSurfaceTests` checks in each palette that a surface and a card at the low, medium and high
  elevations stand apart from a dark page by their color or their edge, and in both themes that a low card or surface
  stands apart from a raised surface, dialog or popover under it. `ExampleLayoutTests` opens every component page
  of the published docs site at 1440 pixels wide in the dark theme and at 390 in the light one, and fails when an
  example is wider than its frame, when an element that hides its overflow cuts off what it holds, or when the page
  logs an error. A section that overflows or clips on purpose goes in the class's `Allowed` list, with the reason.
  `TRAILBLAZOR_GALLERY=<folder>` makes `ExampleLayoutTests` save a screenshot of each page there, by browser and view,
  for a person to look through; no test compares them. A CI run started by hand publishes the Chromium screenshots as
  the `gallery` artifact.
- At 320 pixels, `DocsSiteTests` opens each guide and recipe in every browser, and each component page in Chromium,
  and fails when two controls in an example overlap so that the one on top takes the other's taps. It checks with the
  page's fonts and again with a wide font that stands in locally for CI's wider one, then repeats both with each
  example's first in-place editor open, one example at a time. The failure names the section and both controls, such
  as `labels: button.tb-button "Save" covers input.tb-input "Name" by 40x12px while editing, in a wide font`. Give the
  controls room, such as by letting them wrap or stack; the check has no allowed list. It leaves out popovers and
  dialogs, which stack on purpose, a control inside another, and a focusable surface such as a grid cell or scrolling
  region under a control.
- A docs review reads the component's page and API page against the [docs checklist](#docs-checklist), alongside the
  code and prose reviews, and every item is ticked or marked "n/a" with a reason.
- The change follows the conventions: American English, comments only for real constraints, test names
  `SUT_Should<Expectation>_When<Condition>`.
- A change to the public API is listed in its project's `PublicAPI.Unshipped.txt`. The build flags each public member
  that isn't listed (RS0016), and the IDE's code fix adds it; a release moves the lines to `PublicAPI.Shipped.txt`.
- A custom property a component sets for itself starts with `--_tb-`; one an app may set or read goes in `TbTokens`,
  which a contract test checks against the sources.
- A renamed or removed public name is listed under "Renamed and removed" in `CHANGELOG.md`, which the docs site's
  Upgrading page is built from. A renamed parameter also goes in the analyzer's rename map,
  `src/Trailblazor.Analyzers/Renames.cs`, so TB017 gives its new name; a test fails for one the changelog lists and
  the map lacks.
- A change to a documented part, id or attribute, a default look, a telemetry value, an interface member or other
  behavior an app can see gets a line under "Markup and behavior" in `CHANGELOG.md`, since tests, styles, dashboards
  and scripts depend on those as much as on API names.

## Component pages

Each component's page comes from its entry in `ExampleCatalog.All`. Every entry gives `Sections`, one per feature, each
with an id, a title, a sentence or two and its own example component. The page shows each section as a heading, its demo
and its code on request, and lists the sections under "On this page". Demos sit centered in their frame; set `FullWidth`
on an entry whose demos need the frame's width, such as a grid or a layout component.

- The first section opens the page, before Usage, so it shows the component's most common use, or its controls, which
  start from that use.
- A section's first paragraph shows above its demo, and the rest below it. When that paragraph ends with a colon, the
  list or table after it shows above the demo too. Put what a reader needs to try the demo in the first paragraph,
  along with a caveat that would trip up someone who read no further. Name a demo's parts instead of pointing at them
  with "above" or "below".
- A page too long to scan gets `Groups`: the sections after the first, gathered by task, each group under a heading and
  a sentence of its own that is true of every section in it. "On this page" then lists the groups, and the sections of
  only the group in view. When to add them is a judgment call. The data grid has them, with more than 60 sections; a
  page of 30 or so reads well as one list. A test checks that every section is in one group.

A demo mounts once its frame is in view or within a screen below it, after scrolling rests, so a page with many
sections appears right away; until then the frame holds its place. An example mustn't assume it renders with the page.
A link to a section mounts that section's demo at once, printing mounts them all, and the `preview/<name>/<section>`
page always shows its demo. On every page of the site, not only component pages, a link to a section holds it just
below the header, where the link put it, while demos and fonts above it change size, until the reader scrolls, clicks
or presses a key. A browser test that works with demos anywhere on a page opens it with `OpenDocsAsync`,
which mounts every demo; pass `everyDemo: false` to test the mounting itself. `DocsPageLoadTests` times the data
grid page from a nav click to its first demo, once with demos mounting as they near the view and once with every demo
mounted, as the page did before, and fails unless the first takes under half as long as the second. Locally the page
took 4.5 to 6.2 seconds with every demo and 0.75 to 1.8 without, so the check has room for a slow runner, and it
compares two times taken beside each other rather than one against a fixed number. Each run writes both times to the
test output.

The rest of the page comes from the entry's other slots. `Api`, `WhenToUse`, `Related`, `Accessibility`, `Blocks`,
`Target`, `Modes` and `BeforeInteractive` are required. So is `AppDuties`, except on a field's page, which gets the
shared duty; a layout piece's says "Nothing" and why. Every other slot is optional, and an empty one renders
nothing. "On this page" lists every H2 section, except Notes and limitations when it's empty, and shows the sections of
the group in view. On a page narrower than 80rem it folds into a bar that stays under the header, unless the screen is
under 30rem tall, too short to spare the room. The H3s under Usage, Accessibility and Testing have ids of their own, such
as `#keyboard` and `#whole-test`, for linking. The page shows the slots in this order:

| Slot | Shown under | Holds |
| --- | --- | --- |
| `Sections`, the first | Its own heading | The most common use, with its demo |
| `WhenToUse`, `WhenNotToUse` | Usage | When it fits, and which look-alike to use instead, linked |
| `Sections`, the rest | A heading each, under its group's when the entry has `Groups` | One feature each, with its demo |
| `Pattern` | Accessibility | The WAI-ARIA Authoring Practices pattern it follows, by name and URL |
| `NoPattern` | Accessibility | Why no Authoring Practices pattern fits, for a component whose role usually has one |
| `Keyboard` | Accessibility: Keyboard | Keys per action, grouped by `When` |
| `RightToLeftKeys` | Accessibility: under the keyboard table, or after the accessibility notes when there is none | Keys that swap in RTL |
| `Labeling` | Accessibility: Labeling | How it and each of its parts get their accessible names |
| `Announcements` | Accessibility: What screen readers announce | What is said on focus, change, error and updates |
| `Accessibility` | Accessibility: What the component does | Its roles, states and behavior for assistive technology |
| `AppDuties` | Accessibility: What your app must do | What the app must still give or do |
| `BeforeInteractive` | Accessibility: Before the page is interactive | What renders, works and posts then |
| `Modes` | Accessibility: Before the page is interactive, and Getting Started's render modes table | How much works on a static page, and on a prerendered one before it turns interactive |
| `Notes` | Notes and limitations | Behavior, limitations and known issues; a `Pitfall` shows as a warning |
| `Telemetry`, `Blocks` | Their own sections | Counts and styles |
| `Target`, `Ready`, `DataParts` | Testing: Finding it | Its role and name, the element marked ready, and its parts |
| `Scenario` | Testing: A whole test | A whole test of one of the page's examples, in bUnit, Playwright or both, in tabs |
| `TestingTips` | Testing: Tips | Short items, each a sentence or two that stands alone |
| `Related` | Related | Catalog names of related components, linked with their summaries |

A field's page adds the shared `AriaLabel` advice to Labeling, the shared name-and-messages duty to What your app must
do, and the focus events to Notes. Catalog text shows text between backticks as code, and `[text](components/name)`
links to a component's page, or `[text](guides/name)` to a guide's; a test checks that every such link, and every
`Related` name, reaches a page in the catalogs.

Catalog text can also hold paragraphs, bullet lists and tables, marked by line inside the C# string:

- `\n\n`, a blank line, starts a new paragraph; a single `\n` between text lines is only a space.
- A line that starts with `- ` is a bullet. A lead-in line such as `From code:` can sit right above the list. Each
  bullet is one line, and lists don't nest.
- A line that starts with `|` is a table row, with its cells between pipes. The first row heads the table, and there is
  no `| --- |` line under it. Every row has as many cells as the first, and a test checks that. A pipe inside
  backticks is part of the code.
- Code in backticks and links work inside all of them.

```csharp
new("pop-out", "Browser windows", "`AllowPopOut` adds Open in new window to each panel's menus.\n\n"
    + "| When | What happens |\n"
    + "| The panel's browser window closes | The panel comes back to where it was. |\n"
    + "| The browser refuses to open the window | The panel stays where it was. |\n\n"
    + "From code:\n"
    + "- `PoppedOut` lists the panels that are away.\n"
    + "- `ReturnAsync` brings a panel back.",
    typeof(DockManagerPopOutExample)),
```

A section's text and each item of a page's lists, such as a note or a tip, can hold structure. The summary,
`NoPattern`, `RightToLeftKeys`, a keyboard row's action and `When`, a scenario's sentence and a part's description
can't: they render inside a sentence or as plain text, so a test keeps each on one line.

### The test a page shows

A component page's Testing section shows a whole test of one of the page's examples, in bUnit and in Playwright when
both can check it, so a reader sees the helpers do a real job before reading the tips. The code on the page is the body
of a test the suites run:

- The bUnit test is the one test in `tests/Trailblazor.Tests/Docs/Scenarios/<Name>ScenarioTests.cs`, and the Playwright
  test the one in `tests/Trailblazor.BrowserTests/Scenarios/<Name>ScenarioTests.cs`, where `<Name>` is the page's
  catalog name in Pascal case, such as `DataGridScenarioTests` for `data-grid`. The bUnit test renders the example's
  component, and the Playwright test opens `/examples/<name>/<section>`, which shows that one example.
- `Scenario = new("<section>", "it ...")` in the page's catalog entry names the example's section and says in a
  sentence what the test does. The sentence follows "The test covers the example under ...:" on the page.
- Test a task a user of an app would do, such as filling in, choosing, saving or checking, along with what the app
  shows in response. Drive it through `cut.Tb()` and `page.Tb()`, with the same steps in both packages, and assert on
  what a user would see. Keep comments to what a reader new to the helpers needs.
- A bUnit test may also check what the example counted under its `TelemetryName`, with `this.CollectTelemetry()`,
  since Playwright can't see the counts. Its scenario sentence then says that check is in bUnit alone.
- A component with no helper of its own, such as a table or a progress bar, is read by role, or by `data-part` where a
  role can't reach, in Playwright and by its markup in bUnit, as an app's tests would. Set `WithoutHelpers = true` on
  its scenario, and the page says so.
- Some components can be checked in only one package: back to top scrolls a page, which only a browser does. Such a
  page shows the one test. Set
  `Only = ScenarioPackage.Playwright` or `Only = ScenarioPackage.Bunit` on its scenario, leave out the other
  package's file, and add a sentence to the scenario saying why the test is in one package alone.
- The page shows only the test's body, so the body has to read well alone: the bUnit class is a `BunitContext` that
  calls `this.AddTrailblazor()`, and each file holds one test.
- A new page ships with its scenario. Only a page with nothing for a user to do or a test to check, such as a
  spacer's, needs none; `TestScenarioTests` lists those pages, and fails for any other page without one.

## Docs checklist

A docs reviewer reads the component's page and API page against this list before the issue closes. Tick an item, or
mark it "n/a" with a reason (a layout component has no keys, for example).

### Overview

- [ ] The summary says in one sentence what the component is for, in words a reader without the code would follow.
- [ ] **When to use** and **When not to use** are stated. Each look-alike component is named and linked with the
      reason to pick it instead ("Use an autocomplete when ..."), and related components are linked.

### Examples

- [ ] Each feature has its own section: a heading, a sentence or two on what it does and when to use it, and a demo
      of that feature alone. No section stacks unrelated demos.
- [ ] If a component offers controls (`ExampleSection.Controls`), they're in its first section and cover its main
      parameters.
- [ ] The first section works as the page's opening: the component's most common use, or its controls. The page's
      `Summary` says what the component does.
- [ ] What to try in a demo, and any caveat that would trip up someone who read no further, is in the section's first
      paragraph, which shows above the demo.
- [ ] On a page with `Groups`, each section is in the group a reader would look in, and each group's sentence is true of
      all its sections.
- [ ] Every main parameter (the ones a typical app sets) is used in at least one section, and every parameter whose
      effect isn't obvious from its name has a demo.
- [ ] The edge cases that apply are shown, not only described: empty, loading, error or failed load, invalid, disabled,
      read-only, long content (a long label, value or option wrapping or truncating), and many items.
- [ ] An input shows its invalid state without the reader having to trigger it, and a readout shows the bound value
      (its type, and what clearing gives).
- [ ] At least one section shows the component in a realistic composition (in a form, a dialog, a toolbar or beside
      the components it's used with).
- [ ] Example code is what a reader should copy: no `data-testid`, no outputs only tests read, layout through `TbStack`,
      `TbGrid` or `tb-*` classes rather than inline styles, and every field labeled. Labels and messages are realistic.
- [ ] Text that refers to a demo names its section.
- [ ] Nothing inside an example takes the reader to another docs page: its links stay on its own page, and
      cross-references go in the page's prose.

### API

- [ ] Every public parameter, event, content slot and method has a description that says what it does, not just its
      type, and states the unit, range or format where one applies.
- [ ] Enum values and defaults are visible, and required parameters are marked.
- [ ] A component made of parts has an anatomy showing how the parts nest, and each `data-part` is described.

### Accessibility

- [ ] Every key the component handles is in a keyboard table, by mode or state where they differ, with keys that swap
      in right-to-left layouts noted.
- [ ] Labeling says how the component gets its accessible name, what happens without one, and when a hidden label
      (`AriaLabel`) is acceptable.
- [ ] What screen readers announce is stated: on focus, on change, on error and for live updates.
- [ ] What the app must still do (name it, choose heading levels, return focus, word messages) is listed apart from
      what the component does, or says "Nothing" and why for a layout piece, and the WAI-ARIA pattern it follows is
      linked, or `NoPattern` says why none fits. A test requires the duties on every page.
- [ ] Forced colors, reduced motion and touch or single-pointer alternatives are covered where they apply.
- [ ] The page says what renders before it's interactive, what already works then, and what a static form posts.
- [ ] The Accessibility section holds only accessibility: feature behavior, styling and caveats are in their sections
      or in Notes.

### Testing, telemetry and styling

- [ ] Testing gives the role-based locator, the `Trailblazor.Testing` helpers for bUnit and Playwright where they
      exist, and any wait the component needs, as short items rather than one paragraph. `ReadyWaitTests` fails for a
      tip or guide sample that acts with Playwright's own methods before it shows a wait.
- [ ] Testing shows a whole test of one of the page's examples in bUnit and in Playwright (`Scenario`), or in the one
      package that can check it (`Only`): a task a user would do, driven through the helpers where the component has
      them, with the same steps in both when there are two and assertions on what the user sees.
- [ ] Telemetry says what a `TelemetryName` makes the component count and when, and that values are never recorded.
- [ ] Design tokens list what the component reads, and the page says how to restyle one instance (the `Classes`
      parameter, parts and state attributes) or links to where that is explained.

### Writing

The [editorial guidelines](#editorial-guidelines) say how each kind of passage should read.

- [ ] American English, short sentences, one idea per note, and no bullet longer than about four lines.
- [ ] A section or note leads with one or two sentences that say what most readers need.
- [ ] A paragraph keeps to 80 words. Separate behaviors are bullets, one fact each, and edge cases go into a
      "Details:" list or a section of their own.
- [ ] Facts that share a shape, such as "when X happens, the component does Y", are a table.
- [ ] Completeness goes into structure, never into a longer paragraph. `CatalogTextTests` fails on any paragraph,
      bullet or table cell over 80 words on a component page.
- [ ] Terms, section names and order match the other component pages; no time-bound wording ("for now", "currently").
- [ ] Every statement matches the code: parameter names, defaults, keys and announcements were checked against the
      component and its tests, and every demo and link works on a phone at 390 px and in both themes.

## Editorial guidelines

These guidelines apply to the guides, the catalog's text and the homepage alike. A reader should find a working example,
learn what happens by default and look up an exception without reading the whole page.

- **Introductions** say in one or two sentences what the thing does and when someone needs it. They make no claims, such
  as "powerful" or "easy".
- **Headings** name the task or the thing in words a .NET developer would search for, in sentence case: "Truncating long
  text", not "Cutting off long text". Keep the id when a heading changes, so links to it still work.
- **Steps** come in the order someone does them, one action each, and end with how to check that they worked. Optional
  settings and troubleshooting follow the steps.
- **Comparison tables** fit a choice that changes two or more outcomes, such as the ways to disable a button: a sentence
  that says what is compared, then a row for each option.
- **Exceptions** come right after the rule they belong to, usually as bullets, each starting with its condition.
- **Warnings** use a warning callout, or a `Pitfall` note in the catalog, and only for something that costs the
  reader if missed: lost data, a security hole, or something that fails or looks wrong without saying why. Anything less
  is an ordinary sentence.
- **Paragraphs** hold one rule each. Split one that holds several, however short it is.

A guide's H2s are `DocsHeading`s, listed in the same order in its contents; its H3s are `TbText`. Say everything a reader
needs once, in the place they would look, and link to it from elsewhere.

## API names

The same idea gets the same name on every component.

- A `RenderFragment<T>` parameter is named for what it draws and ends in `Template`, such as `ItemTemplate`,
  `CellTemplate` and `DayTemplate`. `TbVirtualList`'s `ChildContent` and `Placeholder` keep their names, since they
  mirror `Virtualize`. `Trigger` on the menu, popover and popconfirm keeps its name too, since its context hands over
  the attributes for the element that opens the popup. `TbBackToTop`'s `ChildContent` keeps its name as well, since it
  is the app's whole button and its context is the action that goes back to the top. `TbAsyncContent`'s,
  `TbDataGrid`'s and `TbScheduler`'s `FailedContent` keep their names, since they take the failure message's place, as
  `EmptyContent` does for the empty one, and their context is the failure and a retry.
- A slot before or after a component's main content, such as an icon in a button or a unit in a field, is `Start` or
  `End`.
- The current item is `ActiveIndex` when it is a position, as on the carousel, tabs, ribbon, lightbox and tour, and
  `ActiveKey` when it is a key, as on the tabs, stepper, ribbon and table of contents.
- A component that lays its items in a column unless told otherwise, such as the stack and the radio and checkbox
  groups, takes `Row`. One that lays them in a row unless told otherwise, such as the toolbar, tabs, stepper, splitter
  and button and toggle groups, takes `Vertical`, and so does the divider, whose line runs across unless told otherwise.
  The flag always names the direction that isn't the default. The tabs also take `Placement`, the enum the popups
  use, since their list can sit on any side of their panels; their `Vertical` stays as shorthand for `Start`.
- A function that says at once how each item of a list or tree shows or behaves starts with `Item`, such as
  `ItemText`, `ItemDisabled`, `ItemMovable` and `ItemSelectable`. `HasChildren` and a tree's `Filter` keep their names,
  since they ask about the data rather than how an item shows, and a calendar's `IsDateDisabled` asks about a date, not
  an item. An asynchronous check starts with `Can`: the sortable, kanban, tree view and data grid all ask `CanMove`
  before a move and raise `OnMove` after it.
- The testing drivers read and act with one vocabulary, the same in both packages. A yes-or-no read starts with `Is`,
  such as `IsDisabled` and `IsOpenAsync()`, and `DriverParityTests` fails for one that doesn't. The current item's
  position is `ActiveIndex`, as on the carousel, lightbox and tour drivers. A field's typed value is `Value` and the
  text it shows is `Text`, as on the number field. A name that does something, such as the number field's
  `StepAsync(count)`, is never also a read. A read of the chosen items is named for the ARIA state it reads, which
  screen readers announce and role queries match: `Selected` for `aria-selected`, as on the select, list box, tabs and
  grid; `Checked` for a checked radio or checkbox, as on the radio and checkbox groups; `Pressed` for `aria-pressed`,
  as on the toggle group; and `Current` for `aria-current`, as on the stepper, breadcrumbs and nav menu. A read of a
  named list keeps the list's name, as the transfer list's `Chosen` does, and `OptionInfo.Chosen` keeps its word
  because it covers selected and checked options alike.
- A component with two or more built-in strings takes them as a `Labels` record, such as `PaginationLabels`, whose
  members are null by default. The accessible name of its landmark or group is still set by `AriaLabel`, not by
  `Labels`. `LabelsRuleTests` reads the files of each component, its base classes and the internal parts it renders,
  and fails for a component that reads two or more built-in strings and has no `Labels` parameter, apart from the
  exceptions it lists with their reasons. It also fails for a component with a `Labels` record that reads a string
  the record doesn't word, apart from the app-wide strings and the components it lists with their reasons.

## Breaking changes

From 1.0, Trailblazor follows [Semantic Versioning](https://semver.org/): a patch release fixes bugs, a minor release
adds to the API, and only a major release breaks it. Until 1.0, any release may break it, and the CHANGELOG lists each
break. Fixes ship in a patch of the latest minor release; older ones aren't patched.

- A public name that a minor release renames or replaces stays, from that minor release until the next major one, as
  an `[Obsolete]` member whose message names its replacement, and a renamed one forwards to the new name. It's removed
  no earlier than the next major release, which lists it under "Renamed and removed" in `CHANGELOG.md`, and a renamed
  parameter also goes in the analyzer's rename map.
- These count as API as much as the C# names do: each documented `data-part` name, id and state attribute; every custom
  property `TbTokens` lists and the `tb.*` cascade layer names; the `Trailblazor` meter and activity source, each
  instrument's name and unit, and its tags' names and values; and the analyzer's rule ids and what each reports.
- Anything else can change in a minor release: the elements around a part, class names, custom properties starting
  with `--_tb-`, the default look, and log and exception text. A change an app might notice still gets a line under
  "Markup and behavior" in `CHANGELOG.md`.

## The app template

`src/Trailblazor.Templates` packs the `trailblazor-app` template for `dotnet new`. The template's files are under its
`content` folder and aren't compiled with the solution. Its `--interactivity`, `--tests` and `--telemetry` options set
an app up as Getting Started, the Testing guide and the Telemetry guide show, so when the setup in one of those guides
changes, change the template to match, and keep Getting Started's "Start from the template" in step with what the
template gives. A generated app references the Trailblazor packages at the template package's own version, which the
pack writes into the packed `template.json` in place of `PACKAGE_VERSION`.

CI's `templates` job runs `src/Trailblazor.Templates/check-templates.sh`. It packs every package, installs the
templates in a hive of their own, creates an app with `--tests`, one with `--interactivity WebAssembly --tests` and
one with `--interactivity Auto --tests --telemetry`, builds each with warnings as errors against the packed packages,
installs Chromium, and runs the generated bUnit and Playwright tests. It then publishes each app with
`Trailblazor.PdfViewer` added, and fails if a stylesheet or script of the packages isn't served compressed at its
fingerprinted URL, which only happens to files from a package, not from a project reference. To run the check locally,
run `bash src/Trailblazor.Templates/check-templates.sh` from the repository root, with Python installed, in Git Bash on
Windows, where Windows PowerShell installs the browser if `pwsh` isn't installed. It works in
`$TMPDIR/trailblazor-templates` (`/tmp` when that isn't set), outside the repository so its build settings don't reach
the apps, and keeps the apps there to look at or run. The browser goes in an `ms-playwright` folder there
too, since an install into the shared folder removes browsers that other projects' Playwright versions still use.

## .NET 11

The packages are built for .NET 10, and an app on .NET 11 uses the same ones. CI's `dotnet11` job builds the bUnit test
projects, and the packages they use, with the .NET 11 SDK and runs those tests on .NET 11. To do the same with that SDK
installed beside the .NET 10 one, set `version` in `global.json` to `11.0.100` without committing it, then run
`dotnet test --project tests/Trailblazor.Tests -p:TestDotNet11=true`. The property moves every project under `tests` to
.NET 11, so with `--project tests/Trailblazor.BrowserTests` it runs the browser tests there. Of those, CI runs only
`StaticFormChecksTests`, for the checks Blazor's script makes on .NET 11 alone.

## Download size budgets

CI's `sizes` job runs `tests/Trailblazor.TrimmedApp/check-sizes.sh`. It publishes the trimmed test app in Release and
measures what Trailblazor adds to its download: `Trailblazor.wasm` after trimming, and the gzipped stylesheets and
scripts. The sizes go in the run's summary, and any over its budget fails the run. Run `bash
tests/Trailblazor.TrimmedApp/check-sizes.sh` from the repository root to check locally.

The stylesheet budget is for `trailblazor.css`, which every page loads. The data grid, charts, dock manager, rich text
editor, scheduler and tabs keep their styles in stylesheets of their own, such as `data-grid.css`, which each links
through `StylesheetLink` as it renders, so only the pages that show one load it. The check lists each of those files and
budgets them together. `trailblazor.bundle.css`, which the build writes from `trailblazor.css` and those files for apps
that set `BundleStyles`, repeats them and isn't counted.

When the stylesheet was split (#799), `trailblazor.css` came to about 67,900 bytes gzipped and the five together to about
22,800, where the one stylesheet had been about 85,600. The rich text editor's page view and print styles (#869) added
about 440 bytes, taking the five from about 23,900 to about 24,300 and their budget from 24,000 to 25,500. Moving the
scheduler's styles to `scheduler.css` (#1005) took `trailblazor.css` from about 76,800 to about 73,200 and its budget from
80,300 to 76,900, and the components' own stylesheets together from about 24,400 to about 29,000 and their budget from
25,500 to 30,500. Small additions to several of them, most lately the data grid's cut text (#1217), took them to about
30,500 and their budget to 32,000. Small additions across many components, most lately the busy button and calendar
layouts (#1204, #1205), took `trailblazor.css` to about 78,000 and its budget to 82,000. The wrapped rail labels and
the space kept clear of floating buttons (#1243), more component tokens (#1244) and the styles for a device that asks for
more contrast (#1249) took it to about 82,400 and its budget to 86,500. A Windows checkout with CRLF line endings
measures about 400 bytes more for it than CI does.

A component whose styles grow past a few kilobytes gzipped and that most pages don't show can move to a stylesheet of its
own the same way:

- Put its rules in the `tb.components` layer of the new file, after the same `@layer` order line the others start with,
  starting with a rule that sets the component's root to `opacity: 1`, which undoes `trailblazor.css`'s.
- Render `@StylesheetLink.For("<name>")` ahead of the component's content.
- List the file in `BundledStylesheet` in `Trailblazor.csproj`, in alphabetical order after `trailblazor.css`, since the
  bundle's test expects that order, and in `components` in `check-sizes.sh`.
- Add the component's root class to the opacity rule at the top of `trailblazor.css`'s components layer, which hides it
  until its stylesheet applies.
- Add a row for it to the bUnit `Component_ShouldLinkItsOwnStylesheetBeforeItsContent_WhenRendered`, add the file to
  `OwnStylesheet()` in `StylesheetLinkBrowserTests`, give the component's behavior checklist a `## Styles` line, and
  update the docs that name or count these components: Getting Started's stylesheet paragraphs, the Troubleshooting
  heading on components that stay invisible, and the `BundleStyles` XML doc.

The budgets at the top of the script sit about 5% above the sizes when they were last set, except `Trailblazor.wasm`'s,
which sits about 1% above: 5% of its 1.5 MB would let a jump of about 75 KB through. A change that goes over a budget
either gets smaller or raises the budget in the same commit, with the reason given in its review: new features earn
their bytes, but a jump nobody can explain is a bug. When raising a budget, set it about 5% above the new size, or 1%
for `Trailblazor.wasm`, so the next small addition still fits and a big one still fails. Turning off the moves `CanMove`
refuses in the grid's and sortable's menus (#999) took `Trailblazor.wasm` from 1,527,061 to 1,528,597 bytes, past its
budget of 1,527,300, and the budget went to 1,540,000. The form's `ShowErrorsAsync` (#1032), the warning about unknown
attributes (#1034) and the rest of the changes from the rc.2 port report (#1065) took it from 1,529,109 to 1,543,957,
and the budget to 1,559,400. Checking a form's fields as the user leaves them (#1048), `TbButton.AvailableAt` (#1050),
toolbar toggles (#1051), the dialog changes (#1052) and error tooltips (#1053) took it to 1,561,365, and the budget to
1,577,000. The warning about misspelled tokens (#1063), whose list of token names is about 2,100 bytes gzipped, took the
gzipped scripts to 337,105 bytes, past their budget of 336,700, and the budget went to 354,000. The changes since,
most lately the failed-load states (#1150), the query builder's read-only and missing-field states (#1151) and the
stepper's `KeepAlive` (#1152), took `Trailblazor.wasm` to 1,586,965 bytes, and the budget to 1,603,000. The property
grid's checks and its editors for more types (#1181), with smaller changes beside them, took it from 1,599,765 to
1,654,037 bytes, since an app with a property grid now keeps `TbDurationField` too, and the budget to 1,671,000. About a
dozen features after it, such as pagination's page sizes (#1182), a card's `OnClick` (#1183) and the date pickers'
presets (#1194), took it to 1,671,445 bytes, and the budget to 1,688,000. Waiting for .NET 11's async data annotations in
forms (#1113) and in the property and data grids (#1232) took it from 1,679,125 to 1,711,381 bytes, since every check on
the way to a save is async now, and the budget to 1,728,000. Checking static forms in the browser on .NET 11 (#1234),
menus on the scheduler's empty slots (#1239), working on when a script can't load (#1240) and reading digits of any
script (#1242) took it to 1,734,421 bytes, and the budget to 1,752,000. Small additions to many scripts, most lately the
mention search's wait and messages (#1177), took the gzipped scripts to about 354,200 bytes, and their budget to
372,000. The changes since, most lately letting go of the old circuit's scripts when Blazor resumes a page (#1233), took
them to about 370,000 bytes, and the budget to 389,000. A Windows checkout measures about 2,300 bytes more for the
scripts than CI does.

## Scrolling a large grid

Only a browser shows what scrolling costs, so `GridManyRowsTests` opens the data grid's 100,000-row example in each
browser and scrolls it from the first row to the last in 50 steps, waiting at each step until rows are drawn across the
middle of the box. It fails when the table holds more than 100 rows at any of the steps, which means the grid drew more
than the rows around the view, or when the scroll takes 15 seconds or more. Locally the scroll took 1.7 to 3.2 seconds,
on the server and in WebAssembly, even with other browser tests running beside it, so the limit gives a slow runner
about five times the room. A grid that drew 2,000 rows a step took 16.5 seconds, so the limit still catches that. A
change that takes the scroll past the limit is treated like a size over budget: find the cost, or raise the limit in
the same commit with the reason. Each run writes its time to the test output, so a margin that's shrinking shows
before it fails.

`SchedulerTimelinePerformanceTests` opens a month's timeline of 1,000 resources in Chromium, on the server over a slow
link and in WebAssembly. It scrolls down and across in 40 steps, 100 ms apart, and fails when one task keeps the page
from answering for more than 200 ms.

The goal is no task over 50 ms, which the browser counts as long. Locally the longest took 25 to 41 ms, but CI's runner
is slower and took up to 121 ms, so the limit gives it room. A timeline that drew every column ran tasks of 470 ms in
WebAssembly locally, and CI's runner is slower still, so the limit catches that. Each run writes its long tasks to the
test output. A change past the limit is treated like a size over budget: find the cost, or raise the limit in the same
commit with the reason.

## Benchmarks

`tests/Trailblazor.Benchmarks` uses BenchmarkDotNet to time the library's work that needs no browser and to report the
memory each operation allocates. It isn't a test project, so `dotnet test` skips it, and CI builds it but never runs it:
no result is checked. Run it by hand in Release before and after a change that may cost time, on the same machine, and
compare the two:

```shell
dotnet run -c Release --project tests/Trailblazor.Benchmarks -- --filter "*"
```

A pattern such as `--filter "*GridItems*"` runs one class, and `--job Short` gives rougher numbers sooner. The results
go to `BenchmarkDotNet.Artifacts`, which git ignores. The data is generated from a fixed seed, so every run measures
the same rows.

- `ClosedPopupBenchmarks`: a form of 50 closed fields of one kind, a date picker, date-time picker, date range picker or
  tree select, with a form of 50 text fields to compare. It prints each form's element count and script calls to the
  run's log, to show what the popups nobody has opened cost.
- `FormBenchmarks`: a form of 40 fields across four tabs, all rendered at once as `RenderAllPanels` does in a dialog.
  It runs with text fields only and with three selects on each tab (one of 200 options, two of 20), renders each form
  statically and in bUnit, and prints its element count to the run's log, to show what the options of closed selects
  cost.
- `GridItemsBenchmarks`: a data grid given 100,000 rows as `Items` renders a page of 50 with no sort, filter or search
  (`FirstPage`, the baseline), `Sorted` by text, `Filtered` by a Contains filter, `Searched` for text and `Grouped` by a
  column. The grid does that work over every row in .NET on each change, so each case's difference from the baseline is
  its cost.
- `GridRequestBenchmarks`: `GridRequest.ToResultAsync` sorting, filtering and paging 100,000 rows held in memory, as
  a `DataProvider` over such rows runs it.
- `RenderBenchmarks`: a data grid of 1,000 and of 10,000 rows rendered whole, without paging or virtualization, and a
  tree view of as many items, arranged from a flat list by `ParentKeySelector` and rendered with every item open.
  `GridWithHandles`, `TreeWithHandles` and `Sortable` render as many rows with move handles.
- `SelectFilterBenchmarks`: one keystroke in the filter of a select with 100,000 options, for a query most options
  match and for one few match. A select with more than 100 options filters them in .NET and renders the rows in view.
- `TreeRefreshBenchmarks`: `RefreshAsync` on a tree view of 3,000 rows after one changed, with a `RowVersion` and
  without one.
- `TelemetryBenchmarks`: one count of a control's use, with nothing listening and with a listener that takes every
  measurement.

`Grid` and `Tree` render as a static page does, and the benchmarks with move handles as an interactive page's first
render does. Both write HTML with Blazor's own renderer, so their times include that but none of the browser's work,
which `GridManyRowsTests` covers. `ClosedPopupBenchmarks`, `SelectFilterBenchmarks` and `TreeRefreshBenchmarks` render
in bUnit, as on an interactive page. bUnit writes the whole form's markup again after each later render, so a field that
renders twice, such as a date range picker, looks more expensive there than it is. `FormBenchmarks` renders both ways: a
static render keeps a native `<select>` with every option, which a page without scripts needs, while the interactive
render is the dialog's case.

## Translations

`src/Trailblazor/Localization/Translations` holds a `Strings.<language>.resx` for each language Trailblazor ships,
keyed by the `TbStrings` constants. `TranslationFilesTests` checks that each file has every key and no key `TbStrings`
lacks, that each text keeps its English text's placeholders, and that its plural forms are ones its language uses.
The translations are machine-assisted, and each file's header says so until a native speaker has reviewed it.

- **A new key** ships in English. Add it to `TbStrings`, then add it to every file: translated if you can, or else
  with the English text and `<comment>Untranslated</comment>`, so the language reads English for that key and
  `grep -l Untranslated` lists what a translator still has to do. A test fails when an entry marked untranslated no
  longer holds the English text, so changing the English text means updating those copies too. When you change the
  English text of a translated key, change each translation too, or mark it untranslated with the new text.
- **Plural forms.** A key asked for through `ITbLocalizer.Plural` with a one-form (`TbStrings.OneFormOf`) reads it
  for 1; a key without one, such as `TransferList.Moved`, reads its `#one` form, as for any other count. Otherwise the
  localizer reads the form named for the count's CLDR category, such as `FileUpload.Chosen#few`, and the key's own text
  when the file has no such form or the category is `Other`. Add a form only for a category the
  language's rule in `TbPluralRules` gives, such as `#one` in French, which uses it for 0.
- **A correction** is an edit to the value. When a native speaker has reviewed a whole file, take "Machine-assisted"
  out of its header and out of the localization guide.
- **A new language:**
  1. If `TbPluralRules.CategoryOf` doesn't have the language's rule, add it from the CLDR plural rules for whole
     numbers, with cases in `TbPluralRulesTests`, and name the language in `TbPluralRules`'s summary and the
     localization guide's Plurals section. Any language without a rule takes English's.
  2. Add `Strings.<language>.resx`, named for the language's neutral culture, such as `pt` or `zh-Hans`, with every
     key translated and its placeholders kept, plus the forms its rule needs for each key whose `TbStrings` summary
     says it's asked for through `Plural`. Mark it machine-assisted in its header until it's reviewed.
  3. Add the language to `TbResourceLocalizer.Languages`, the localization guide's list, `src/Trailblazor/README.md` and
     the CHANGELOG.

## The PDF viewer's script

`Trailblazor.PdfViewer` is a side package: nothing in `Trailblazor` or the core testing packages references it. Its
script is TypeScript in `src/pdf-viewer-core`, bundled with esbuild and unit tested with Vitest, unlike the library's
plain JavaScript modules. What it builds is committed in `src/Trailblazor.PdfViewer/wwwroot`: the bundle, its
stylesheet and source map, and the pdf.js files the package ships, with `THIRD-PARTY-NOTICES.md` written from them. So
`dotnet build` and the .NET tests need no Node, and only a change to the script does.

- Install Node 24, then run `npm ci` in `src/pdf-viewer-core`.
- After changing the script, run `npm run build` and commit what it changes. CI fails when a fresh build differs from
  what's committed.
- `npm run typecheck`, `npm test` (Vitest) and the browser suite run the script's own suites; CI runs them in the
  `pdf-viewer-script` job. Its weekly run gives the browser suite as `npx playwright test --project=chromium
  --project=chromium-dpr2 --project=forced-colors --project=firefox --project=webkit`. A bare `npx playwright test`
  also ends with the performance project, whose budgets CI leaves out; `npm run test:performance` runs it alone.
- pdf.js is pinned to one exact version in `package.json`, and `package-lock.json` holds its hash. The build refuses
  any other version, and fails if a file it ships isn't in the notices or its license looks copyleft. pdf.js's
  sandbox and QuickJS never ship, nor do its standard fonts other than Symbol and ZapfDingbats. The build also takes
  the names of the Liberation Sans fonts out of the worker, and fails when it doesn't find all four.
- The browser suite has render goldens for the fixtures' pages, one per browser. They must come from CI's Ubuntu 24.04
  runner, so they run only on CI, in jobs that set `PDF_GOLDENS`, as the `pdf-viewer-script` job does. A change that
  alters how pages look takes new goldens from the **PDF viewer goldens** workflow, run on its branch.
- The **pdf.js update** workflow tries the latest pdf.js release once a month, and fails when it's newer than the one
  the viewer pins, with the results in its summary and a patch to download. CI's weekly run fails on an advisory for
  pdf.js. `docs/pdf-viewer/pdfjs-updates.md` covers the goldens, their tolerances and how to take an update.
- `npm run fixtures` writes the PDFs in `tests/PdfViewerFixtures` and their `manifest.json`.
- Both of the viewer's browser suites, Playwright Test in `src/pdf-viewer-core` and
  `tests/Trailblazor.PdfViewer.BrowserTests`, run without retries, and CI's `rerun-failed.sh` leaves them alone.
- The DOM hooks, element methods and events are the test contract in `docs/pdf-viewer/test-contract.md`; a change to
  one updates it, `testing.md` where the kit changes, and the CHANGELOG.
- `TRAILBLAZOR_RENDER_MODE=webassembly` or `auto` runs the viewer's test host page in that mode, as CI's weekly legs
  do. A test that needs the server skips itself with `Assert.SkipUnless(TestHostFixture.OnServer, ...)`.
- The viewer's suite doesn't read `TRAILBLAZOR_POPPED`. A test that needs a dock panel's window opens the test host's
  `/popped` page, which takes the same query options as `/` and holds the viewer in a panel that can pop out.
- `TRAILBLAZOR_CSP=strict` sends the library's strict policy plus `worker-src 'self'`. CI's weekly run uses it in
  Chromium, where `PolicyWatch` fails a test on any violation.
- The viewer counts itself with a `TelemetryName`, and `BehaviorChecklistTests` checks its checklist,
  `docs/behavior/pdf-viewer.md`. `TelemetryVocabularyTests` scans the viewer's actions with the core's against
  `TelemetryCatalog`, and `PdfViewerLogTests` checks its log events there. `TelemetryContractTests` and
  `TelemetryUseContractTests` look only at the core's components, so they don't check the viewer.
- The Definition of done's script rules hold for the viewer through its own tests, since it can't use the core's
  internals. `TbPdfViewerFailureTests` checks that each notification from the script hands the app's failure to the
  renderer. `ScriptWindowsTests` checks that the script asks its element for its window, through `windowOf` in
  `windows.ts`, and `KitParityTests` that each member of one testing kit has its twin in the other or a reason it has
  none.

## Releasing

All twelve packages share one version, which MinVer reads from the latest `v*` tag, and each depends on the exact version
of the others it uses, since some read each other's internals. Before tagging, move the entries in each
`PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt` and the analyzer's `AnalyzerReleases.Unshipped.md` entries into
`AnalyzerReleases.Shipped.md` under the new version, and put the CHANGELOG's Unreleased lists under it too. A
prerelease such as `1.0.0-rc.1` skips two of these steps. Analyzer release tracking takes only plain versions such as
`1.2.0`, so the analyzer entries wait for the next plain version. The CHANGELOG's lists stay under Unreleased, its
intro names the last date the prerelease holds, and entries added after the tag start on the next date. Tag a commit
on main whose CI run passed, since the Release workflow runs no tests. Pushing a tag such as `v1.2.3` runs the
Release workflow: it packs each package with package validation and uploads the packages and their symbol packages
as an artifact of the run. Its publish job then signs in to nuget.org through trusted publishing and pushes them, so no
API key is stored. That job runs in the `release` environment, which holds the nuget.org user name in its `NUGET_USER`
secret. nuget.org's trusted publishing policy names the repository, `release.yml` and that environment. Starting the
workflow by hand packs the packages only, as a dry run.

Each package packs the `README.md` beside its project as its nuget.org page: what it's for, the packages it goes
with, its install and setup lines, and its docs page. A new package needs one. The packages link to trailblazor.dev,
not to the repository. Their symbols embed the sources instead of using Source Link, which would point debuggers at
the repository, so debugging into a package still shows its code.

From 1.0, package validation also compares each package with the last stable release of the same major version,
which the workflow finds from the `v*` tags and sets as `PackageValidationBaselineVersion`, so a break to shipped API
fails the pack. Run the dry run before tagging a minor or patch release to catch a break early. A new major version,
and any version before 1.0, is compared with nothing. A package that has no release yet sets
`DisablePackageBaselineValidation` to `true` in its project until its first release, since there is nothing to
download.
