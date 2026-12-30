using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// What the Playwright helpers read from a component, and those that open, clear or type into a field. HelperReadTests in
// the unit tests covers the bUnit helpers.
public class HelperReadTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Page = "/fixtures/helper-reads";
    private static readonly DateOnly June = new(2027, 6, 3);
    private static readonly DateOnly August = new(2027, 8, 21);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldReadWhatItHolds_WhenItTakesOneDateARangeOrSeveral(string browser)
    {
        var page = await OpenAsync(browser, Page);
        var (one, range, several) = (page.Tb().Calendar("Start"), page.Tb().Calendar("Trip"), page.Tb().Calendar("Days"));

        Assert.Equal(August, await one.ValueAsync());
        Assert.Equal((June, June.AddDays(6)), await range.RangeAsync());
        Assert.Equal([August, June], await several.DatesAsync());
        Assert.Contains("with RangeAsync", (await Assert.ThrowsAsync<InvalidOperationException>(range.ValueAsync)).Message);
        Assert.Contains("with DatesAsync", (await Assert.ThrowsAsync<InvalidOperationException>(several.RangeAsync)).Message);
        Assert.Contains("with ValueAsync", (await Assert.ThrowsAsync<InvalidOperationException>(one.DatesAsync)).Message);

        await one.ChooseAsync(June);
        Assert.Equal(June, await one.ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldReadWhatItHolds_WhenItIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-calendar");
        var third = new DateOnly(2026, 6, 3);

        Assert.Equal(third, await page.Tb().Calendar("Hike date").ValueAsync());
        Assert.Equal((third, new DateOnly(2026, 6, 5)), await page.Tb().Calendar("Stay").RangeAsync());
        Assert.Equal([third, new DateOnly(2026, 6, 10)], await page.Tb().Calendar("Volunteer days").DatesAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Fields_ShouldClearAndTakeTextTheyCantRead_WhenTheHelpersAreUsed(string browser)
    {
        var page = await OpenAsync(browser, Page);
        var (trail, color, leave) = (page.Tb().TreeSelect("Trail"), page.Tb().ColorPicker("Trail color"),
            page.Tb().TimePicker("Leave at"));

        await trail.ClearAsync();
        Assert.Null(await trail.TextAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(trail.ClearAsync);

        await color.ClearAsync();
        Assert.Null(await color.ValueAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(color.ClearAsync);

        await leave.EnterAsync("25:99");
        Assert.NotNull(await leave.ErrorAsync());
        Assert.Equal(new TimeOnly(8, 30), await leave.ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldSayWhatIsDisabled_WhenOneOfTwoIs(string browser)
    {
        var page = await OpenAsync(browser, Page);
        var tb = page.Tb();

        // Its buttons move into the overflow menu, which the server may not have filled yet.
        Assert.True(await tb.Toolbar("Narrow").IsDisabledAsync("Off"));
        Assert.True(await tb.Link("Off").IsDisabledAsync());
        Assert.True(await tb.Link("Off map").IsDisabledAsync());
        Assert.False(await tb.Link("On").IsDisabledAsync());
        Assert.True(await tb.Chip("Off").IsDisabledAsync());
        Assert.False(await tb.Chip("On").IsDisabledAsync());
        Assert.True(await tb.List("Group").IsDisabledAsync("Off map"));
        foreach (var isDisabled in new Func<string, Task<bool>>[]
        {
            tb.ToggleGroup("Group").IsDisabledAsync, tb.Toolbar("Group").IsDisabledAsync,
            tb.Toolbar("Narrow").IsDisabledAsync, tb.Tabs("Group").IsDisabledAsync, tb.Ribbon("Ribbon").IsDisabledAsync,
            tb.Ribbon("Collapsed ribbon").IsDisabledAsync, tb.List("Group").IsDisabledAsync,
            name => tb.Menu("Actions").IsDisabledAsync(name),
        })
        {
            Assert.True(await isDisabled("Off"));
            Assert.False(await isDisabled("On"));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menus_ShouldListTheirItemsAndASubmenus_WhenTheHelpersAreUsed(string browser)
    {
        var page = await OpenAsync(browser, Page);
        var menu = page.Tb().ContextMenu("Trail actions").On("ridge");

        Assert.Equal(["On", "Off", "Move to"], await page.Tb().Menu("Actions").ItemsAsync());
        Assert.Equal(["Archive"], await page.Tb().Menu("Actions").ItemsAsync("Move to"));
        Assert.False(await page.Tb().Menu("Actions").IsOpenAsync());

        Assert.Equal(["On", "Off", "Move to"], await menu.ItemsAsync());
        Assert.Equal(["Archive"], await menu.ItemsAsync("Move to"));
        Assert.True(await menu.IsDisabledAsync("Off"));
        Assert.False(await menu.IsDisabledAsync("Move to", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => menu.IsDisabledAsync("Print"));

        // Each read opens the menu and closes it again, even when it throws.
        await Expect(page.Locator("output")).ToHaveTextAsync("1010101010");
    }
}
