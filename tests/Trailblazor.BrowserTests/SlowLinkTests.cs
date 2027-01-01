using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Tests of the components needing the most round trips, rerun with each message delayed as on a slow link.
internal static class SlowLinkDelay
{
    public static readonly TimeSpan Value = TimeSpan.FromMilliseconds(150);
}

public class SlowLinkSelectKeysTests(BrowserFixture fixture) : SelectKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkListBoxVirtualTests(BrowserFixture fixture) : ListBoxVirtualTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkSliderKeysTests(BrowserFixture fixture) : SliderKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkToggleGroupKeysTests(BrowserFixture fixture) : ToggleGroupKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkTreeViewKeysTests(BrowserFixture fixture) : TreeViewKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkTreeFocusTests(BrowserFixture fixture) : TreeFocusTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkGridSelectTests(BrowserFixture fixture) : GridSelectTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

// A context menu on a key it hasn't drawn waits for the server, so a second right-click can land in that wait.
public class SlowLinkContextMenuTests(BrowserFixture fixture) : ContextMenuTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkGridEditKeysTests(BrowserFixture fixture) : GridEditKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkGridScrollTests(BrowserFixture fixture) : GridScrollTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkSplitterKeysTests(BrowserFixture fixture) : SplitterKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkDataGridKeysTests(BrowserFixture fixture) : DataGridKeysTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

