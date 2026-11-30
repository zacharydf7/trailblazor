using Bunit;
using Trailblazor.Testing;
#if (UseWebAssembly)
using TrailblazorApp.Client.Pages;
#else
using TrailblazorApp.Components.Pages;
#endif

namespace TrailblazorApp.Tests;

public class TripsPageTests : BunitContext
{
    public TripsPageTests() => this.AddTrailblazor();

    [Fact]
    public async Task Trips_ShouldListTheTrip_WhenATripIsAdded()
    {
        var cut = Render<Trips>();

        await cut.Tb().TextField("Trail").EnterAsync("Fern Gully");
        await cut.Tb().Select("Difficulty").ChooseAsync("Moderate");
        await cut.Tb().Button("Add trip").ClickAsync();

        Assert.Equal("Fern Gully (Moderate)", cut.Find("li").TextContent);
    }
}
