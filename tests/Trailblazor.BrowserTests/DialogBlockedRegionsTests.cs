namespace Trailblazor.BrowserTests;

// Non-modal dialogs that block chosen parts of the page, and focus going back to an opener the app blocked.
public class DialogBlockedRegionsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static Task<bool> IsInertAsync(ILocator element) =>
        element.EvaluateAsync<bool>("element => element.closest('[inert]') !== null");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldBlockItsRegionsUntilItCloses_WhenItHasBlockedRegions(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-blocked-regions");
        await Button(page, "Find").ClickAsync();
        var find = page.GetByRole(AriaRole.Dialog, new() { Name = "Find" });
        await Expect(find.GetByLabel("Name")).ToBeFocusedAsync();

        Assert.True(await IsInertAsync(Button(page, "Find")));
        Assert.False(await IsInertAsync(page.GetByLabel("Document")));
        await page.GetByLabel("Document").FillAsync("Draft");
        await find.GetByLabel("Name").FillAsync("Cedar");
        await find.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("Cedar");
        await Expect(Button(page, "Find")).ToBeFocusedAsync();
        Assert.False(await IsInertAsync(Button(page, "Inline find")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldLeaveRegionsHoldingItOrInsideItUsable_WhenItBlocksThem(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-blocked-regions");
        await Button(page, "Inline find").ClickAsync();
        var find = page.GetByRole(AriaRole.Dialog, new() { Name = "Inline find" });
        await find.GetByRole(AriaRole.Button, new() { Name = "Next" }).ClickAsync();

        await Expect(find.GetByTestId("next")).ToHaveTextAsync("1");
        Assert.True(await IsInertAsync(Button(page, "Find")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldGiveFocusBackOnceTheAppFreesTheOpener_WhenTheOpenerIsInertAsItCloses(
        string browser)
    {
        var page = await OpenAsync(browser, "/dialog-blocked-regions");
        await Button(page, "Replace").ClickAsync();
        var replace = page.GetByRole(AriaRole.Dialog, new() { Name = "Replace" });
        await Expect(replace.GetByLabel("Name")).ToBeFocusedAsync();
        Assert.True(await IsInertAsync(Button(page, "Replace")));

        await replace.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(Button(page, "Replace")).ToBeFocusedAsync();
        Assert.False(await IsInertAsync(Button(page, "Replace")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldLeaveFocusWhereTheUserMovedIt_WhenTheAppFreesTheOpenerAfterThat(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-blocked-regions");
        await Button(page, "Replace later").ClickAsync();
        var replace = page.GetByRole(AriaRole.Dialog, new() { Name = "Replace later" });
        await replace.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Expect(replace).ToBeHiddenAsync();
        await page.GetByLabel("Document").ClickAsync();

        // A dispatched click leaves focus in the document, where the user moved it.
        await Button(page, "Free").DispatchEventAsync("click");

        await Expect(page.Locator("[inert]")).ToHaveCountAsync(0);
        await Expect(page.GetByLabel("Document")).ToBeFocusedAsync();
    }
}
