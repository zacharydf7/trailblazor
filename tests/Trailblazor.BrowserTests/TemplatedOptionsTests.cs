using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TemplatedOptionsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldChooseAnOptionByItsItemsText_WhenATemplateOrColumnsDrawIt(string browser)
    {
        var page = await OpenAsync(browser, "/templated-options");
        var permission = page.Tb().Autocomplete("Permission");

        await permission.ChooseAsync("Cancel", "Jobs.Cancel");
        var other = await permission.SuggestionAsync("Jobs.CancelAll");
        await page.Tb().Autocomplete("Trail").ChooseAsync("pine", "Pine \"Old\" Loop");
        var comment = page.Tb().MentionInput("Comment");
        await comment.TypeAsync("Thanks @an");
        await comment.ChooseAsync("Andy Moss");
        await page.Tb().RichTextEditor("Notes").MentionAsync("Ask @an", "Andy Moss");
        var picks = page.Tb().CommandPalette("Picks");
        await picks.OpenAsync();
        await picks.ChooseAsync("Cedar falls");

        Assert.Equal(["Jobs.Cancel High risk", "Jobs.CancelAll High risk"], await permission.SuggestionsAsync());
        Assert.False(other.Chosen);
        await Expect(page.GetByTestId("chosen"))
            .ToHaveTextAsync("Jobs.Cancel; Pine \"Old\" Loop; Thanks @Andy Moss ; Cedar falls");
        await Expect(page.GetByTestId("notes")).ToContainTextAsync("Andy Moss");
    }
}
