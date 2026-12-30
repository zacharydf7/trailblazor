using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class PropertyGridTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldFoldAwayAndOpenAgain_WhenItsHeadingIsPressedWithTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/property-grid");
        var heading = page.Locator("summary", new() { HasText = "Route" });
        var chevron = heading.Locator(".tb-icon");
        var length = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Length (km)" });
        await heading.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(length).ToBeHiddenAsync();
        await Expect(chevron).ToHaveCSSAsync("transform", "none");
        await page.Keyboard.PressAsync("Space");

        await Expect(length).ToBeVisibleAsync();
        // A quarter turn, so it points down, right to left too.
        await Expect(chevron).ToHaveCSSAsync("transform", "matrix(0, 1, -1, 0, 0, 0)");
        await page.EvaluateAsync("document.documentElement.dir = 'rtl'");
        await Expect(chevron).ToHaveCSSAsync("transform", "matrix(0, 1, -1, 0, 0, 0)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Editors_ShouldSetAFlagsEnumAndAColor_WhenUsedThroughTheGridsHelpers(string browser)
    {
        var page = await OpenAsync(browser, "/property-grid");
        var grid = page.Tb().PropertyGrid("Trail");

        await grid.CheckboxGroup("Allowed").CheckAsync("Cyclists");
        await Expect(page.GetByText("Changed Allowed: Hikers, Cyclists, #336699")).ToBeVisibleAsync();
        await grid.CheckboxGroup("Allowed").CheckAsync("None");
        await grid.ColorPicker("Map color").ChooseAsync("#2f7d32");

        await Expect(page.GetByText("Changed MapColor: None, #2f7d32")).ToBeVisibleAsync();
        Assert.Equal(["None"], await grid.CheckboxGroup("Allowed").CheckedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldVisitEachEditorAndGroupHeadingInOrder_WhenPressedThroughTheGrid(string browser)
    {
        var page = await OpenAsync(browser, "/property-grid");
        await page.GetByRole(AriaRole.Searchbox, new() { Name = "Search properties" }).FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Name" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("summary", new() { HasText = "Route" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Length (km)" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Object_ShouldShowAndHideItsProperties_WhenItsButtonIsPressedWithTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/property-grid");
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Trailhead" });
        var town = page.GetByRole(AriaRole.Textbox, new() { Name = "Town" });
        await page.GetByRole(AriaRole.Switch, new() { Name = "Open" }).FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(button).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Tab");
        await Expect(town).ToBeFocusedAsync();
        await button.FocusAsync();
        await page.Keyboard.PressAsync("Space");

        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(town).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Object_ShouldReportAChangeInsideItByPath_WhenItsFieldIsFoundByPath(string browser)
    {
        var page = await OpenAsync(browser, "/property-grid");
        await page.Tb().PropertyGrid("Trail").Button("Trailhead").ClickAsync();

        await page.Tb().PropertyGrid("Trail", "Trailhead.Town").TextField("Town").EnterAsync("Lyons");

        await Expect(page.GetByText("Changed Trailhead.Town: Hikers, #336699, Lyons")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Search_ShouldOpenAFoldedGroupWithAMatchAndShowEveryPropertyAgain_WhenTheBoxIsCleared(
        string browser)
    {
        var page = await OpenAsync(browser, "/property-grid");
        var length = page.GetByRole(AriaRole.Spinbutton, new() { Name = "Length (km)" });
        var name = page.GetByRole(AriaRole.Textbox, new() { Name = "Name" });
        var search = page.Tb().PropertyGrid("Trail").TextField("Search properties");
        await page.Locator("summary", new() { HasText = "Route" }).ClickAsync();
        await Expect(length).ToBeHiddenAsync();

        await search.EnterAsync("length");
        await Expect(length).ToBeVisibleAsync();
        await Expect(name).ToHaveCountAsync(0);
        await search.EnterAsync("");

        await Expect(name).ToBeVisibleAsync();
        await Expect(length).ToBeVisibleAsync();
    }
}
