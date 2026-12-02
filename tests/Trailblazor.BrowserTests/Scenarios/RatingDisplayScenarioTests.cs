using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class RatingDisplayScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RidgeLoop_ShouldShowTheNewAverage_WhenAFiveStarRatingIsPosted(string browser)
    {
        var page = await OpenAsync(browser, "/examples/rating-display/review");
        var average = page.Tb().RatingDisplay();
        Assert.Equal("4.3 (6 reviews)", await average.TextAsync());

        await page.Tb().Rating("Your rating").RateAsync(5);
        await page.Tb().Button("Post rating").ClickAsync();
        await Expect(page.GetByText("Thanks for rating the ridge loop.")).ToBeVisibleAsync();

        // The stars show the average rounded to a tenth, and the text beside them the new count.
        Assert.Equal(4.4, await average.ValueAsync());
        Assert.Equal("4.4 (7 reviews)", await average.TextAsync());
    }
}
