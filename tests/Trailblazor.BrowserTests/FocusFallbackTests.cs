namespace Trailblazor.BrowserTests;

// A popup whose opener goes, while it's open, as it closes or just after, leaves focus on what took its place.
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

    // Lone Pine is the row after Cedar Flats, and the one before Bear Lake, the last. Skip's row goes once its popup
    // has closed.
    public static TheoryData<string, string, string> RowPopups => new(
        from browser in AllBrowsers.Names
        from popup in new[]
        {
            (Opener: "Remove Cedar Flats", Answer: "Yes, remove"),
            (Opener: "Remove Bear Lake", Answer: "Yes, remove"),
            (Opener: "Retire Cedar Flats", Answer: "Retire now"),
            (Opener: "Skip Cedar Flats", Answer: "Yes, skip"),
        }
        select (browser, popup.Opener, popup.Answer));

    [Theory, MemberData(nameof(RowPopups))]
    public async Task Popover_ShouldFocusTheNextRow_WhenAButtonInItRemovesTheRowItIsIn(string browser, string opener,
        string answer)
    {
        var page = await OpenReadyAsync(browser);
        var trigger = Button(page, opener);
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        // The popup takes focus as it opens, so a key pressed before that could go to another button.
        await Expect(page.Locator(":popover-open :focus")).ToHaveCountAsync(1);
        await Button(page, answer).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(trigger).ToHaveCountAsync(0);
        await Expect(Button(page, "Actions for Lone Pine")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldFocusTheNextRow_WhenItsRowIsRemovedAfterScrollingOutOfView(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var list = page.GetByRole(AriaRole.List, new() { Name = "Trails" });
        await list.EvaluateAsync("list => { list.style.blockSize = '6rem'; list.style.overflowY = 'auto'; }");
        await Button(page, "Remove Pine Hollow").PressAsync("Enter");
        await Expect(page.Locator(":popover-open :focus")).ToHaveCountAsync(1);
        await Button(page, "Yes, remove").FocusAsync();
        await list.EvaluateAsync("""
            list => new Promise(done => {
                list.scrollTop = list.scrollHeight;
                requestAnimationFrame(() => requestAnimationFrame(() => setTimeout(done)));
            })
            """);

        await page.Keyboard.PressAsync("Enter");

        await Expect(Button(page, "Actions for Eagle Ridge")).ToBeFocusedAsync();
    }

    // Focus is in the popup while it's open, and on its opener once it has closed.
    public static TheoryData<string, string, bool> ScrolledPopups => new(
        from browser in AllBrowsers.Names
        from popup in new[] { ("Close hut 1", true), ("Close hut 1", false), ("Actions for hut 1", false) }
        select (browser, popup.Item1, popup.Item2));

    [Theory, MemberData(nameof(ScrolledPopups))]
    public async Task Popover_ShouldLeaveFocusOnThePage_WhenItsRowScrollsOutOfAVirtualizedList(string browser,
        string opener, bool open)
    {
        var page = await OpenReadyAsync(browser);
        var trigger = Button(page, opener);
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(":popover-open :focus")).ToHaveCountAsync(1);
        if (!open)
        {
            await page.Keyboard.PressAsync("Escape");
            await Expect(trigger).ToBeFocusedAsync();
        }

        await page.GetByTestId("huts").EvaluateAsync("list => list.scrollTop = list.scrollHeight");

        await Expect(Button(page, "Actions for hut 200")).ToBeVisibleAsync();
        await Expect(trigger).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body"));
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
