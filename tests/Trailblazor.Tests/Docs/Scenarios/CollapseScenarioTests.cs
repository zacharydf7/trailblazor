using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class CollapseScenarioTests : BunitContext
{
    public CollapseScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task AdvancedFilters_ShouldNarrowTheTrails_WhenOpenedAndADifficultyIsChosen()
    {
        var cut = Render<CollapseFilterExample>();
        var filters = cut.Tb().Button("Advanced filters");
        // A closed collapse keeps its content in the markup, inert.
        Assert.True(cut.Find("#trail-filters").HasAttribute("inert"));

        await filters.ClickAsync();
        Assert.Equal("true", filters.Element.GetAttribute("aria-expanded"));
        await cut.Tb().Select("Difficulty").ChooseAsync("Hard");
        await cut.Tb().Button("Done").ClickAsync();

        Assert.Equal("false", filters.Element.GetAttribute("aria-expanded"));
        Assert.Contains("2 of 5 trails match", cut.Markup);
    }
}
