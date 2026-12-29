using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class PopupRemovedTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldReportItsClose_WhenItsItemRemovesIt(string browser)
    {
        var page = await OpenAsync(browser, "/popup-removed");
        await page.Tb().Menu("Trail").OpenAsync();

        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContextMenu_ShouldReportItsClose_WhenItsItemRemovesIt(string browser)
    {
        var page = await OpenAsync(browser, "/popup-removed");
        await Expect(page.Locator(".tb-context-menu")).ToHaveAttributeAsync("data-ready", "");
        await page.GetByText("Ridge hut").ClickAsync(new() { Button = MouseButton.Right });

        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Remove hut" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldReportItsClose_WhenItsChoiceRemovesIt(string browser)
    {
        var page = await OpenAsync(browser, "/popup-removed");
        await page.Tb().Select("Region").OpenAsync();

        await page.GetByRole(AriaRole.Option, new() { Name = "Olympics" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("opened removed closed");
    }
}
