using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Dragging holds the pointer, which Firefox can leak into parallel pages, so it runs with the other drag tests.
[Collection(nameof(PointerDrags))]
public class DockManagerChangeGuardTests(BrowserFixture fixture) : DockManagerPage(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dock_ShouldKeepItsLayout_WhenCanChangeLayoutRefusesADragACloseAndAMaximize(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dock-manager");
        // The page's locked example has panels with the same names.
        var desk = page.GetByRole(AriaRole.Group, new() { Name = "Ranger desk", Exact = true });
        await Expect(desk).ToHaveAttributeAsync("data-ready", "");
        await desk.ScrollIntoViewIfNeededAsync();
        var gear = (await DeskTab(desk, "Gear").BoundingBoxAsync())!;
        var weather = (await DeskTab(desk, "Weather").BoundingBoxAsync())!;

        // Dropped past the middle of Weather's tab, Gear would join its group and show in front of it.
        await page.Mouse.MoveAsync(gear.X + gear.Width / 2, gear.Y + gear.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(weather.X + weather.Width * 0.75f, weather.Y + weather.Height / 2,
            new() { Steps = 6 });
        await CommitAsync(desk, () => page.Mouse.UpAsync());
        await Expect(page.GetByText("Weather stays docked and showing, so the layout was kept.")).ToBeVisibleAsync();
        await ExpectKeptAsync(desk);

        await DeskTab(desk, "Weather").FocusAsync();
        await CommitAsync(desk, () => page.Keyboard.PressAsync("Delete"));
        await ExpectKeptAsync(desk);

        // A double click counts as two selects of Route, which shows already, and a maximize of its group.
        await DeskTab(desk, "Route").DblClickAsync();
        await Expect(desk).ToHaveAttributeAsync("data-commits", "5");
        await ExpectKeptAsync(desk);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldReturnWithTheLayoutKept_WhenCanChangeLayoutRefusesTheirChanges(string browser)
    {
        var page = await OpenAsync(browser, "/dock-refusals");
        var dock = page.Tb().Dock("Trip");
        var trip = page.GetByRole(AriaRole.Group, new() { Name = "Trip", Exact = true });
        await Expect(trip).ToHaveAttributeAsync("data-ready", "");
        var size = await dock.SizeAsync("Resize Notes");

        await dock.SelectAsync("Map");
        await dock.RevealAsync("Tools");
        await dock.ResizeAsync("Resize Notes", size + 10);

        Assert.Equal(["Notes", "Search"], await dock.ShowingAsync());
        Assert.Equal(size, await dock.SizeAsync("Resize Notes"));
        await Expect(trip).Not.ToHaveAttributeAsync("data-refused", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeAsync_ShouldReachThePercent_WhenCanChangeLayoutTakesAWhileToAllowEachPress(string browser)
    {
        var page = await OpenAsync(browser, "/dock-refusals");
        var dock = page.Tb().Dock("Slow trip");

        // Two presses with Shift and three without.
        await dock.ResizeAsync("Resize Gear", 27);

        Assert.Equal(27, await dock.SizeAsync("Resize Gear"));
    }

    private static ILocator DeskTab(ILocator desk, string name) =>
        desk.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private static async Task ExpectKeptAsync(ILocator desk)
    {
        var groups = desk.Locator("[data-part=group]");
        await Expect(groups).ToHaveCountAsync(2);
        await Expect(groups.Nth(0).GetByRole(AriaRole.Tab)).ToHaveCountAsync(2);
        await Expect(groups.Nth(1).GetByRole(AriaRole.Tab)).ToHaveCountAsync(1);
        await Expect(DeskTab(desk, "Weather")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(desk.Locator("[data-part=group][data-maximized]")).ToHaveCountAsync(0);
    }

    // Does something the dock counts as one finished action, and waits for the count.
    private static async Task CommitAsync(ILocator desk, Func<Task> act)
    {
        var commits = int.Parse((await desk.GetAttributeAsync("data-commits"))!, CultureInfo.InvariantCulture);
        await act();
        await Expect(desk).ToHaveAttributeAsync("data-commits", (commits + 1).ToString(CultureInfo.InvariantCulture));
    }
}
