using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.BrowserTests;

public class FillTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldFillItsContainerAndScrollOnlyItsGridsRows_WhenItHoldsAFillingGrid(string browser)
    {
        var page = await OpenAsync(browser, "/fill");
        await AssertFillsAsync(page.GetByRole(AriaRole.Tabpanel, new() { Name = "Stops" }), "Stops");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open stops" }).ClickAsync();

        await AssertFillsAsync(page.GetByRole(AriaRole.Dialog, new() { Name = "Trip stops" })
            .Locator("[data-part=body]"), "Dialog stops");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldFollowItsLink_WhenTheContentOfAFillingCardIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/fill");
        var text = page.GetByText("The path follows the creek.");
        await text.ScrollIntoViewIfNeededAsync();
        var box = await BoxAsync(text);

        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await Expect(page).ToHaveURLAsync(new Regex("/fill#creek$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EmptyState_ShouldCenterItselfInItsPane_WhenItFills(string browser)
    {
        var page = await OpenAsync(browser, "/fill");
        var pane = await BoxAsync(page.GetByTestId("pane"));
        var top = await BoxAsync(page.GetByRole(AriaRole.Heading, new() { Name = "No trail chosen" }));
        var bottom = await BoxAsync(page.GetByText("Pick one from the list."));

        Assert.Equal(pane.Y + pane.Height / 2, (top.Y + bottom.Y + bottom.Height) / 2, 3f);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Actions_ShouldGiveProgressTheRoomBesideTheButtonsAndAMessageItsOwnRow_WhenGivenThem(
        string browser)
    {
        var page = await OpenAsync(browser, "/fill");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open upload" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Upload" });
        var progress = await BoxAsync(dialog.GetByRole(AriaRole.Progressbar));
        var cancel = await BoxAsync(dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }));
        Assert.True(progress.Width > 150, $"The progress bar is {progress.Width}px wide.");
        Assert.True(progress.X + progress.Width <= cancel.X);
        await Expect(dialog.Locator("[data-part=actions-message]")).ToBeHiddenAsync();

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        var alert = await BoxAsync(dialog.Locator("[data-part=actions-message] [role=alert]"));
        var save = await BoxAsync(dialog.GetByRole(AriaRole.Button, new() { Name = "Save" }));
        Assert.Equal(progress.X, alert.X, 1f);
        Assert.Equal(save.X + save.Width, alert.X + alert.Width, 1f);
        Assert.True(alert.Y + alert.Height <= save.Y);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Host_ShouldKeepTheActionsAtItsBottom_WhenItFillsADockPanel(string browser)
    {
        var page = await OpenAsync(browser, "/fill");

        foreach (var name in new[] { "Short", "Long" })
        {
            var panel = page.GetByRole(AriaRole.Tabpanel, new() { Name = name });
            var box = await BoxAsync(panel);
            var actions = await BoxAsync(panel.Locator("[data-part=actions]"));
            Assert.Equal(box.Y + box.Height, actions.Y + actions.Height, 2f);
            Assert.Equal(box.Width, actions.Width, 2f);
        }

        // A host that doesn't fill has no padding, so its actions keep within it instead.
        var plain = page.GetByTestId("plain");
        Assert.Equal(await BoxWidthAsync(plain), await BoxWidthAsync(plain.Locator("[data-part=actions]")), 1f);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Host_ShouldKeepASpaceAboveItsActions_WhenItsContentScrolls(string browser)
    {
        var page = await OpenAsync(browser, "/fill");
        var panel = page.GetByRole(AriaRole.Tabpanel, new() { Name = "Long" });
        await panel.Locator(".tb-dialog-content--fill").EvaluateAsync("host => host.scrollTop = host.scrollHeight");

        var last = await BoxAsync(panel.GetByLabel("Field 12", new() { Exact = true }));
        var actions = await BoxAsync(panel.Locator("[data-part=actions]"));

        Assert.InRange(actions.Y - last.Y - last.Height, 18, 24);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Host_ShouldScrollAFocusedFieldClearOfTheActions_WhenAMessageMakesThemTaller(string browser)
    {
        var page = await OpenAsync(browser, "/fill");
        var panel = page.GetByRole(AriaRole.Tabpanel, new() { Name = "Long" });
        await panel.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Expect(panel.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await panel.GetByLabel("Field 1", new() { Exact = true }).FocusAsync();

        for (var field = 2; field <= 8; field++)
        {
            await page.Keyboard.PressAsync("Tab");

            var input = panel.GetByLabel($"Field {field}", new() { Exact = true });
            await Expect(input).ToBeFocusedAsync();
            var box = await BoxAsync(input);
            var actions = await BoxAsync(panel.Locator("[data-part=actions]"));
            Assert.True(box.Y + box.Height <= actions.Y + 1,
                $"Field {field} ends at {box.Y + box.Height}, below the top of the actions at {actions.Y}.");
        }
    }

    // The card reaches its container's bottom, its actions sit inside it, and its rows scroll while its content doesn't.
    private static async Task AssertFillsAsync(ILocator container, string card)
    {
        var article = container.GetByRole(AriaRole.Article, new() { Name = card });
        await Expect(article).ToBeVisibleAsync();
        var outside = await container.EvaluateAsync<float>(
            "box => box.getBoundingClientRect().bottom - parseFloat(getComputedStyle(box).paddingBottom)");
        var inside = await BoxAsync(article);
        Assert.Equal(outside, inside.Y + inside.Height, 2f);
        var add = await BoxAsync(article.GetByRole(AriaRole.Button, new() { Name = "Add a stop" }));
        Assert.True(add.Y + add.Height <= inside.Y + inside.Height);
        var content = article.Locator("[data-part=content]").First;
        Assert.True(await content.EvaluateAsync<bool>("part => part.scrollHeight <= part.clientHeight"));
        Assert.True(await article.Locator(".tb-data-grid__scroll")
            .EvaluateAsync<bool>("rows => rows.scrollHeight > rows.clientHeight + 100"));
    }

    private static async Task<float> BoxWidthAsync(ILocator locator) => (await BoxAsync(locator)).Width;

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        (await locator.BoundingBoxAsync())!;
}
