using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class TourScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tour_ShouldShowEachStepAndTellTheAppItWasCompletedOrSkipped_WhenTakenTwice(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tour/basic");
        await page.Tb().Button("Take the tour").ClickAsync();
        var tour = page.Tb().Tour();
        Assert.Equal("Add a trail", await tour.TitleAsync());

        await tour.NextAsync();
        Assert.Equal("Find trails", await tour.TitleAsync());
        await tour.NextAsync();
        Assert.Equal("See the map", await tour.TitleAsync());

        // On the last step, NextAsync presses Done, which completes the tour.
        await tour.NextAsync();
        Assert.False(await tour.IsOpenAsync());
        await Expect(page.Locator("output")).ToHaveTextAsync("Completed");

        // The example goes back to the first step as the tour ends, so it starts over. SkipAsync ends it early.
        await page.Tb().Button("Take the tour").ClickAsync();
        Assert.Equal("Add a trail", await tour.TitleAsync());
        await tour.SkipAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Skipped");
    }
}
