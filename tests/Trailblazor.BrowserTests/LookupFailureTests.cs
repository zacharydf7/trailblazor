using System.Diagnostics;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A Playwright helper that finds a button or link by a name nothing has gives up after a short wait and lists the names
// that are there, rather than waiting out the action's 30 seconds.
public class LookupFailureTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldFailWithinTheShortWaitAndListTheButtons_WhenNoneHasTheName(string browser)
    {
        var page = await OpenAsync(browser, "/button-busy");
        var waited = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Button("Sav").ClickAsync());

        Assert.InRange(waited.Elapsed, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));
        Assert.Equal("No button named \"Sav\" appeared within 5 seconds. The buttons are named: \"Save\", \"Publish\", "
            + "\"Refresh\", \"Delete\", \"Send code\".", error.Message);
        Assert.False(await page.Tb().Button("Save").IsBusyAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Link_ShouldFailWithinTheShortWaitAndListTheLinks_WhenNoneHasTheName(string browser)
    {
        var page = await OpenAsync(browser, "/link");

        var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Link("Trail guide").ClickAsync());

        Assert.StartsWith("No link named \"Trail guide\" appeared within 5 seconds. The links are named: "
            + "\"Trail guides\", ", error.Message);
        Assert.Contains("\"Open dialogs\"", error.Message);
    }
}
