using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The trimmed app is published with full trimming, so these show what an app trimmed that far still runs.
public class TrimmedAppTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldOpenWithItsParametersAndReturnItsResult_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        await page.GetByRole(AriaRole.Button, new() { Name = "Rename the trail" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Rename the trail" });
        var name = dialog.GetByRole(AriaRole.Textbox, new() { Name = "Name" });
        await Expect(name).ToHaveValueAsync("Ridge loop");
        await name.FillAsync("Creek path");
        await name.PressAsync("Tab");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.GetByTestId("name")).ToHaveTextAsync("Creek path");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NumberField_ShouldConvertWhatIsTyped_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        await page.Tb().NumberField("Length in miles").EnterAsync("6.25");

        await Expect(page.GetByTestId("length")).ToHaveTextAsync("6.25");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RichTextEditor_ShouldBindWhatIsTyped_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        await page.Tb().RichTextEditor("Trail notes").EnterAsync("Steep after the bridge");

        await Expect(page.GetByTestId("notes")).ToContainTextAsync("Steep after the bridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenAtItsPoint_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        await page.Tb().Button("Show the trailhead").ClickAsync();

        var popover = page.GetByRole(AriaRole.Dialog, new() { Name = "Trailhead" });
        await Expect(popover).ToBeVisibleAsync();
        Assert.InRange((await popover.BoundingBoxAsync())!.Y, 60, 80);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InteractionTimes_ShouldReachTheApp_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        await page.Tb().Button("Count a hiker").ClickAsync();
        await Expect(page.GetByTestId("hikers")).ToHaveTextAsync("1");
        await InteractionTimingTests.FlushAsync(page);

        await Expect(page.GetByTestId("timed")).ToHaveTextAsync("count-hikers");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Icon_ShouldDrawItsMaterialSymbol_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        var icon = page.GetByRole(AriaRole.Img, new() { Name = "Hiking" });

        await Expect(icon.Locator("path")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Icon_ShouldDrawItsTablerOutlines_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        var icon = page.GetByRole(AriaRole.Img, new() { Name = "Map" });

        await Expect(icon.Locator("g[stroke=currentColor] > path")).ToHaveCountAsync(3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PropertyGrid_ShouldShowANestedObjectsProperties_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);

        await page.Tb().PropertyGrid("Hike").Button("Start").ClickAsync();

        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Town" })).ToHaveValueAsync("Boulder");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PropertyGrid_ShouldGiveEachTypeItsEditor_WhenTheAppIsFullyTrimmed(string browser)
    {
        var page = await OpenTrimmedAppAsync(browser);
        var hike = page.Tb().PropertyGrid("Hike");

        await hike.Select("Guided").ChooseAsync("Yes");
        await hike.DurationField("Duration").EnterAsync("45 min");
        await hike.NumberField("Hikers").EnterAsync("6");

        Assert.Equal("Yes", await hike.Select("Guided").TextAsync());
        Assert.Equal(TimeSpan.FromMinutes(45), await hike.DurationField("Duration").ValueAsync());
        Assert.Equal(6, await hike.NumberField("Hikers").ValueAsync());
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Leaves" })).ToBeVisibleAsync();
    }
}
