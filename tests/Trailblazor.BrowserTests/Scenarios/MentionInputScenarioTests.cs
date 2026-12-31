using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class MentionInputScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Comment_ShouldTellTheAppWhoIsMentioned_WhenSuggestionsAreChosenAndTheTextIsChanged(string browser)
    {
        var page = await OpenAsync(browser, "/examples/mention-input/basic");
        var comment = page.Tb().MentionInput("Comment");
        var mentioned = page.Locator("output");

        // TypeAsync replaces the text. When the new text ends in the start of a mention, it waits for the suggestions.
        await comment.TypeAsync("Thanks @an");
        Assert.Equal(["Ana Lopez", "Dan Ng"], await comment.SuggestionsAsync());

        await comment.ChooseAsync("Ana Lopez");
        Assert.Equal("Thanks @Ana Lopez ", await comment.TextAsync());
        await Expect(mentioned).ToHaveTextAsync("Mentioned: @Ana Lopez (u1)");

        // The field has a second trigger, for trails.
        await comment.TypeAsync("Thanks @Ana Lopez for clearing #pine");
        await comment.ChooseAsync("pine-hollow");
        await Expect(mentioned).ToHaveTextAsync("Mentioned: @Ana Lopez (u1), #pine-hollow (t1)");

        // A mention whose text is gone isn't one anymore.
        await comment.TypeAsync("Thanks for clearing the trail");
        await Expect(mentioned).ToHaveTextAsync("Mentioned: no one yet");
    }
}
