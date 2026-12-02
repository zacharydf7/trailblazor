using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class RatingDisplayScenarioTests : BunitContext
{
    public RatingDisplayScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task RidgeLoop_ShouldShowTheNewAverage_WhenAFiveStarRatingIsPosted()
    {
        var cut = Render<RatingDisplayReviewExample>();
        var average = cut.Tb().RatingDisplay();
        Assert.Equal("4.3 (6 reviews)", average.Text);

        await cut.Tb().Rating("Your rating").RateAsync(5);
        await cut.Tb().Button("Post rating").ClickAsync();

        // The stars show the average rounded to a tenth, and the text beside them the new count.
        Assert.Equal(4.4, average.Value);
        Assert.Equal("4.4 (7 reviews)", average.Text);
    }
}
