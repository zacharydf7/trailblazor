namespace Trailblazor.BrowserTests;

public class ModelFieldsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldVisitEachFieldInTheOrderItShows_WhenPressedThroughTheForm(string browser)
    {
        var page = await OpenAsync(browser, "/model-fields");
        await page.GetByLabel("Trail name").FocusAsync();

        foreach (var label in new[] { "Length (km)", "Notes", "Email" })
        {
            await page.Keyboard.PressAsync("Tab");
            await Expect(page.GetByLabel(label)).ToBeFocusedAsync();
        }

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Submit_ShouldFocusTheFirstFieldWithAnError_WhenARequiredPropertyIsEmpty(string browser)
    {
        var page = await OpenAsync(browser, "/model-fields");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });

        await save.ClickAsync();
        await Expect(page.GetByLabel("Trail name")).ToBeFocusedAsync();
        await Expect(page.Locator("[data-part=field][data-name=Name]")).ToContainTextAsync("Trail name is required");
        await page.GetByLabel("Trail name").FillAsync("Ridge loop");
        await save.ClickAsync();

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Saved" })).ToHaveTextAsync("saved");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Fields_ShouldStackInOneColumn_WhenTheFormIsTooNarrowForTwo(string browser)
    {
        var page = await OpenAsync(browser, "/model-fields");
        var name = page.Locator("[data-part=field][data-name=Name]");
        var length = page.Locator("[data-part=field][data-name=Length]");
        var notes = page.Locator("[data-part=field][data-name=Notes]");
        var (wideName, wideLength) = ((await name.BoundingBoxAsync())!, (await length.BoundingBoxAsync())!);
        Assert.Equal(wideName.Y, wideLength.Y, 1.0);
        Assert.True(wideLength.X > wideName.X + wideName.Width);
        Assert.True((await notes.BoundingBoxAsync())!.Width > wideName.Width * 2);

        await page.SetViewportSizeAsync(360, 800);

        var (narrowName, narrowLength) = ((await name.BoundingBoxAsync())!, (await length.BoundingBoxAsync())!);
        Assert.Equal(narrowName.X, narrowLength.X, 1.0);
        Assert.True(narrowLength.Y > narrowName.Y + narrowName.Height);
    }

    private static async Task<(LocatorBoundingBoxResult Label, LocatorBoundingBoxResult Box)> LabelAndBox(IPage page,
        string area, string label)
    {
        var field = page.GetByTestId(area).Locator(".tb-field").Filter(new() { Has = page.GetByText(label) });
        return ((await field.Locator("[data-part=label]").BoundingBoxAsync())!,
            (await field.Locator("[data-part=control]").BoundingBoxAsync())!);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LabelsAtStart_ShouldSitBesideTheBoxesAndLineThemUp_WhenTheFieldsAreWide(string browser)
    {
        var page = await OpenAsync(browser, "/labels-beside");

        var (tentLabel, tentBox) = await LabelAndBox(page, "wide", "Tent");
        var (bagsLabel, bagsBox) = await LabelAndBox(page, "wide", "Sleeping bags");
        var rented = (await page.GetByTestId("wide").GetByRole(AriaRole.Switch).BoundingBoxAsync())!;

        Assert.True(tentLabel.X + tentLabel.Width <= tentBox.X, "The label should end before its box starts.");
        Assert.InRange(tentLabel.Y + tentLabel.Height / 2, tentBox.Y, tentBox.Y + tentBox.Height);
        Assert.Equal(tentBox.X, bagsBox.X, 1.0);
        Assert.Equal(tentLabel.X, bagsLabel.X, 1.0);
        Assert.Equal(tentBox.X, rented.X, 2.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LabelsAtStart_ShouldGoBackAboveTheBoxes_WhenTheFieldsAreNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/labels-beside");

        var (label, box) = await LabelAndBox(page, "narrow", "Tent");

        Assert.True(label.Y + label.Height <= box.Y, "The label should be above its box.");
        Assert.Equal(label.X, box.X, 1.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LabelsAtStart_ShouldSitOnTheRight_WhenThePageRunsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/labels-beside");

        var (label, box) = await LabelAndBox(page, "rtl", "Tent");

        Assert.True(box.X + box.Width <= label.X, "The label should start after its box ends, on the right.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LabelsAtStart_ShouldGoBackAboveTheBoxes_WhenAColumnIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/labels-beside");

        var (label, box) = await LabelAndBox(page, "columns", "Tent");

        Assert.True(label.Y + label.Height <= box.Y, "The label should be above its box.");
    }
}
