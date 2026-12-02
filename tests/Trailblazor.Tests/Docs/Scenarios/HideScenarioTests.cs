using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class HideScenarioTests : BunitContext
{
    public HideScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task TrailConditions_ShouldShowCardsInPlaceOfTheTable_WhenTheWindowIsAPhonesWidth()
    {
        var cut = Render<MediaQueryExample>();
        var browser = Services.GetRequiredService<FakeBrowserService>();

        // The media query asks the fake browser, whose window is 1280 by 720 until a test resizes it.
        await cut.InvokeAsync(() => browser.ResizeAsync(390, 844));

        Assert.Empty(cut.FindAll("table"));
        var trails = cut.Find("ul[aria-label='Trail conditions']");
        Assert.Equal(["Pine Hollow loop", "Summit Gate", "Lake camp path"],
            trails.QuerySelectorAll("[data-part=title]").Select(title => title.TextContent));
    }
}
