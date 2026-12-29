using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class BoxedNamesTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldChooseASuggestionByTheNameItReads_WhenItsChipsHaveNoSpaceBetween(
        string browser)
    {
        var page = await OpenAsync(browser, "/boxed-names");
        var permission = page.Tb().Autocomplete("Permission");

        await permission.TypeAsync("Jobs.C");
        var names = await permission.SuggestionsAsync();
        await permission.ChooseAsync("Jobs.C", names[0]);

        Assert.Equal(["Jobs.Cancel Allowed High Risk"], names);
        await Expect(page.Locator("output")).ToHaveTextAsync("Jobs.Cancel");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldReadTheNamesTheBrowserReads_WhenAnOptionsPartsHaveNoSpaceBetween(string browser)
    {
        string[] expected =
        [
            "Jobs Allowed High Risk", "Ridge Easy", "Ridge Easy", "Ridge Easy", "Ridge new", "Guide", "Gui de",
        ];
        var page = await OpenAsync(browser, "/boxed-names");
        var trail = page.Tb().Select("Trail");
        await trail.OpenAsync();

        var names = await trail.OptionsAsync();

        Assert.Equal(expected, names);
        var options = page.GetByRole(AriaRole.Option);
        for (var at = 0; at < expected.Length; at++)
        {
            await Expect(options.Nth(at)).ToHaveAccessibleNameAsync(expected[at]);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Field_ShouldBeFoundByTheLabelItReads_WhenTheLabelHoldsAChip(string browser)
    {
        var page = await OpenAsync(browser, "/boxed-names");

        await page.Tb().Checkbox("Agree New").CheckAsync();

        Assert.Equal("Agree New", await page.Tb().Checkbox("Agree New").LabelAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldBeSelectedByTheNameItReads_WhenItsPartsHaveNoSpaceBetween(string browser)
    {
        var page = await OpenAsync(browser, "/boxed-names");
        var mail = page.Tb().Tabs("Mail");

        Assert.Equal(["Inbox 3", "Sent"], await mail.TabsAsync());
        await mail.SelectAsync("Sent");
        await mail.SelectAsync("Inbox 3");

        Assert.Equal("Inbox 3", await mail.SelectedAsync());
    }
}
