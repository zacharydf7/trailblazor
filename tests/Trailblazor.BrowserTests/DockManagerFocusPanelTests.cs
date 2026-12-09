namespace Trailblazor.BrowserTests;

public class DockManagerFocusPanelTests(BrowserFixture fixture) : DockManagerPage(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FocusPanelAsync_ShouldOpenThePanelWhereItWasAndFocusItsMarkedControl_WhenItIsClosed(
        string browser)
    {
        var page = await OpenFocusAsync(browser);

        await GoTo(page, "find").ClickAsync();

        await Expect(page.GetByLabel("Words")).ToBeFocusedAsync();
        Assert.StartsWith("group find ", await PartsAsync(page));
        var dock = (await page.Locator(".tb-dock").BoundingBoxAsync())!;
        var panel = (await Panel(page, "Find").BoundingBoxAsync())!;
        Assert.InRange(panel.Width / dock.Width, 0.27, 0.31);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FocusPanelAsync_ShouldFocusThePanelsControl_WhenItIsBehindATabOrOnAStripOrFloating(string browser)
    {
        var page = await OpenFocusAsync(browser);

        await GoTo(page, "gear").ClickAsync();
        await Expect(page.GetByLabel("Item")).ToBeFocusedAsync();
        await GoTo(page, "tasks").ClickAsync();
        await Expect(page.GetByLabel("Task", new() { Exact = true })).ToBeFocusedAsync();
        await GoTo(page, "chat").ClickAsync();
        await Expect(page.GetByLabel("Message")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FocusPanelAsync_ShouldFocusThePanel_WhenItHoldsNoControl(string browser)
    {
        var page = await OpenFocusAsync(browser);

        await GoTo(page, "map").ClickAsync();

        await Expect(Panel(page, "Map")).ToBeFocusedAsync();
    }

    private async Task<IPage> OpenFocusAsync(string browser)
    {
        var page = await OpenAsync(browser, "/dock-focus");
        await Expect(page.Locator(".tb-dock")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private static ILocator GoTo(IPage page, string panel) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Go to {panel}" });
}
