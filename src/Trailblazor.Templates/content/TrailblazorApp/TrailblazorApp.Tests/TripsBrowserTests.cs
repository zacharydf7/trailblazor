using Microsoft.Playwright;
using Trailblazor.Testing.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TrailblazorApp.Tests;

public class TripsBrowserTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task Trips_ShouldListTheTrip_WhenATripIsAdded()
    {
        var page = await app.OpenAsync("/trips");

        await page.Tb().TextField("Trail").EnterAsync("Fern Gully");
        await page.Tb().Select("Difficulty").ChooseAsync("Moderate");
        await page.Tb().Button("Add trip").ClickAsync();

        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Planned trips" }))
            .ToHaveTextAsync("Fern Gully (Moderate)");
        await page.Tb().Toasts.WaitForAsync("Fern Gully added.");
    }
}
