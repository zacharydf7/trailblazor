using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class ErrorBoundaryScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TrailReport_ShouldShow_WhenRetriedAfterTheFirstReadFails(string browser)
    {
        var page = await OpenAsync(browser, "/examples/error-boundary/basic");
        var boundary = page.Tb().ErrorBoundary();
        Assert.Equal("Something went wrong.", await boundary.MessageAsync());

        // Retry renders the report again, which reads it a second time.
        await boundary.RetryAsync();

        await Expect(page.GetByText("Pine Hollow loop is dry")).ToBeVisibleAsync();
        // OnRecovered moves focus to the report, as the Retry button left with the message.
        await Expect(page.Locator(":focus")).ToContainTextAsync("Pine Hollow loop is dry");
    }
}
