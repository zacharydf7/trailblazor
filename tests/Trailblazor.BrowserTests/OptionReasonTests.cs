namespace Trailblazor.BrowserTests;

public class OptionReasonTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<(IPage Page, ILocator Field)> FocusAsync(string browser, string testId, AriaRole role, string name)
    {
        var page = await OpenAsync(browser, "/option-reasons");
        var field = page.GetByRole(role, new() { Name = name, Exact = true });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        await field.FocusAsync();
        await Expect(page.GetByTestId(testId)).ToBeEmptyAsync();
        return (page, field);
    }

    private static ILocator Active(IPage page) => page.Locator("[role=option][data-active]");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldStopOnAnOptionThatSaysWhyItIsOffAndNotChooseIt_WhenTheKeysReachIt(string browser)
    {
        var (page, _) = await FocusAsync(browser, "select", AriaRole.Combobox, "Select");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Alder");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Cedar");
        await Expect(Active(page)).ToHaveAccessibleDescriptionAsync("No Cedar here.");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("select")).ToBeEmptyAsync();

        await page.Keyboard.PressAsync("e");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Elm");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("select")).ToHaveTextAsync("Dogwood");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldClose_WhenAltUpIsPressedOnAnOptionThatIsOff(string browser)
    {
        var (page, field) = await FocusAsync(browser, "select", AriaRole.Combobox, "Select");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Cedar");

        await page.Keyboard.PressAsync("Alt+ArrowUp");

        await Expect(field).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.GetByTestId("select")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldStartOnAnOptionItCanChoose_WhenAVirtualizedListIsFiltered(string browser)
    {
        var (page, _) = await FocusAsync(browser, "select", AriaRole.Combobox, "Long filtered");
        await page.Keyboard.PressAsync("ArrowDown");

        await page.Keyboard.TypeAsync("cedar");

        await Expect(Active(page)).ToHaveAccessibleNameAsync("Cedar grove");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldStopOnAnOptionThatSaysWhyItIsOff_WhenItsListIsVirtualized(string browser)
    {
        var (page, field) = await FocusAsync(browser, "select", AriaRole.Combobox, "Long");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Alder");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Cedar");
        await field.PressSequentiallyAsync("el");

        await Expect(Active(page)).ToHaveAccessibleNameAsync("Elm");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldKeepItsValue_WhenTheKeysReachAnOptionThatSaysWhyItIsOff(string browser)
    {
        var (page, _) = await FocusAsync(browser, "list", AriaRole.Listbox, "List");
        await page.Keyboard.PressAsync("Home");
        await Expect(page.GetByTestId("list")).ToHaveTextAsync("Alder");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Cedar");
        await page.Keyboard.PressAsync("End");
        await Expect(Active(page)).ToHaveAccessibleNameAsync("Elm");
        await Expect(page.GetByTestId("list")).ToHaveTextAsync("Alder");

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(page.GetByTestId("list")).ToHaveTextAsync("Dogwood");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldFindOptionsByTheirOwnText_WhenTheFilterMatchesAReason(string browser)
    {
        var page = await OpenAsync(browser, "/option-reasons");
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Filtered" });
        await Expect(list).ToHaveAttributeAsync("data-ready", "");

        await page.GetByTestId("filtered").GetByLabel("Filter", new() { Exact = true }).FillAsync("wet");

        await Expect(list.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Yew, wet"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldLeaveOutTheOptionsThatAreOff_WhenARangeIsChosen(string browser)
    {
        var (page, _) = await FocusAsync(browser, "several", AriaRole.Listbox, "Several");
        await page.Keyboard.PressAsync("Home");

        await page.Keyboard.PressAsync("Shift+End");

        await Expect(Active(page)).ToHaveAccessibleNameAsync("Elm");
        await Expect(page.GetByTestId("several")).ToHaveTextAsync("Alder, Dogwood");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldStopOnASuggestionThatSaysWhyItIsOffAndNotChooseIt_WhenTheKeysReachIt(
        string browser)
    {
        var (page, field) = await FocusAsync(browser, "typed", AriaRole.Combobox, "Typed");
        await Expect(page.Locator(".tb-autocomplete__listbox [role=option]")).ToHaveCountAsync(5);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(Active(page)).ToHaveAccessibleNameAsync("Cedar");
        await Expect(Active(page)).ToHaveAccessibleDescriptionAsync("No Cedar here.");
        await page.Keyboard.PressAsync("Enter");

        await Expect(field).ToHaveValueAsync("");
        await Expect(page.GetByTestId("typed")).ToBeEmptyAsync();
    }
}
