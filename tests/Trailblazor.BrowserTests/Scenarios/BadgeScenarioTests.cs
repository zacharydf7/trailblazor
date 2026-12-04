using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class BadgeScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Inbox_ShouldHideItsCount_WhenEverythingIsMarkedRead(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge/visible");
        // The badge is hidden from screen readers, so the button's AriaLabel says the count.
        Assert.Equal(5, await page.Tb().Badge("Inbox, 5 unread").CountAsync());

        await page.Tb().Button("Mark all read").ClickAsync();

        Assert.False(await page.Tb().Badge("Inbox").IsShownAsync());
    }
}
