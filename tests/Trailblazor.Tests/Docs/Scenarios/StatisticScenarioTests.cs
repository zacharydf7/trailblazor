using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class StatisticScenarioTests : BunitContext
{
    public StatisticScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Hikers_ShouldShowTheYearsFigureAndChange_WhenThisYearIsChosen()
    {
        var cut = Render<StatisticDashboardExample>();
        var hikers = cut.Tb().Statistic("Hikers");
        Assert.Equal("12,480", hikers.Value);

        await cut.Tb().ToggleGroup("Period").ChooseAsync("This year");

        Assert.Equal("148,213", hikers.Value);
        // The change as screen readers hear it, with its direction in words rather than an arrow.
        Assert.Equal("up 4.1% from last year", hikers.Delta);
    }
}
