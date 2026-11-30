using System.Diagnostics;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The Playwright helpers' Expect reads, which read again until the value matches.
public class SettlingReadsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpectReads_ShouldPassOnceTheValuesSettle_WhenTheAppSetsThemLater(string browser)
    {
        var page = await OpenAsync(browser, "/settling-reads");
        await page.Tb().Button("Settle").ClickAsync();
        var before = await page.Tb().Select("Size").SelectedAsync();

        await page.Tb().Select("Size").ExpectSelectedAsync("Large");
        await page.Tb().TextField("Name").ExpectTextAsync("Ada");
        await page.Tb().Grid("Gear").ExpectRowsAsync(["Tent"], ["Stove"]);
        await page.Tb().Grid("Gear").ExpectRowCountAsync(2);

        Assert.Empty(before);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpectSelected_ShouldThrowWithTheLastChoice_WhenTheChoiceNeverMatches(string browser)
    {
        var page = await OpenAsync(browser, "/settling-reads");
        await page.Tb().Button("Settle").ClickAsync();
        await page.Tb().Select("Size").ExpectSelectedAsync("Large");

        var error = await Assert.ThrowsAsync<TimeoutException>(
            () => page.Tb().Select("Size").ExpectSelectedAsync("Small"));

        Assert.Equal("The wait for the selected options to be \"Small\" timed out after 5 seconds; the last read was "
            + "\"Large\".", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpectRowCount_ShouldThrowWithinTheWait_WhenTheGridIsntThere(string browser)
    {
        var page = await OpenAsync(browser, "/settling-reads");
        var waited = Stopwatch.StartNew();

        await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Grid("Gears").ExpectRowCountAsync(0));

        Assert.InRange(waited.Elapsed, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));
    }
}
