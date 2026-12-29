using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Every docs example must have zero WCAG 2.2 AA violations, in both themes and every engine.
public class AxeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    internal static readonly AxeRunOptions WcagAA = new()
    {
        RunOnly = new RunOnlyOptions
        {
            Type = "tag",
            Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"],
        },
    };

    // Best-practice rules that judge a component rather than the docs page around it, so the page's landmark and region
    // rules stay out.
    internal static readonly AxeRunOptions BestPractices = new()
    {
        RunOnly = new RunOnlyOptions
        {
            Type = "rule",
            Values =
            [
                "aria-dialog-name", "aria-treeitem-name", "aria-allowed-role", "presentation-role-conflict",
                "empty-table-header", "tabindex",
            ],
        },
    };

    public static TheoryData<string, string, string> ExamplesInBothThemes => new(
        from browser in AllBrowsers.Names
        from example in ExampleCatalog.All
        from theme in new[] { "light", "dark" }
        select (browser, example.Name, theme));

    [Theory, MemberData(nameof(ExamplesInBothThemes))]
    public async Task Example_ShouldHaveNoAccessibilityViolations_WhenRenderedInTheme(string browser, string example,
        string theme)
    {
        var page = await OpenAsync(browser, $"/examples/{example}");
        await SetThemeAsync(page, theme);
        await GridScriptsReadyAsync(page);

        AssertNoViolations(await page.RunAxe(WcagAA));
        AssertNoViolations(await page.RunAxe(BestPractices));
    }

    // Examples full of states (selection, fills, tones), checked in every palette in chromium alone, since colors don't
    // differ between engines. Graphite, the host's default, is included so the list follows PaletteCatalog. Examples
    // with a popup are also checked open, where their chosen and selected states show.
    private static readonly string[] StatefulExamples =
    [
        "button", "toggle-group", "chip", "alert", "badge", "checkbox", "select", "listbox", "tabs", "data-grid",
        "tree-view", "date-range-picker", "calendar",
    ];

    public static TheoryData<string, string, string> StatefulExamplesInEachPaletteAndTheme => new(
        from example in StatefulExamples
        from palette in PaletteCatalog.All
        from theme in new[] { "light", "dark" }
        select (example, palette.Name, theme));

    [Theory, MemberData(nameof(StatefulExamplesInEachPaletteAndTheme))]
    public async Task Example_ShouldHaveNoAccessibilityViolations_WhenShownInEachPalette(string example, string palette,
        string theme)
    {
        var page = await OpenAsync("chromium", $"/examples/{example}");
        await page.EvaluateAsync("palette => document.documentElement.dataset.tbPalette = palette", palette);
        await SetThemeAsync(page, theme);
        await GridScriptsReadyAsync(page);

        AssertNoViolations(await page.RunAxe(WcagAA));
        if (OpeningsOf(ExampleCatalog.Find(example)!).FirstOrDefault() is { } opening)
        {
            await CheckOpenAsync(page, opening);
        }
    }

    // A segmented control's sliding fill is a pseudo-element, and axe can't see past one drawn as a background.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentText_ShouldPassTheContrastCheck_WhenAxeMeasuresIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        var result = await page.RunAxe(WcagAA);

        static IEnumerable<string> SegmentTexts(IEnumerable<AxeResultItem> rules) => rules
            .Where(rule => rule.Id == "color-contrast").SelectMany(rule => rule.Nodes)
            .Select(node => node.Target.ToString()).Where(target => target.Contains("tb-radio-group__options"));
        Assert.Empty(SegmentTexts(result.Incomplete));
        Assert.Empty(SegmentTexts(result.Violations));
        Assert.NotEmpty(SegmentTexts(result.Passes));
    }

    public static TheoryData<string, string> PillPagesInEveryBrowser => new(
        from browser in AllBrowsers.Names
        from path in new[] { "/tab-variants", "/examples/tabs" }
        select (browser, path));

    // Pill tabs slide a copy of their fill as a pseudo-element too, drawn as a shadow so axe sees the tab's own fill.
    [Theory, MemberData(nameof(PillPagesInEveryBrowser))]
    public async Task PillTabText_ShouldPassTheContrastCheck_WhenAxeMeasuresIt(string browser, string path)
    {
        var page = await OpenAsync(browser, path);
        var lists = page.Locator(".tb-tabs--soft > .tb-tabs__list, .tb-tabs--filled > .tb-tabs__list");
        await Expect(lists.First).ToBeVisibleAsync();

        foreach (var list in await lists.AllAsync())
        {
            var result = await list.RunAxe(WcagAA);
            var name = await list.GetAttributeAsync("aria-label");
            Assert.True(Count(result.Incomplete) == 0, $"{name}: axe couldn't measure a tab's contrast.");
            Assert.True(Count(result.Violations) == 0, $"{name}: a tab's text fails the contrast check.");
            Assert.True(Count(result.Passes) > 0, $"{name}: axe measured no tab's contrast.");
        }

        static int Count(IEnumerable<AxeResultItem> rules) =>
            rules.Where(rule => rule.Id == "color-contrast").Sum(rule => rule.Nodes.Length);
    }

    public static TheoryData<string> AllExamples => new(ExampleCatalog.All.Select(example => example.Name));

    // Compact density shrinks controls toward the 24px target size, so every example is checked in it in chromium, and
    // those with a popup are also checked open.
    [Theory, MemberData(nameof(AllExamples))]
    public async Task Example_ShouldHaveNoAccessibilityViolations_WhenTheDensityIsCompact(string example)
    {
        var page = await OpenAsync("chromium", $"/examples/{example}");
        await page.EvaluateAsync("() => document.documentElement.dataset.tbDensity = 'compact'");
        await WaitForFadesAsync(page);
        await GridScriptsReadyAsync(page);

        AssertNoViolations(await page.RunAxe(WcagAA));
        if (OpeningsOf(ExampleCatalog.Find(example)!).FirstOrDefault() is { } opening)
        {
            await CheckOpenAsync(page, opening);
        }
    }

    // Popups aren't on the page until they open, so examples with one are also checked while open: the popup their
    // target opens, if it has an opener, and each popup listed here.
    internal sealed record Opening(TestTarget Shown, Func<IPage, Task> OpenAsync, bool ByHover = false);

    public static TheoryData<string, string> SelectsInBothThemes => new(
        from name in new[]
        {
            "Notify me about", "Trails to hike", "Route", "Time zone", "Guide", "Permit number", "Huts", "Campsite",
            "Saved trail", "Saved routes", "Start day", "Permit type", "Map style", "Season", "Shelter",
            "Trail by region", "Trails by region", "Rangers on patrol", "Trail tags",
        }
        from theme in new[] { "light", "dark" }
        select (name, theme));

    // Each section whose field opens is checked open, in chromium alone since colors don't differ.
    [Theory, MemberData(nameof(SelectsInBothThemes))]
    public async Task Select_ShouldHaveNoAccessibilityViolations_WhenItsPopupIsOpen(string name, string theme)
    {
        var page = await OpenAsync("chromium", "/examples/select");
        await SetThemeAsync(page, theme);
        var field = page.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });

        await ClickWhenReadyAsync(field);
        await Expect(field).ToHaveAttributeAsync("aria-expanded", "true");
        if (name == "Guide")
        {
            // Its options load as it opens, so axe waits for them rather than checking a list that's about to change.
            await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Katherine" })).ToBeVisibleAsync();
        }

        AssertNoViolations(await page.RunAxe(WcagAA));
    }

    public static TheoryData<string, string, string, bool, string> AutocompleteStatesInBothThemes => new(
        from state in new[]
        {
            ("Region", "north", "North ridge", false),
            ("Region", "zzz", "No matches", false),
            ("Town", "a", "Type to search", false),
            ("Campsite", "alder", "Couldn't load suggestions.", true),
            ("Lake", "mir", "Mirror", false),
            ("Ranger", "ada", "Ada", false),
            ("Hut", "ald", "Alder", false),
            ("Pack weight (kg)", "7", "7.5", false),
            ("Shelter", "zzz", "No shelter has that name", false),
            ("Trail number", "300", "Trail 300", false),
            ("Guide", "ada", "Ada", false),
            ("Map style", "sat", "Satellite", false),
            ("Peak", "eag", "Eagle", false),
            ("River", "wil", "Willow", false),
            ("Base camp", "zzz", "No matches", false),
            ("Summit", "e", "Eagle peak", false),
        }
        from theme in new[] { "light", "dark" }
        select (state.Item1, state.Item2, state.Item3, state.Item4, theme));

    // Each section whose field opens is checked open, and each message its list settles on, in chromium alone.
    [Theory, MemberData(nameof(AutocompleteStatesInBothThemes))]
    public async Task Autocomplete_ShouldHaveNoAccessibilityViolations_WhenItsListShowsEachState(string name,
        string typed, string shown, bool fail, string theme)
    {
        var page = await OpenAsync("chromium", "/examples/autocomplete");
        await SetThemeAsync(page, theme);

        await CheckOpenAsync(page, new(new("listbox", name), async opened =>
        {
            var field = opened.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });
            await Expect(field).ToHaveAttributeAsync("data-ready", "");
            if (fail)
            {
                await opened.GetByRole(AriaRole.Checkbox, new() { Name = "Make the next search fail" }).CheckAsync();
            }

            // Some of these fields start with a value, which would otherwise stay in front of what's typed.
            await field.ClearAsync();
            await field.PressSequentiallyAsync(typed);
            await Expect(opened.GetByRole(AriaRole.Listbox, new() { Name = name }).GetByText(shown)).ToBeVisibleAsync();
        }));
    }

    public static TheoryData<string, string> ColorPickersInBothThemes => new(
        from name in new[]
        {
            "Map overlay", "Tent color", "Highlight", "Club color", "Sign color", "Boundary color", "Group color",
            "Line color", "Warning color", "Shelter color",
        }
        from theme in new[] { "light", "dark" }
        select (name, theme));

    // Each section whose picker opens is checked open, in chromium alone.
    [Theory, MemberData(nameof(ColorPickersInBothThemes))]
    public async Task ColorPicker_ShouldHaveNoAccessibilityViolations_WhenItsPopupIsOpen(string name, string theme)
    {
        var page = await OpenAsync("chromium", "/examples/color-picker");
        await SetThemeAsync(page, theme);
        var open = name == "Shelter color" ? "Open the shelter colors" : "Choose a color";

        await CheckOpenAsync(page, new(new("dialog", open), opened => ClickWhenReadyAsync(
            ColorPickerTests.Field(opened, name).GetByRole(AriaRole.Button, new() { Name = open }))));
    }

    public static TheoryData<string, string> DateRangePickersInBothThemes => new(
        from name in new[]
        {
            "Report period", "Site visit", "Vacation in Germany", "Closure dates", "Created between", "Booking dates",
            "Survey dates", "Permit dates", "Travel window", "Filled dates", "Hut stay", "Shuttle",
        }
        from theme in new[] { "light", "dark" }
        select (name, theme));

    // Each section whose picker opens is checked open, in chromium alone.
    [Theory, MemberData(nameof(DateRangePickersInBothThemes))]
    public async Task DateRangePicker_ShouldHaveNoAccessibilityViolations_WhenItsCalendarIsOpen(string name, string theme)
    {
        var page = await OpenAsync("chromium", "/examples/date-range-picker");
        await SetThemeAsync(page, theme);
        var open = name == "Shuttle" ? "Open the ride calendar" : "Choose dates";

        await CheckOpenAsync(page, new(new("dialog", open), opened => ClickWhenReadyAsync(
            opened.GetByRole(AriaRole.Group, new() { Name = name, Exact = true })
                .GetByRole(AriaRole.Button, new() { Name = open }))));
    }

    private static readonly Dictionary<string, Opening[]> Opened = new()
    {
        ["menu"] = [new(new("menu", "Actions"), page => Button(page, "Actions").ClickAsync())],
        ["context-menu"] = [new(new("menu", "Map actions"), async page =>
        {
            await Expect(page.Locator(".tb-context-menu:not([data-ready])")).ToHaveCountAsync(0);
            await page.GetByRole(AriaRole.Region, new() { Name = "Trail map" })
                .ClickAsync(new() { Button = MouseButton.Right });
        })],
        ["menubar"] = [new(new("menuitem", "New trail"), async page =>
        {
            var bar = page.GetByRole(AriaRole.Menubar, new() { Name = "Trail editor", Exact = true });
            await Expect(bar).ToHaveAttributeAsync("data-ready", "");
            await bar.GetByRole(AriaRole.Menuitem, new() { Name = "File", Exact = true }).ClickAsync();
        })],
        ["floating-action-button"] = [new(new("menu", "Add"), page => ClickWhenReadyAsync(Button(page, "Add")))],
        ["label"] =
        [
            new(new("dialog", "Information about Project code"),
                page => Button(page, "Information about Project code").ClickAsync()),
        ],
        ["select"] =
        [
            SelectOpening("listbox", "Shipping"), SelectOpening("dialog", "Time zone"),
            SelectOpening("listbox", "Trails to hike"), SelectOpening("dialog", "Huts"),
        ],
        ["tree-select"] =
        [
            new(new("dialog", "Trail"), page => ClickWhenReadyAsync(Combobox(page, "Trail Choose a trail"))),
            new(new("dialog", "Regions"), page => ClickWhenReadyAsync(Combobox(page, "Regions Choose regions"))),
        ],
        // The narrow example's Shop group has collapsed into a button, which opens the group's controls.
        ["ribbon"] =
        [
            new(new("button", "Shopping list"), async page =>
            {
                await Expect(page.GetByRole(AriaRole.Toolbar, new() { Name = "Meals" }))
                    .ToHaveAttributeAsync("data-ready", "");
                await page.GetByRole(AriaRole.Group, new() { Name = "Shop" }).Locator("> [data-part=group-button]")
                    .ClickAsync();
            }),
            // The Trip log ribbon collapses to its tabs, and a tab then shows its commands over the page.
            new(new("button", "Add a picture"), async page =>
            {
                var ribbon = page.Tb().Ribbon("Trip log");
                await ribbon.CollapseAsync();
                await ribbon.SelectAsync("Pictures");
            }),
            // The River guide ribbon shows its key tips, each naming its key in aria-keyshortcuts.
            new(new("tab", "Rapids"), async page =>
            {
                await Expect(page.Tb().Ribbon("River guide").Element).ToHaveAttributeAsync("data-ready", "");
                await page.Keyboard.PressAsync("Alt");
                await Expect(page.GetByRole(AriaRole.Tab, new() { Name = "Rapids" }))
                    .ToHaveAttributeAsync("data-key-tip-shown", "");
            }),
        ],
        ["popover"] =
        [
            .. new[] { ("Trip details", "Trip details"), ("Notifications", "Notifications"),
                ("Packing list", "Packing list"), ("Share", "Share this trail"),
                ("Keyboard shortcuts", "Keyboard shortcuts"), ("Opens beside", "Opens beside"),
                ("Ada Lovelace", "Ada Lovelace"), ("Map layers on the trail", "Map layers on the trail"),
                ("Units: miles", "Distance units"), ("Elevation", "Elevation gain"),
                ("Show the warnings", "Bridge out"), ("Note a spot on the trail map", "Note this spot") }
                .Select(popup => new Opening(new("dialog", popup.Item2),
                    page => Button(page, popup.Item1).ClickAsync())),
        ],
        ["dialog"] = [new(new("dialog", "Notes on the report"), page => Button(page, "Take notes").ClickAsync())],
        ["date-picker"] = [new(new("dialog", "Choose a date"),
            page => ClickWhenReadyAsync(page.GetByRole(AriaRole.Button, new() { Name = "Choose a date" }).First))],
        ["time-picker"] = [new(new("listbox", "Start time"), page => OpenTimeListAsync(page, "Start time"))],
        ["date-time-picker"] =
        [
            new(new("dialog", "Choose a date"), page => ClickWhenReadyAsync(
                page.GetByRole(AriaRole.Group, new() { Name = "Guided hike starts" })
                    .GetByRole(AriaRole.Button, new() { Name = "Choose a date" }))),
            new(new("listbox", "Guided hike starts Time"), page => OpenTimeListAsync(page, "Guided hike starts Time")),
        ],
        ["autocomplete"] = [new(new("listbox", "Trailhead"), async page =>
        {
            var field = page.GetByRole(AriaRole.Combobox, new() { Name = "Trailhead" });
            await Expect(field).ToHaveAttributeAsync("data-ready", "");
            await field.PressSequentiallyAsync("ridge");
            await Expect(page.GetByRole(AriaRole.Listbox, new() { Name = "Trailhead" }).GetByRole(AriaRole.Option))
                .ToHaveCountAsync(2);
        })],
        ["date-range-picker"] =
        [
            new(new("dialog", "Choose dates"), page => ClickWhenReadyAsync(page
                .GetByRole(AriaRole.Group, new() { Name = "Trip dates" })
                .GetByRole(AriaRole.Button, new() { Name = "Choose dates" }))),
        ],
        // The map toolbar is too narrow for its buttons, so its overflow menu shows.
        ["toolbar"] = [new(new("menu", "More map actions"), page => ClickWhenReadyAsync(
            page.GetByRole(AriaRole.Toolbar, new() { Name = "Map actions", Exact = true }),
            Button(page, "More map actions")))],
        ["data-grid"] =
        [
            // The pinned columns grid has column menus too, with the same names.
            new(new("menu", "Options for Length (km)"), page => ClickWhenReadyAsync(Grid(page, "Trail widths"),
                Grid(page, "Trail widths").GetByRole(AriaRole.Button, new() { Name = "Options for Length (km)" }))),
            new(new("dialog", "Filter Sites"),
                page => ClickWhenReadyAsync(Grid(page, "Campsites"), Button(page, "Filter Sites"))),
        ],
        ["color-picker"] =
        [
            new(new("dialog", "Choose a color"), page => ClickWhenReadyAsync(ColorPickerTests
                .Field(page, "Trail marker").GetByRole(AriaRole.Button, new() { Name = "Choose a color" }))),
        ],
    };

    // A select's popup is its listbox, or with Filterable, a dialog holding the filter and the listbox.
    private static Opening SelectOpening(string role, string name) => new(new(role, name),
        page => ClickWhenReadyAsync(page.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true })));

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static ILocator Combobox(IPage page, string name) =>
        page.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });

    // A time box opens its list of times from the keyboard.
    private static async Task OpenTimeListAsync(IPage page, string box)
    {
        var time = page.GetByRole(AriaRole.Combobox, new() { Name = box, Exact = true });
        await Expect(time).ToHaveAttributeAsync("data-ready", "");
        await time.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(time).ToHaveAttributeAsync("aria-expanded", "true");
    }

    // A control whose script opens its popup is clicked once the script has attached.
    private static async Task ClickWhenReadyAsync(ILocator control)
    {
        await Expect(control).ToHaveAttributeAsync("data-ready", "");
        await control.ClickAsync();
    }

    // A control inside a component whose script opens the popup is clicked once that script has attached.
    private static async Task ClickWhenReadyAsync(ILocator component, ILocator control)
    {
        await Expect(component).ToHaveAttributeAsync("data-ready", "");
        await control.ClickAsync();
    }

    private static ILocator Grid(IPage page, string name) => page.Locator("[data-part=grid]")
        .Filter(new() { Has = page.GetByRole(AriaRole.Table, new() { Name = name, Exact = true }) });

    internal static Opening[] OpeningsOf(Example example) =>
    [
        .. example.Target is { OpenedBy: not null } target
            ? [new Opening(target, page => ExampleTargetTests.OpenAsync(page, target), target.OpenOnHover)]
            : Array.Empty<Opening>(),
        .. Opened.GetValueOrDefault(example.Name, []),
    ];

    // A row for each popup, named so a failure says which one.
    public static TheoryData<string, string, string, string> OpenedExamplesInBothThemes => new(
        from browser in AllBrowsers.Names
        from example in ExampleCatalog.All
        from opening in OpeningsOf(example)
        from theme in new[] { "light", "dark" }
        select (browser, example.Name, PopupName(opening), theme));

    internal static string PopupName(Opening opening) => opening.Shown.Name ?? opening.Shown.Role;

    [Theory, MemberData(nameof(OpenedExamplesInBothThemes))]
    public async Task Example_ShouldHaveNoAccessibilityViolations_WhenOpenInTheme(string browser, string example,
        string popup, string theme)
    {
        var page = await OpenAsync(browser, $"/examples/{example}");
        await SetThemeAsync(page, theme);

        await CheckOpenAsync(page,
            OpeningsOf(ExampleCatalog.Find(example)!).Single(opening => PopupName(opening) == popup));
    }

    public static TheoryData<string, string> BrowsersAndThemes => new(
        from browser in AllBrowsers.Names
        from theme in new[] { "light", "dark" }
        select (browser, theme));

    // The export example closes its dialog once the export finishes, too soon to check, so a page keeps one open.
    [Theory, MemberData(nameof(BrowsersAndThemes))]
    public async Task ExportDialog_ShouldHaveNoAccessibilityViolations_WhenOpenInTheme(string browser, string theme)
    {
        var page = await OpenAsync(browser, "/export-dialog");
        await SetThemeAsync(page, theme);

        await CheckOpenAsync(page, new(new("dialog", "Exporting report"),
            opened => Button(opened, "Export report").ClickAsync()));
    }

    private static async Task CheckOpenAsync(IPage page, Opening opening)
    {
        await opening.OpenAsync(page);
        var shown = ExampleTargetTests.Find(page, opening.Shown);
        await Expect(shown).ToBeVisibleAsync();
        // Hovering the shown component keeps a toast from timing out while axe runs. Over a menu it could open a submenu,
        // which axe would then measure mid-fade.
        if (!opening.ByHover && opening.Shown.Role != "menu")
        {
            await shown.HoverAsync();
        }

        await WaitForFadesAsync(page);
        await GridScriptsReadyAsync(page);

        AssertNoViolations(await page.RunAxe(WcagAA));
        // A dialog is only judged while it shows.
        AssertNoViolations(await page.RunAxe(BestPractices));
        await Expect(shown).ToBeVisibleAsync();
    }

    // A failed save shows an alert in the dialog, which the opened dialog's own row can't reach.
    [Theory]
    [InlineData("light"), InlineData("dark")]
    public async Task Dialog_ShouldHaveNoAccessibilityViolations_WhenSavingHasFailed(string theme)
    {
        var page = await OpenAsync("chromium", "/examples/dialog");
        await SetThemeAsync(page, theme);
        await Button(page, "Book the hut").ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Book the hut" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Book", Exact = true }).ClickAsync();
        await Expect(dialog.GetByRole(AriaRole.Alert).Filter(new() { HasText = "Try again" })).ToBeVisibleAsync();
        await WaitForFadesAsync(page);

        AssertNoViolations(await page.RunAxe(WcagAA));
    }

    private static readonly (string Example, string Opener, string Role, string Shown)[] OverlaySections =
    [
        ("tooltip", "Below", "tooltip", "Shown below the button"),
        ("tooltip", "Beside", "tooltip", "Shown at the end"),
        ("tooltip", "Save", "tooltip", "Saves a copy of the trail"),
        ("tooltip", "Long description", "tooltip", "This description is long"),
        ("tooltip", "Slow to appear", "tooltip", "Appears after a second"),
        ("tooltip", "Slow to hide", "tooltip", "Stays for two seconds"),
        ("tooltip", "Delete", "tooltip", "Delete the selection"),
        ("menu", "More options", "menu", "More options"),
        ("menu", "View", "menu", "View"),
        ("menu", "Filters", "menu", "Filters"),
        ("menu", "Help", "menu", "Help"),
        ("menu", "RB account", "menu", "RB account"),
        ("menu", "Trail tools", "menu", "Trail tools"),
        ("menu", "Opens above", "menu", "Opens above"),
        ("menu", "Full width", "menu", "Full width"),
        ("menu", "Saved searches", "menu", "Saved searches"),
        ("menu", "Route", "menu", "Route"),
        ("dialog", "Delete report", "alertdialog", "Delete report?"),
        ("dialog", "Check the backup", "alertdialog", "Backup finished"),
        ("dialog", "Share", "dialog", "Share report"),
        ("dialog", "Full", "dialog", "A dialog at Full"),
        ("dialog", "Top", "dialog", "A dialog at Top"),
        ("dialog", "Without a header", "dialog", "Trail closed"),
        ("dialog", "With an icon in the title", "dialog", "Trail folder"),
        ("dialog", "Start at the safe choice", "dialog", "Discard the draft?"),
        ("dialog", "Require an answer", "dialog", "Accept the trail rules"),
        ("dialog", "Read the trail rules", "dialog", "Trail rules"),
        ("dialog", "Book the hut", "dialog", "Book the hut"),
        ("dialog", "Edit beside the page", "dialog", "Edit name"),
        ("dialog", "Open on the page", "dialog", "A dialog on the page"),
        ("dialog", "Open a form", "menu", "Open a form"),
        ("focus-scope", "Edit the note", "group", "Note"),
        ("focus-scope", "Focus the marked field", "group", "Your name"),
        ("focus-scope", "Leave focus where it is", "group", "Your town"),
        ("focus-scope", "Start the checklist", "group", "Checklist"),
    ];

    public static TheoryData<string, string, string, string, string> OverlaySectionsInBothThemes => new(
        from section in OverlaySections
        from theme in new[] { "light", "dark" }
        select (section.Example, section.Opener, section.Role, section.Shown, theme));

    public static TheoryData<string, string, string> ToastsInBothThemes => new(
        from toast in new[]
        {
            ("Fail to sync", "Check your connection"), ("Archive report", "Report archived"),
            ("Export map", "Trail map exported"), ("Show until dismissed", "Uploading the map"),
            ("Sync again", "Synced"), ("With its own icon", "New message"), ("With no icon", "Trail saved"),
        }
        from theme in new[] { "light", "dark" }
        select (toast.Item1, toast.Item2, theme));

    [Theory, MemberData(nameof(ToastsInBothThemes))]
    public async Task Toast_ShouldHaveNoAccessibilityViolations_WhenOpen(string opener, string text, string theme)
    {
        var page = await OpenAsync("chromium", "/examples/toast");
        await SetThemeAsync(page, theme);

        await CheckOpenAsync(page, new(new("listitem") { Text = text }, opened => Button(opened, opener).ClickAsync()));
    }

    // Each listed popup is checked open, in chromium alone.
    [Theory, MemberData(nameof(OverlaySectionsInBothThemes))]
    public async Task OverlaySection_ShouldHaveNoAccessibilityViolations_WhenOpen(string example, string opener,
        string role, string shown, string theme)
    {
        var page = await OpenAsync("chromium", $"/examples/{example}");
        await SetThemeAsync(page, theme);
        var byHover = role == "tooltip";

        await CheckOpenAsync(page, new(new(role, shown),
            opened => byHover ? Button(opened, opener).HoverAsync() : Button(opened, opener).ClickAsync(), byHover));
    }

    // Errors only show once a form is submitted, so this submits each of the form page's forms that starts out empty.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldHaveNoAccessibilityViolations_WhenShowingItsErrorsInEitherTheme(string browser)
    {
        var page = await OpenAsync(browser, "/examples/form");
        foreach (var submit in new[] { "Sign up", "Save limits", "Save contact", "Reserve", "Request permit",
            "Send report" })
        {
            await Button(page, submit).ClickAsync();
        }

        await Expect(page.Locator("[data-part=error]")).ToHaveCountAsync(10);
        await CheckBothThemesAsync(page);
    }

    // The overlay example has no role to target, so this clicks its buttons to show both overlays: report, then page.
    // The page overlay blocks everything behind it, which axe then skips, so the report's overlay is checked first.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldHaveNoAccessibilityViolations_WhenShownInEitherTheme(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var overlays = page.Locator("[data-part=overlay]");
        await page.GetByRole(AriaRole.Button, new() { Name = "Load the report" }).ClickAsync();
        await Expect(overlays).ToHaveCountAsync(1);
        await CheckBothThemesAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" }).ClickAsync();
        await Expect(overlays).ToHaveCountAsync(2);
        await CheckBothThemesAsync(page);
    }

    private static async Task CheckBothThemesAsync(IPage page)
    {
        foreach (var theme in new[] { "light", "dark" })
        {
            await SetThemeAsync(page, theme);
            await WaitForFadesAsync(page);

            AssertNoViolations(await page.RunAxe(WcagAA));
        }
    }

    // A grid's script makes its scroll box a stop for Tab, which axe asks of a box that scrolls.
    private static Task GridScriptsReadyAsync(IPage page) =>
        Expect(page.Locator("[data-part=grid]:not([data-ready])")).ToHaveCountAsync(0, new() { Timeout = 30_000 });

    private static void AssertNoViolations(AxeResult result) => Assert.Empty(result.Violations.Select(violation =>
        $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
}
