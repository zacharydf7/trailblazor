namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class HideScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TrailConditions_ShouldShowCardsInPlaceOfTheTable_WhenTheWindowIsAPhonesWidth(string browser)
    {
        var page = await OpenAsync(browser, "/examples/hide/media-query");
        await Expect(page.GetByRole(AriaRole.Table, new() { Name = "Trail conditions" })).ToBeVisibleAsync();

        await page.SetViewportSizeAsync(390, 844);

        // The media query renders only the cards, so the table is gone from the page.
        await Expect(page.GetByRole(AriaRole.Table)).ToHaveCountAsync(0);
        var trails = page.GetByRole(AriaRole.List, new() { Name = "Trail conditions" });
        await Expect(trails.GetByRole(AriaRole.Heading))
            .ToHaveTextAsync(["Pine Hollow loop", "Summit Gate", "Lake camp path"]);
    }
}
