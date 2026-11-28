namespace Trailblazor.BrowserTests;

// A menu or a dialog whose opener goes, as the popup closes or just after, leaves focus on what took its place.
public class FocusFallbackTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusTheNextRow_WhenItsItemRemovesTheRowItWasOpenedFrom(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var actions = Button(page, "Actions for Cedar Flats");
        await actions.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(actions).ToHaveCountAsync(0);
        await Expect(Button(page, "Actions for Lone Pine")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldFocusTheNextRow_WhenItsConfirmationRemovesTheRowItWasOpenedFrom(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var delete = Button(page, "Delete Cedar Flats");
        await delete.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete Cedar Flats?" })
            .GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();

        await Expect(delete).ToHaveCountAsync(0);
        await Expect(Button(page, "Actions for Lone Pine")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldFocusTheNextRow_WhenItsOpenerIsGoneBeforeItCloses(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Button(page, "Archive Cedar Flats").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var alert = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Cedar Flats archived" });
        await Expect(alert).ToBeVisibleAsync();
        await Expect(Button(page, "Archive Cedar Flats")).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Escape");

        await Expect(alert).ToBeHiddenAsync();
        await Expect(Button(page, "Actions for Lone Pine")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContextMenu_ShouldFocusTheNextControl_WhenItsItemRemovesWhatItWasOpenedOn(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var middle = Button(page, "Middle camp");
        await middle.FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete camp" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(middle).ToHaveCountAsync(0);
        await Expect(Button(page, "South camp")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldLeaveFocusAlone_WhenTheTriggerGoesAfterFocusHasMovedOn(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var actions = Button(page, "Actions for Pine Hollow");
        await actions.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(actions).ToBeFocusedAsync();

        await Button(page, "Remove the first trail soon").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.EvaluateAsync("() => document.activeElement.blur()");
        await Expect(actions).ToHaveCountAsync(0);

        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body"));
    }

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/focus-fallback");
        await Expect(page.Locator(".tb-context-menu:not([data-ready])")).ToHaveCountAsync(0);
        await Expect(Button(page, "Actions for Pine Hollow")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }
}
