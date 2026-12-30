using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class PopupRemovedTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // In WebAssembly the popup is gone before the browser reports its close; on a server it's still there.
    public static MatrixTheoryData<string, string> Modes =>
        new(AllBrowsers.Names, ["server", "webassembly"]);

    [Theory, MemberData(nameof(Modes))]
    public async Task Menu_ShouldReportItsClose_WhenItsItemRemovesIt(string browser, string mode)
    {
        var page = await OpenAsync(browser, $"/popup-removed?mode={mode}");
        await page.Tb().Menu("Trail").OpenAsync();

        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }

    [Theory, MemberData(nameof(Modes))]
    public async Task ContextMenu_ShouldReportItsClose_WhenItsItemRemovesIt(string browser, string mode)
    {
        var page = await OpenAsync(browser, $"/popup-removed?mode={mode}");
        await Expect(page.Locator(".tb-context-menu")).ToHaveAttributeAsync("data-ready", "");
        await page.GetByText("Ridge hut").ClickAsync(new() { Button = MouseButton.Right });

        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Remove hut" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }

    [Theory, MemberData(nameof(Modes))]
    public async Task Select_ShouldReportItsClose_WhenItsChoiceRemovesIt(string browser, string mode)
    {
        var page = await OpenAsync(browser, $"/popup-removed?mode={mode}");
        await page.Tb().Select("Region").OpenAsync();

        await page.GetByRole(AriaRole.Option, new() { Name = "Olympics" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }

    [Theory, MemberData(nameof(Modes))]
    public async Task Cascader_ShouldReportItsClose_WhenItsChoiceRemovesIt(string browser, string mode)
    {
        var page = await OpenAsync(browser, $"/popup-removed?mode={mode}");
        await page.Tb().Cascader("Trailhead").OpenAsync();

        await page.GetByRole(AriaRole.Option, new() { Name = "River valley" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }
}
