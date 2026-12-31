using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class TourScenarioTests : BunitContext
{
    public TourScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Tour_ShouldShowEachStepAndTellTheAppItWasCompletedOrSkipped_WhenTakenTwice()
    {
        var cut = Render<TourExample>();
        await cut.Tb().Button("Take the tour").ClickAsync();
        var tour = cut.Tb().Tour();
        Assert.Equal("Add a trail", tour.Title);

        await tour.NextAsync();
        Assert.Equal("Find trails", tour.Title);
        await tour.NextAsync();
        Assert.Equal("See the map", tour.Title);

        // On the last step, NextAsync presses Done, which completes the tour.
        await tour.NextAsync();
        Assert.False(tour.IsOpen);
        Assert.Equal("Completed", cut.Find("output").TextContent);

        // The example goes back to the first step as the tour ends, so it starts over. SkipAsync ends it early.
        await cut.Tb().Button("Take the tour").ClickAsync();
        Assert.Equal("Add a trail", tour.Title);
        await tour.SkipAsync();
        Assert.Equal("Skipped", cut.Find("output").TextContent);
    }
}