public class SlowLinkTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(1);

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(Delay);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UseSlowLinkAsync_ShouldHoldBackWhatThePageSends_WhenCalled(string browser)
    {
        // What the page sends goes over the circuit's socket, so the page runs on the server.
        var page = await OpenAsync(browser, "/examples/toggle-group?mode=server");
        var terrain = page.GetByRole(AriaRole.Group, new() { Name = "Map view" })
            .GetByRole(AriaRole.Button, new() { Name = "Terrain", Exact = true });
        await Expect(page.GetByText("View: Trails")).ToBeVisibleAsync();
        var clicked = Stopwatch.StartNew();

        await terrain.ClickAsync();
        await Expect(page.GetByText("View: Terrain")).ToBeVisibleAsync();

        Assert.True(clicked.Elapsed >= Delay, $"The click took {clicked.Elapsed}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldLeaveTheKeysSearch_WhenTheUserScrollsAwayBeforeItsOptionIsDrawn(string browser)
    {
        var (page, pass) = await OpenSeasonPassAsync(browser);

        // In one task, so the list is scrolled away before the browser asks for End's options.
        await pass.EvaluateAsync("""
            async list => {
                list.dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true, cancelable: true }));
                for (let turn = 0; turn < 10; turn++) {
                    await null;
                }

                list.scrollTop = list.scrollHeight / 2;
            }
            """);
        // Waits its turn behind End, then goes back to the option that stayed active.
        await page.Keyboard.PressAsync("Space");

        await Expect(page.GetByLabel("Trails on the pass", new() { Exact = true })).ToHaveTextAsync("1");
        await Expect(pass.GetByRole(AriaRole.Option, new() { Name = "Trail 1", Exact = true }))
            .ToHaveAttributeAsync("aria-selected", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldStopMoving_WhenAHeldKeyIsLetGoBeforeItsOptionsAreDrawn(string browser)
    {
        var (page, pass) = await OpenSeasonPassAsync(browser);

        // Each Down after the first is a repeat, until the key is up again.
        for (var press = 0; press < 60; press++)
        {
            await page.Keyboard.DownAsync("PageDown");
        }

        await page.Keyboard.UpAsync("PageDown");
        await page.Keyboard.PressAsync("Space");

        await Expect(page.GetByLabel("Trails on the pass", new() { Exact = true })).ToHaveTextAsync("1");
        var place = await pass.Locator("[role=option][data-active]").GetAttributeAsync("aria-posinset");
        Assert.InRange(int.Parse(place!, CultureInfo.InvariantCulture), 2, 100);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldLeaveThePageWhereItIs_WhenItsOptionIsDrawnAfterFocusHasLeft(string browser)
    {
        var page = await OpenAsync(browser, "/listbox-virtual?mode=server");
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Trail", Exact = true });
        await Expect(list).ToHaveAttributeAsync("data-ready", "");

        await list.FocusAsync();
        await list.BlurAsync();
        await page.EvaluateAsync("scrollTo(0, document.documentElement.scrollHeight)");
        var bottom = await page.EvaluateAsync<double>("scrollY");
        await Expect(list.Locator("[role=option][data-active]")).ToHaveTextAsync("Trail 1510");

        Assert.Equal(bottom, await page.EvaluateAsync<double>("scrollY"));
    }

    public static TheoryData<string, string> Popups => new(AllBrowsers.Names.SelectMany(browser =>
        new[] { "Start date", "Meeting", "Trip dates", "Trail" }.Select(label => (browser, label))));

    private async Task<(IPage Page, ILocator Trigger, ILocator Panel)> FindPopupAsync(string browser, string label)
    {
        var page = await OpenAsync(browser, "/pickers-open?mode=server");
        var field = page.Locator(".tb-field").Filter(new() { Has = page.GetByText(label, new() { Exact = true }) });
        var (trigger, panel) = (field.Locator("[aria-haspopup]").First, field.Locator("[data-part=panel]").First);
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        return (page, trigger, panel);
    }

    // The click opens the popup before the server has heard of the button's focus, which draws what it holds.
    private async Task<(IPage Page, ILocator Trigger, ILocator Panel)> OpenPopupAsync(string browser, string label)
    {
        var (page, trigger, panel) = await FindPopupAsync(browser, label);
        var opened = await trigger.EvaluateAsync<string[]>("""
            trigger => {
                trigger.focus();
                trigger.click();
                const panel = document.getElementById(trigger.getAttribute('aria-controls'));
                return [String(panel.matches(':popover-open')), getComputedStyle(panel).visibility];
            }
            """);

        Assert.Equal(["true", "hidden"], opened);
        return (page, trigger, panel);
    }

    [Theory, MemberData(nameof(Popups))]
    public async Task Popup_ShouldShowAndTakeKeysOnceItsContentIsDrawn_WhenItsButtonIsFirstUsed(string browser,
        string label)
    {
        var (page, trigger, panel) = await OpenPopupAsync(browser, label);

        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel.Locator("[role=grid] :focus, [role=treeitem]:focus")).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Enter");
        if (label == "Trip dates")
        {
            // The same day again ends the range there.
            await Expect(panel).ToHaveAttributeAsync("data-anchor", new Regex(".+"));
            await page.Keyboard.PressAsync("Enter");
        }

        await Expect(panel).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, MemberData(nameof(Popups))]
    public async Task Popup_ShouldStayClosed_WhenEscapeClosesItBeforeItsContentIsDrawn(string browser, string label)
    {
        var (page, trigger, panel) = await OpenPopupAsync(browser, label);

        await page.Keyboard.PressAsync("Escape");
        await Expect(panel.Locator("[role=grid], [role=tree]").First).ToBeAttachedAsync();

        await Expect(panel).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, MemberData(nameof(Popups))]
    public async Task Popup_ShouldCloseAndLeaveFocusAlone_WhenTheUserTabsOnBeforeItsContentIsDrawn(string browser,
        string label)
    {
        var (page, trigger, panel) = await OpenPopupAsync(browser, label);

        await page.Keyboard.PressAsync("Tab");
        await Expect(panel.Locator("[role=grid], [role=tree]").First).ToBeAttachedAsync();

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(trigger).Not.ToBeFocusedAsync();
        await Expect(panel.Locator(":focus")).ToHaveCountAsync(0);
    }

    // The busy page has the Tab waiting as the popup opens, so it can come before the popup's toggle event. The click
    // leaves focus on the page, as a click on a button does in Safari.
    [Theory, MemberData(nameof(Popups))]
    public async Task Popup_ShouldCloseAndLeaveFocusAlone_WhenTheTabComesAsItOpens(string browser, string label)
    {
        var (page, trigger, panel) = await FindPopupAsync(browser, label);
        await trigger.EvaluateAsync("""
            trigger => {
                setTimeout(() => {
                    trigger.click();
                    const until = performance.now() + 500;
                    while (performance.now() < until) { }
                });
            }
            """);

        await page.Keyboard.PressAsync("Tab");
        await Expect(panel.Locator("[role=grid], [role=tree]").First).ToBeAttachedAsync();

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        // The button after the field is next, except in the date and time picker, whose time box comes first.
        await Expect(label == "Meeting" ? page.Tb().DateTimePicker(label).TimeInput
            : trigger.Locator("xpath=following::button[starts-with(normalize-space(), 'Open the')][1]"))
            .ToBeFocusedAsync();
    }

    [Theory, MemberData(nameof(Popups))]
    public async Task Popup_ShouldClose_WhenTabLeavesThePageBeforeItsContentIsDrawn(string browser, string label)
    {
        Assert.SkipWhen(browser == "firefox", "Headless Firefox keeps focus on the last control when Tab has nowhere "
            + "to go, where a browser with a toolbar moves it to the toolbar.");
        var (page, trigger, panel) = await OpenPopupAsync(browser, label);
        await InertAfterAsync(trigger);

        await page.Keyboard.PressAsync("Tab");
        await Expect(panel.Locator("[role=grid], [role=tree]").First).ToBeAttachedAsync();

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    // Turns off everything after the trigger's field, so the field is the page's last stop.
    private static Task InertAfterAsync(ILocator trigger) => trigger.EvaluateAsync("""
        trigger => {
            for (let next = trigger.closest('.tb-field').nextElementSibling; next; next = next.nextElementSibling) {
                next.inert = true;
            }
        }
        """);

    // The click reaches the server before the browser has the render that says the calendar closed.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DateRangePicker_ShouldOpenAgainFromCode_WhenTheUserHasJustClosedIt(string browser)
    {
        var page = await OpenAsync(browser, "/pickers-open?mode=server");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        var open = page.GetByRole(AriaRole.Button, new() { Name = "Open the range" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await open.ClickAsync();
        await Expect(page.Locator(".tb-date-range__panel [role=grid] :focus")).ToHaveCountAsync(1);

        await page.Keyboard.PressAsync("Escape");
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await open.ClickAsync();

        await Expect(page.Locator(".tb-date-range__panel [role=grid] :focus")).ToHaveCountAsync(1);
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
    }

    public static TheoryData<string, string, string, string, string, string> PopupsOpenedFromCode => new(
        from browser in AllBrowsers.Names
        from popup in new[]
        {
            ("/pickers-open", "Choose dates", "Open the range", "output[aria-label='Range open']", "True"),
            ("/pickers-open", "Choose a date", "Open the date", "output[aria-label='Date open']", "True"),
            ("/menu-open", "Tools", "Open the tools", "output[data-testid=open]", "open"),
        }
        select (browser, popup.Item1, popup.Item2, popup.Item3, popup.Item4, popup.Item5));

    // The server asks the script to open the popup once the browser has the page's render, so a user who opens and
    // closes it as that render comes does so before the script hears of it, and the server hears their close last.
    [Theory, MemberData(nameof(PopupsOpenedFromCode))]
    public async Task Popup_ShouldStayOpenOnThePageToo_WhenCodeOpensItAsTheUserOpensAndClosesIt(string browser,
        string path, string name, string code, string output, string state)
    {
        var page = await OpenAsync(browser, $"{path}?mode=server");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).First;
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("[data-open-commits='2']")).ToHaveCountAsync(1);

        await trigger.EvaluateAsync("""
            async (trigger, [code, output, state]) => {
                const popup = document.getElementById(trigger.getAttribute('aria-controls'));
                const press = () => new Promise(resolve => {
                    popup.addEventListener('toggle', resolve, { once: true });
                    trigger.click();
                });
                const shown = new Promise(resolve => {
                    const text = document.querySelector(output);
                    new MutationObserver(() => text.textContent === state && resolve())
                        .observe(text, { characterData: true, childList: true, subtree: true });
                });
                [...document.querySelectorAll('button')].find(button => button.textContent.trim() === code).click();
                await shown;
                await press();
                await press();
            }
            """, new[] { code, output, state });

        await Expect(page.Locator("[data-open-commits='5']")).ToHaveCountAsync(1);
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.Locator(output)).ToHaveTextAsync(state);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBoxLocator_ShouldReadOnlyTheMatches_WhenAFilterIsStillWaitingForTheServer(string browser)
    {
        var (page, _) = await OpenSeasonPassAsync(browser);

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Filter", Exact = true }).Last
            .FillAsync("trail 199");

        Assert.Equal(["Trail 199", .. Enumerable.Range(1990, 10).Select(number => $"Trail {number}")],
            await page.Tb().ListBox("Season pass").OptionsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldKeepTheOptionTheKeysWentToInView_WhenItsLongListIsDrawnLate(string browser)
    {
        var page = await OpenAsync(browser, "/select-items?mode=server");
        var trail = page.GetByRole(AriaRole.Combobox, new() { Name = "Long trail", Exact = true });
        await Expect(trail).ToHaveAttributeAsync("data-ready", "");

        await trail.FocusAsync();
        await trail.PressAsync("ArrowDown");
        await SelectTests.ExpectActiveAsync(page, trail, "Trail 1");
        await page.Keyboard.PressAsync("End");
        await SelectTests.ExpectActiveAsync(page, trail, "Trail 1000");
        await page.Keyboard.PressAsync("ArrowUp");

        await SelectTests.ExpectActiveAsync(page, trail, "Trail 998");
    }

    private async Task<(IPage Page, ILocator List)> OpenSeasonPassAsync(string browser)
    {
        var page = await OpenAsync(browser, "/listbox-virtual?mode=server");
        var pass = page.GetByRole(AriaRole.Listbox, new() { Name = "Season pass", Exact = true });
        await Expect(pass).ToHaveAttributeAsync("data-ready", "");
        await pass.FocusAsync();
        await Expect(pass.Locator("[role=option][data-active]")).ToHaveTextAsync("Trail 1");
        return (page, pass);
    }
}

// The server's answer to End has to arrive after the ArrowUp pressed right after it, as on any real link; a local
// server can answer first. The delay is long enough to outlast a stall between the two presses.
public class SlowLinkSelectWaitTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(400);

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(Delay);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSelect_ShouldKeepTheLatestKeysOption_WhenAnEarlierKeyIsStillWaitingForItsOption(
        string browser)
    {
        var page = await OpenAsync(browser, "/select-items");
        var trails = page.GetByRole(AriaRole.Combobox, new() { Name = "Long trails" });
        await Expect(trails).ToHaveAttributeAsync("data-ready", "");
        await trails.FocusAsync();
        await trails.PressAsync("ArrowDown");
        // The first options draw a moment after the list opens, so wait for Trail 1 before the quick presses.
        await page.Keyboard.PressAsync("ArrowDown");
        await SelectTests.ExpectActiveAsync(page, trails, "Trail 1");
        for (var step = 0; step < 5; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await SelectTests.ExpectActiveAsync(page, trails, "Trail 6");

        // End waits for the server to draw Trail 1000, and ArrowUp, pressed meanwhile, replaces it.
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("ArrowUp");
        // Longer than the script's 2-second wait for an option, so End's search has given up by now.
        await page.WaitForTimeoutAsync(2500);

        await SelectTests.ExpectActiveAsync(page, trails, "Trail 5");
    }
}

// Each Shift+Arrow has to be pressed before the server draws the one before it, as on a slow link.
public class SlowLinkListBoxTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldKeepAnOptionShiftAddedTwice_WhenTheFirstHasntBeenDrawnYet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");
        var gear = page.GetByRole(AriaRole.Listbox, new() { Name = "Gear to pack", Exact = true });
        await Expect(gear).ToHaveAttributeAsync("data-ready", "");
        await gear.FocusAsync();

        await page.Keyboard.PressAsync("Shift+ArrowDown");
        await page.Keyboard.PressAsync("Shift+ArrowUp");
        await page.Keyboard.PressAsync("Shift+ArrowDown");
        // Long enough for every press to reach the server and its answer to come back.
        await page.WaitForTimeoutAsync(1500);

        await Expect(page.GetByText("Packing: ")).ToHaveTextAsync("Packing: Tent, Stove");
    }
}

public class SlowLinkTreeGridTests(BrowserFixture fixture) : TreeGridTests(fixture)
{
    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);
}

// Opening the palette and searching each take round trips, so typing and Enter can get ahead of them on a slow link.
public class SlowLinkCommandPaletteTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool NeedsTheServer => true;

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcut_ShouldPutTheKeysTypedWhileItOpensInTheSearch_WhenTheyComeBeforeTheSearchHasFocus(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open commands" }).FocusAsync();

        await page.Keyboard.PressAsync("ControlOrMeta+K");
        await page.Keyboard.TypeAsync("trailx");
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.TypeAsync("s");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("chosen")).ToHaveTextAsync("Trails");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldRunTheBestMatchForEverythingTyped_WhenTheResultsAreStillForAnEarlierSearch(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open commands" }).ClickAsync();
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Command palette" });
        await Expect(search).ToHaveAttributeAsync("data-ready", "");
        await Expect(search).ToBeFocusedAsync();

        // Before any answer, the results are all the commands, led by "New tab".
        await page.Keyboard.TypeAsync("tr");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("chosen")).ToHaveTextAsync("Trails");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldRunNothing_WhenMoreIsTypedBeforeTheResultsCatchUp(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open commands" }).ClickAsync();
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Command palette" });
        await Expect(search).ToHaveAttributeAsync("data-ready", "");
        await Expect(search).ToBeFocusedAsync();

        await page.Keyboard.TypeAsync("t");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("r");
        await Expect(page.GetByRole(AriaRole.Listbox)).ToHaveAttributeAsync("data-query", "tr");
        // Long enough for a click on the results for "tr" to reach the server and its answer to come back.
        await page.WaitForTimeoutAsync(1000);

        await Expect(page.GetByTestId("chosen")).ToBeEmptyAsync();
        await Expect(search).ToHaveValueAsync("tr");
    }

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/command-palette");
        await Expect(page.Locator("[data-command-palette='Command palette'] [data-part=hotkey]"))
            .ToHaveAttributeAsync("data-ready", "Mod+K");
        return page;
    }
}
