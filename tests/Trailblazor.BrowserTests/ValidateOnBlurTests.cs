namespace Trailblazor.BrowserTests;

public class ValidateOnBlurTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Message(IPage page, string field) =>
        page.Locator("[data-part=message]", new() { HasText = $"{field} is required." });

    // Has the app hear something after it would have heard that a field was left.
    private static async Task RoundTripAsync(IPage page)
    {
        await page.GetByTestId("heard").EvaluateAsync(
            "output => output.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }))");
        await Expect(page.GetByText("1 keys")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheMessage_WhenTheUserTabsPastARequiredField(string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        var name = page.GetByRole(AriaRole.Textbox, new() { Name = "Name" });
        await name.FocusAsync();
        // What the browser raises when its window loses focus, which leaves the field active.
        await name.EvaluateAsync("input => input.dispatchEvent(new FocusEvent('focusout', { bubbles: true }))");
        await RoundTripAsync(page);
        await Expect(Message(page, "Name")).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Tab");

        await Expect(Message(page, "Name")).ToBeVisibleAsync();
        await Expect(Message(page, "Trail")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldOpenTheSelectThenShowTheMessage_WhenAPressBelowTheFieldLeavesIt(string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        var trail = page.GetByRole(AriaRole.Combobox, new() { Name = "Trail" });
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Name" }).FocusAsync();
        // At its top, which a message that showed during the press would move out from under the pointer.
        await trail.HoverAsync(new() { Position = new() { X = 20, Y = 2 } });

        await page.Mouse.DownAsync();
        await RoundTripAsync(page);
        await Expect(Message(page, "Name")).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();

        await Expect(trail).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Message(page, "Name")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowNoMessage_WhenThePressThatLeavesTheFieldIsOnAButton(string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Name" }).FocusAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Press" }).ClickAsync();

        await Expect(page.GetByText("1 presses")).ToBeVisibleAsync();
        await Expect(Message(page, "Name")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheMessageOnlyOnceTheUserGoesOn_WhenThePressIsOnAPartOfTheFieldWithNoFocus(
        string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        var name = page.GetByRole(AriaRole.Textbox, new() { Name = "Name" });
        await name.FocusAsync();
        await page.GetByText("As on the permit").ClickAsync();
        await RoundTripAsync(page);
        await Expect(name).Not.ToBeFocusedAsync();
        await Expect(Message(page, "Name")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Start" }).FocusAsync();

        await Expect(Message(page, "Name")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheMessageOnlyOnceTheUserGoesOn_WhenAPressInAFieldFocusesAnElementAroundIt(
        string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        await MakePressesFocusAroundButtonsAsync(page);
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Name" }).FocusAsync();
        await page.GetByText("As on the permit").ClickAsync();
        await Expect(page.Locator("main")).ToBeFocusedAsync();
        await RoundTripAsync(page);
        await Expect(Message(page, "Name")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Start" }).FocusAsync();

        await Expect(Message(page, "Name")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheMessageOnlyOnceTheFieldIsLeft_WhenFocusLeavesAFieldInsideIt(string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        var camp = page.GetByRole(AriaRole.Combobox, new() { Name = "Camp" });
        await camp.ClickAsync();
        // The app hears the text after it would have heard that the select was left.
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Find" }).FillAsync("lake");
        await Expect(page.GetByText("finding lake")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(camp).ToBeFocusedAsync();
        await Expect(Message(page, "Camp")).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Tab");

        await Expect(Message(page, "Camp")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheMessageOnlyOnceTheFieldIsLeft_WhenFocusMovesIntoASelectsFilter(string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        var trail = page.GetByRole(AriaRole.Combobox, new() { Name = "Trail" });
        await trail.ClickAsync();
        var filter = page.GetByRole(AriaRole.Combobox, new() { Name = "Filter" });
        await filter.FillAsync("cedar");
        await filter.PressAsync("Escape");
        await Expect(trail).ToBeFocusedAsync();
        await Expect(Message(page, "Trail")).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Tab");

        await Expect(Message(page, "Trail")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldShowTheMessageOnlyOnceTheFieldIsLeft_WhenFocusMovesIntoACalendar(string browser)
    {
        var page = await OpenAsync(browser, "/validate-on-blur");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Start" }).FocusAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Choose a date" }).ClickAsync();
        var calendar = page.GetByRole(AriaRole.Grid);
        await Expect(calendar).ToBeVisibleAsync();
        await calendar.GetByRole(AriaRole.Columnheader).First.ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(calendar).ToBeHiddenAsync();
        await Expect(Message(page, "Start")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Name" }).FocusAsync();

        await Expect(Message(page, "Start")).ToBeVisibleAsync();
    }
}
