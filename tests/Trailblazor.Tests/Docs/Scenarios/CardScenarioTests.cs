using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class CardScenarioTests : BunitContext
{
    public CardScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task TrailCards_ShouldKeepWhatIsSaved_WhenTheirSaveButtonsAreToggled()
    {
        var cut = Render<CardLinkExample>();

        // Each card's Save button is named for its trail, and toggles.
        await cut.Tb().Button("Save Old mill").ClickAsync();
        await cut.Tb().Button("Save Lake shore").ClickAsync();
        await cut.Tb().Button("Save Old mill").ClickAsync();

        Assert.False(cut.Tb().Button("Save Old mill").IsPressed);
        Assert.True(cut.Tb().Button("Save Lake shore").IsPressed);

        // A click on a card follows its link.
        await cut.Tb().Card("Pine hollow").ClickAsync();
        Assert.EndsWith("#pine-hollow", Services.GetRequiredService<NavigationManager>().Uri);
    }
}
