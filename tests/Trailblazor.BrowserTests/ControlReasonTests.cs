using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ControlReasonTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldOpenForNeitherThePointerNorAKey_WhenItIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/disabled-reasons");
        await page.Tb().Menubar("Trail editor").Menu("File").OpenAsync();
        var export = Item(page, "Export");
        await Expect(export).ToHaveAccessibleDescriptionAsync("Save the trail first.");

        await Item(page, "Share").HoverAsync();
        await Expect(Item(page, "Email")).ToBeVisibleAsync();
        await export.HoverAsync();
        // Resting on Export closes Share's submenu at the moment Export's own would open.
        await Expect(Item(page, "Email")).ToBeHiddenAsync();
        await Expect(Item(page, "GPX")).ToBeHiddenAsync();
        // Playwright won't click what's aria-disabled unless forced, though a pointer can.
        await export.ClickAsync(new() { Force = true });
        await Expect(Item(page, "GPX")).ToBeHiddenAsync();
        Assert.True(await page.Tb().Menubar("Trail editor").Menu("File").IsOpenAsync());
        await export.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Item(page, "GPX")).ToBeHiddenAsync();

        // With no submenu to open, the arrow moves along the menubar.
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Item(page, "Undo")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldTakeFocusAndSayWhyButNotBeSelected_WhenItIsDisabledWithAReason(string browser)
    {
        var page = await OpenAsync(browser, "/disabled-reasons");
        await Expect(page.GetByRole(AriaRole.Tablist)).ToHaveAttributeAsync("data-ready", "");
        var history = Tab(page, "History");
        await Tab(page, "Overview").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(history).ToBeFocusedAsync();
        await Expect(history).ToHaveAccessibleDescriptionAsync("Publish the trail first.");
        await Expect(Tip(page, "Publish the trail first.")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await history.ClickAsync(new() { Force = true });
        await Expect(Tab(page, "Overview")).ToHaveAttributeAsync("aria-selected", "true");

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tab(page, "Photos")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldNotBeSelected_WhenItIsDisabledWithAReasonOnAStaticPage(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-disabled-tab");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-script", "");
        await Tab(page, "Overview").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tab(page, "History")).ToBeFocusedAsync();
        await Tab(page, "History").ClickAsync(new() { Force = true });
        await Expect(Tab(page, "Overview")).ToHaveAttributeAsync("aria-selected", "true");

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tab(page, "Photos")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.GetByText("No changes yet.")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NavMenu_ShouldSayWhy_WhenADisabledLinkOrGroupTakesFocus(string browser)
    {
        var page = await OpenAsync(browser, "/disabled-reasons");
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Reports", Exact = true });
        var group = page.GetByRole(AriaRole.Button, new() { Name = "Admin", Exact = true });
        await Expect(link).ToHaveAccessibleDescriptionAsync("Ask an admin for access.");
        await Expect(group).ToHaveAccessibleDescriptionAsync("Only admins can open this.");

        await link.FocusAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Tab");
        await Expect(Tip(page, "Ask an admin for access.")).ToBeVisibleAsync();
        await group.HoverAsync();

        await Expect(Tip(page, "Only admins can open this.")).ToBeVisibleAsync();
        await Expect(Tip(page, "Ask an admin for access.")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowAction_ShouldBeReachedAndSayWhy_WhenItIsDisabledWithAReason(string browser)
    {
        var page = await OpenAsync(browser, "/disabled-reasons");
        await Expect(page.Locator(".tb-data-grid")).ToHaveAttributeAsync("data-ready", "");
        var restore = page.GetByRole(AriaRole.Button, new() { Name = "Restore Cedar Flats", Exact = true });
        var copy = page.GetByRole(AriaRole.Button, new() { Name = "Copy Cedar Flats", Exact = true });
        await copy.FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(restore).ToBeFocusedAsync();
        await Expect(Tip(page, "Cedar Flats isn't archived.")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(copy).ToBeFocusedAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("");
        var actions = await page.Tb().Grid("Hikes").RowActionsAsync(GridRowMatch.Key("Cedar Flats"));
        Assert.Equal([new("Restore", true, false) { DisabledReason = "Cedar Flats isn't archived." },
            new RowActionInfo("Copy", false, false)], actions);
    }

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    private static ILocator Tab(IPage page, string name) =>
        page.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private static ILocator Tip(IPage page, string text) =>
        page.GetByRole(AriaRole.Tooltip, new() { IncludeHidden = true }).Filter(new() { HasText = text });
}
