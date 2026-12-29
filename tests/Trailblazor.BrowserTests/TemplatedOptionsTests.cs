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
        await picks.ChooseAsync("Pine loop");

        Assert.Equal(["Jobs.Cancel High risk", "Jobs.CancelAll High risk"], await permission.SuggestionsAsync());
        Assert.False(other.Chosen);
        await Expect(page.GetByTestId("chosen"))
            .ToHaveTextAsync("Jobs.Cancel; Pine \"Old\" Loop; Thanks @Andy Moss ; Pine loop");
        await Expect(page.GetByTestId("notes")).ToContainTextAsync("Andy Moss");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldNameTheOptions_WhenTwoShareATextOrAName(string browser)
    {
        var page = await OpenAsync(browser, "/templated-options");
        var same = page.Tb().Autocomplete("Same text");
        await same.TypeAsync("ridge");
        var picks = page.Tb().CommandPalette("Picks");
        await picks.OpenAsync();

        var command = await Assert.ThrowsAsync<InvalidOperationException>(() => picks.ChooseAsync("Cedar"));
        var named = await Assert.ThrowsAsync<InvalidOperationException>(() => picks.ChooseAsync("Elk new"));
        var suggestion = await Assert.ThrowsAsync<InvalidOperationException>(() => same.SuggestionAsync("Ridge"));

        Assert.Equal("2 options have the text \"Cedar\"; give the whole name of one: \"Cedar falls new\", "
            + "\"Cedar gate new\".", command.Message);
        Assert.Equal("2 options read \"Elk new\"; give each option a name of its own.", named.Message);
        Assert.Equal("2 options have the text \"Ridge\"; give the whole name of one: \"Ridge north\", \"Ridge south\".",
            suggestion.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldKeepTheTypedText_WhenATemplatedSuggestionIsClickedInALockedField(string browser)
    {
        var page = await OpenAsync(browser, "/templated-options");
        var trail = page.Tb().Autocomplete("Locked trail");
        await trail.TypeAsync("pine");
        var input = page.GetByRole(AriaRole.Combobox, new() { Name = "Locked trail" });
        await Expect(input).Not.ToBeEditableAsync();

        await page.GetByRole(AriaRole.Option, new() { Name = "Pine Loop, open" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(0);
        await Expect(input).ToHaveValueAsync("pine");
    }
}
