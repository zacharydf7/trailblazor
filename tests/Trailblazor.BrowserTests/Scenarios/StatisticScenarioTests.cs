using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class StatisticScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hikers_ShouldShowTheYearsFigureAndChange_WhenThisYearIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/statistic/dashboard");
        var hikers = page.Tb().Statistic("Hikers");
        Assert.Equal("12,480", await hikers.ValueAsync());

        await page.Tb().ToggleGroup("Period").ChooseAsync("This year");

        Assert.Equal("148,213", await hikers.ValueAsync());
        // The change as screen readers hear it, with its direction in words rather than an arrow.
        Assert.Equal("up 4.1% from last year", await hikers.DeltaAsync());
    }
}
