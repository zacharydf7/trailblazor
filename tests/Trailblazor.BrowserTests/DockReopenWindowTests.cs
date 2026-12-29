using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DockReopenWindowTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Workbench(IPage page) => page.GetByRole(AriaRole.Group, new() { Name = "Workbench" });

    private static TbDockLocator Dock(IPage page) => page.Tb().Dock("Workbench");

    // The outer dock's tabs, not those of the dock inside its Map panel.
    private static ILocator Tab(IPage page, string panel) =>
        Workbench(page).Locator($":scope > [data-part=group] [role=tab][data-panel={panel}]");

    // Whether what the browser keeps lists a panel to open in a window.
    private const string Listed = "Object.values(localStorage).some(kept => kept.includes('opensInWindow'))";

    // Leaves the panel in a window of its own and reloads the page, as a later visit finds it.
    private async Task<IPage> ComeBackAsync(string browser, string panel)
    {
        var page = await OpenAsync(browser, "/dock-pop-out?key=trip&reopen=true");
        await Expect(Workbench(page)).ToHaveAttributeAsync("data-ready", "");
        await Dock(page).PopOutAsync(panel);
        await page.ReloadAsync();
        await Expect(page.Locator("[data-part=away-open]")).ToHaveCountAsync(1);
        await Expect(Workbench(page)).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldOpenThePanelsWindowWhereItWas_WhenThePageIsReloadedWhileThePanelIsInItsWindow(
        string browser)
    {
        var page = await OpenAsync(browser, "/dock-pop-out?key=trip&reopen=true");
        await Expect(Workbench(page)).ToHaveAttributeAsync("data-ready", "");
        var window = (await Dock(page).PopOutAsync("Map")).Page;
        await window.SetViewportSizeAsync(520, 410);
        await page.WaitForFunctionAsync(
            "() => JSON.parse(localStorage.getItem('tb-dock-window:trip:map'))?.width === 520");

        await page.ReloadAsync();
        await Expect(page.Locator("[data-part=away-open]")).ToHaveTextAsync("Map");

        // A page can't open a window as it loads, so the panel is docked until its tab is pressed.
        Assert.Equal(["Map"], await Dock(page).OpensInWindowAsync());
        Assert.Empty(await Dock(page).PoppedOutAsync());
        var map = await Dock(page).ReopenAsync("Map");

        await Expect(map.GetByRole(AriaRole.Button, new() { Name = "Zoom in" })).ToBeVisibleAsync();
        await Expect(Tab(page, "map")).ToHaveCountAsync(0);
        Assert.Equal(["Map"], await Dock(page).PoppedOutAsync());
        Assert.Equal(520, await map.Page.EvaluateAsync<int>("() => innerWidth"));

        // Closing the window is the end of it: the next visit has the panel in the dock.
        await map.Page.CloseAsync();
        await Expect(Tab(page, "map")).ToBeVisibleAsync();
        Assert.Empty(await Dock(page).OpensInWindowAsync());
        await page.WaitForFunctionAsync($"() => !{Listed}");
        await page.ReloadAsync();
        await Expect(Workbench(page)).ToHaveAttributeAsync("data-ready", "");
        await Dock(page).SelectAsync("Map");
        await Expect(page.Locator("[data-part=away-open]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SavedLayout_ShouldListThePanel_WhenItsWindowClosesAndThePageMayBeAboutToGo(string browser)
    {
        var page = await ComeBackAsync(browser, "Map");
        // Holds back the timer that tells a window the user closed from one that went with the browser.
        await page.EvaluateAsync("""
            () => {
                const start = window.setTimeout;
                window.setTimeout = (run, time, ...given) =>
                    time === 500 ? (window.pageStays = run, 0) : start(run, time, ...given);
            }
            """);
        var map = await Dock(page).ReopenAsync("Map");

        // A browser that quits closes the window first, and the page before a timer can run.
        await map.Page.CloseAsync();
        await page.WaitForFunctionAsync("() => window.pageStays");
        await Expect(Tab(page, "map")).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>($"() => {Listed}"));

        await page.EvaluateAsync("() => window.pageStays()");
        await page.WaitForFunctionAsync($"() => !{Listed}");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldOpenTheWindowWithEnterAndNotWithTheArrowKeys_WhenUsedWithTheKeyboard(string browser)
    {
        var page = await ComeBackAsync(browser, "Map");

        await Tab(page, "notes").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tab(page, "map")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Tab(page, "map")).ToBeFocusedAsync();
        Assert.Single(page.Context.Pages);

        var window = await page.RunAndWaitForPopupAsync(() => page.Keyboard.PressAsync("Enter"));

        await Expect(window.Locator("[data-part=panel][data-popped]")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldOpenTheWindow_WhenSpaceIsPressed(string browser)
    {
        var page = await ComeBackAsync(browser, "Map");
        await Tab(page, "map").FocusAsync();

        var window = await page.RunAndWaitForPopupAsync(() => page.Keyboard.PressAsync("Space"));

        await Expect(window.Locator("[data-part=panel][data-popped]")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldOpenOneWindow_WhenItIsDoubleClicked(string browser)
    {
        var page = await ComeBackAsync(browser, "Map");
        await page.EvaluateAsync("""
            () => {
                window.opens = 0;
                const open = window.open;
                window.open = (...given) => { window.opens++; return open.apply(window, given); };
            }
            """);

        // Both clicks come before the dock has answered the first.
        var window = await page.RunAndWaitForPopupAsync(() => Tab(page, "map").EvaluateAsync(
            "tab => { tab.click(); tab.click(); }"));
        await Expect(window.Locator("[data-part=panel][data-popped]")).ToBeVisibleAsync();

        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.opens"));
        Assert.Equal(["Map"], await Dock(page).PoppedOutAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldShowThePanelInTheDock_WhenTheBrowserRefusesTheWindow(string browser)
    {
        var page = await ComeBackAsync(browser, "Map");
        await page.EvaluateAsync("window.open = () => null");

        await Tab(page, "map").ClickAsync();

        await Expect(Tab(page, "map")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Zoom in" })).ToBeVisibleAsync();
        await page.Tb().Announcements.ExpectAnnouncedAsync("The browser blocked the new window for Map.");
        await Expect(page.Locator("[data-part=away-open]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldMoveThePanelAndOpenNoWindow_WhenItIsDragged(string browser)
    {
        var page = await ComeBackAsync(browser, "Map");
        var (from, to) = ((await Tab(page, "map").BoundingBoxAsync())!, (await Tab(page, "notes").BoundingBoxAsync())!);

        // The press and the release are both on tabs, so a click follows in some browsers.
        await page.Mouse.MoveAsync(from.X + 12, from.Y + (from.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X + 6, to.Y + (to.Height / 2), new() { Steps = 8 });
        await page.Mouse.UpAsync();

        await Expect(Workbench(page).Locator(":scope > [data-part=group]").First.GetByRole(AriaRole.Tab).First)
            .ToHaveAttributeAsync("data-panel", "map");
        Assert.Single(page.Context.Pages);
        Assert.Equal(["Map"], await Dock(page).OpensInWindowAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ButtonAboveTheDock_ShouldOpenTheWindow_WhenThePanelAlreadyShowsInTheDock(string browser)
    {
        // Gear is alone in its group, so its tab is the showing one when the page comes back.
        var page = await ComeBackAsync(browser, "Gear");
        await Expect(Tab(page, "gear")).ToHaveAttributeAsync("aria-selected", "true");
        var button = page.Locator("[data-part=away-open]");
        await Expect(button).ToHaveAccessibleDescriptionAsync("Opens in its own browser window");

        var window = await page.RunAndWaitForPopupAsync(() => button.ClickAsync());

        await Expect(window.GetByRole(AriaRole.Button, new() { Name = "Add gear" })).ToBeVisibleAsync();
        await Expect(button).ToHaveCountAsync(0);
        Assert.Equal(["Gear"], await Dock(page).PoppedOutAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StripButton_ShouldOpenTheWindow_WhenThePanelIsAutoHidden(string browser)
    {
        var page = await OpenAsync(browser, "/dock-pop-out?key=trip&reopen=true");
        await Expect(Workbench(page)).ToHaveAttributeAsync("data-ready", "");
        await Dock(page).AutoHideAsync("Gear", DockPosition.Start);
        await Dock(page).PopOutAsync("Gear");
        await page.ReloadAsync();
        await Expect(page.Locator("[data-part=away-open]")).ToHaveCountAsync(1);
        Assert.Equal(["Gear"], await Dock(page).OpensInWindowAsync());

        var gear = await Dock(page).ReopenAsync("Gear");

        await Expect(gear.GetByRole(AriaRole.Button, new() { Name = "Add gear" })).ToBeVisibleAsync();
    }

    [Theory, InlineData("light"), InlineData("dark")]
    public async Task Dock_ShouldPassAxe_WhenAPanelOpensInAWindow(string mode)
    {
        var page = await ComeBackAsync("chromium", "Map");
        await page.EvaluateAsync("mode => document.documentElement.dataset.tbTheme = mode", mode);

        // The dock's own parts, not the plain buttons this page puts in its panels.
        foreach (var part in new[] { page.Locator("[data-part=away]"), Tab(page, "map").Locator("..") })
        {
            Assert.Empty((await part.RunAxe(AxeTests.WcagAA)).Violations);
        }
    }
}
