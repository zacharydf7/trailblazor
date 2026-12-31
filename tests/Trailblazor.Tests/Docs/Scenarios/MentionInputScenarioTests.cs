using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class MentionInputScenarioTests : BunitContext
{
    public MentionInputScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Comment_ShouldTellTheAppWhoIsMentioned_WhenSuggestionsAreChosenAndTheTextIsChanged()
    {
        var cut = Render<MentionInputExample>();
        var comment = cut.Tb().MentionInput("Comment");
        var mentioned = cut.Find("output");

        // TypeAsync replaces the text. When the new text ends in the start of a mention, it waits for the suggestions.
        await comment.TypeAsync("Thanks @an");
        Assert.Equal(["Ana Lopez", "Dan Ng"], comment.Suggestions);

        await comment.ChooseAsync("Ana Lopez");
        Assert.Equal("Thanks @Ana Lopez ", comment.Text);
        Assert.Equal("Mentioned: @Ana Lopez (u1)", mentioned.TextContent);

        // The field has a second trigger, for trails.
        await comment.TypeAsync("Thanks @Ana Lopez for clearing #pine");
        await comment.ChooseAsync("pine-hollow");
        Assert.Equal("Mentioned: @Ana Lopez (u1), #pine-hollow (t1)", mentioned.TextContent);

        // A mention whose text is gone isn't one anymore.
        await comment.TypeAsync("Thanks for clearing the trail");
        Assert.Equal("Mentioned: no one yet", mentioned.TextContent);
    }
}
