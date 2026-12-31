using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class LocatedFieldTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldWorkTheFieldTheyAreGiven_WhenTheAppDrawsTheLabelItself(string browser)
    {
        var page = await OpenAsync(browser, "/drawn-labels");
        var tb = page.Tb();

        await tb.Slider(page.Locator("#pace")).SetAsync(40);
        await tb.RangeSlider(page.Locator("#elevation")).SetAsync(20, 60);
        await tb.DatePicker(page.Locator("#departure")).ChooseAsync(new DateOnly(2026, 5, 2));
        await tb.Checkbox(page.Locator("#terms")).CheckAsync();
        await tb.Switch(page.Locator("#alerts")).CheckAsync();
        await tb.CheckboxGroup(page.Locator("#gear")).CheckAsync("Rope");
        await tb.RadioGroup(page.Locator("#route")).ChooseAsync("Ridge");
        await tb.Rating(page.Locator("#effort")).RateAsync(3);
        await tb.ToggleGroup(page.Locator("#view")).ChooseAsync("Map");
        await tb.TagInput(page.Locator("#tags")).AddAsync("Shade");
        await tb.RichTextEditor(page.Locator("#notes")).EnterAsync("<p>Bring water</p>");

        Assert.Equal(40, await tb.Slider(page.Locator("#pace")).ValueAsync());
        Assert.Equal((20m, 60m), await tb.RangeSlider(page.Locator("#elevation")).RangeAsync());
        Assert.Equal(new DateOnly(2026, 5, 2), await tb.DatePicker(page.Locator("#departure")).ValueAsync());
        Assert.True(await tb.Checkbox(page.Locator("#terms")).IsCheckedAsync());
        Assert.True(await tb.Switch(page.Locator("#alerts")).IsCheckedAsync());
        Assert.Equal(["Rope"], await tb.CheckboxGroup(page.Locator("#gear")).CheckedAsync());
        Assert.Equal("Ridge", await tb.RadioGroup(page.Locator("#route")).CheckedAsync());
        Assert.Equal(3, await tb.Rating(page.Locator("#effort")).ValueAsync());
        Assert.Equal(["Map"], await tb.ToggleGroup(page.Locator("#view")).PressedAsync());
        Assert.Equal(["Shade"], await tb.TagInput(page.Locator("#tags")).TagsAsync());
        await Expect(tb.RichTextEditor(page.Locator("#notes")).Input).ToHaveTextAsync("Bring water");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldWorkTheListsPadsAndDatesTheyAreGiven_WhenTheAppDrawsTheLabelItself(string browser)
    {
        var page = await OpenAsync(browser, "/drawn-labels");
        var tb = page.Tb();

        await tb.ListBox(page.Locator("#stops")).ChooseAsync("Lake");
        await tb.TransferList(page.Locator("#crew")).MoveAsync("Ben");
        await tb.FileUpload(page.Locator("#maps")).ChooseAsync(new FilePayload
        {
            Name = "ridge.gpx", MimeType = "application/gpx+xml", Buffer = [1],
        });
        await tb.SignaturePad(page.Locator("#signed")).TypeNameAsync("Ana Lee");
        await tb.DateRangePicker(page.Locator("#trip")).ChooseAsync(new DateOnly(2026, 5, 2), new DateOnly(2026, 5, 4));
        await tb.Calendar(page.Locator("#hike")).ChooseAsync(new DateOnly(2026, 6, 9));

        Assert.Equal(["Lake"], await tb.ListBox(page.Locator("#stops")).SelectedAsync());
        Assert.Equal(["Ben"], await tb.TransferList(page.Locator("#crew")).ChosenAsync());
        Assert.Equal(["ridge.gpx"], await tb.FileUpload(page.Locator("#maps")).FilesAsync());
        Assert.True(await tb.SignaturePad(page.Locator("#signed")).IsSignedAsync());
        Assert.Equal((new DateOnly(2026, 5, 2), new DateOnly(2026, 5, 4)),
            await tb.DateRangePicker(page.Locator("#trip")).RangeAsync());
        await Expect(page.Locator("#hike td[aria-selected=true] [data-date='2026-06-09']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldWorkThePartsTheyAreGiven_WhenFoundByALocator(string browser)
    {
        var page = await OpenAsync(browser, "/located-parts");
        var tb = page.Tb();

        await tb.TreeSelect(page.Locator("#region")).ChooseAsync("North", "Ridge");
        var expanded = await tb.AccordionItem(page.Locator("#gear")).ExpandAsync();
        await tb.Menu(page.Locator("#actions")).ChooseAsync("Rename");
        await tb.Tree(page.Locator("#places")).Branch("North").SelectAsync("Ridge");
        await tb.Tabs(page.Locator("#views")).SelectAsync("Notes");
        await tb.Grid(page.Locator("#place-grid")).SelectAsync("South");
        await tb.Button(page.Locator("#edit-south")).ClickAsync();
        await tb.Link(page.Locator("#view-south")).ClickAsync();

        Assert.Equal("ridge", await page.GetByTestId("region").TextContentAsync());
        await Expect(expanded).ToHaveTextAsync("Pack light.");
        Assert.Equal("Rename", await page.GetByTestId("action").TextContentAsync());
        Assert.Equal("ridge", await page.GetByTestId("places").TextContentAsync());
        Assert.Equal("notes", await page.GetByTestId("view").TextContentAsync());
        Assert.Equal("South", await page.GetByTestId("chosen").TextContentAsync());
        Assert.Equal("edit south, view south", await page.GetByTestId("used").TextContentAsync());
        Assert.True(await tb.Button(page.Locator("#edit-north")).IsDisabledAsync());
        Assert.Equal("Closed for winter", await tb.Button(page.Locator("#edit-north")).DisabledReasonAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DateTimePicker_ShouldWorkThePickerItIsGiven_WhenFoundByALocator(string browser)
    {
        var page = await OpenAsync(browser, "/located-parts");
        var starts = page.Tb().DateTimePicker(page.Locator("#starts"));

        await starts.ChooseAsync(new DateTime(2026, 5, 2, 9, 30, 0));

        Assert.Equal(new DateTime(2026, 5, 2, 9, 30, 0), await starts.ValueAsync());
        Assert.Equal("2026-05-02T09:30", await page.GetByTestId("starts").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldLookOnlyInsideTheScope_WhenGivenALocatorThatMatchesMore(string browser)
    {
        var page = await OpenAsync(browser, "/drawn-labels");

        // Every checkbox on the page matches, but only one is inside the section.
        await page.GetByTestId("later").Tb().Checkbox(page.GetByRole(AriaRole.Checkbox)).CheckAsync();

        Assert.True(await page.Tb().Checkbox(page.Locator("#remember")).IsCheckedAsync());
        Assert.False(await page.Tb().Checkbox(page.Locator("#terms")).IsCheckedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TimePicker_ShouldWorkTheFieldItIsGiven_WhenTheAppDrawsTheLabelItself(string browser)
    {
        var page = await OpenAsync(browser, "/drawn-labels");
        var start = page.Tb().TimePicker(page.Locator("#start"));

        await start.ChooseAsync(new TimeOnly(9, 30));

        Assert.Equal(new TimeOnly(9, 30), await start.ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldReachOptionsOutOfThePage_WhenTheListIsVirtualized(string browser)
    {
        var page = await OpenAsync(browser, "/listbox-virtual");
        var pass = page.Tb().ListBox("Season pass");

        await pass.ChooseAsync("Trail 1234", "Trail 7");

        Assert.Equal(["Trail 7", "Trail 1234"], await pass.SelectedAsync());
        Assert.Equal(2000, (await pass.OptionsAsync()).Count);
        Assert.True((await pass.OptionAsync("Trail 1300")).Disabled);
        await pass.UnchooseAsync("Trail 7");
        Assert.Equal(["Trail 1234"], await pass.SelectedAsync());
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => pass.ChooseAsync("Trail 0"));
        Assert.Equal("No option reads \"Trail 0\" in this virtualized list of 2000.", missing.Message);
    }
}
