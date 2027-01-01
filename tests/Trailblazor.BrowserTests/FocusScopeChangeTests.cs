namespace Trailblazor.BrowserTests;

// A scope whose Trapped and Blocking change while it is there.
public class FocusScopeChangeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // Shows the scope from the keyboard, so Show is what had the focus as the scope started.
    private async Task<IPage> OpenScopeAsync(string browser)
    {
        var page = await OpenAsync(browser, "/focus-scope-change");
        await PressAsync(Button(page, "Show"));
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Editor" })).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    // Presses a button with the keyboard, which leaves the focus on it in every browser.
    private static async Task PressAsync(ILocator button)
    {
        await button.FocusAsync();
        await button.Page.Keyboard.PressAsync("Enter");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldStartAndStopKeepingTabInside_WhenTrappedChangesAfterItStarted(string browser)
    {
        var page = await OpenScopeAsync(browser);
        var scope = page.GetByRole(AriaRole.Region, new() { Name = "Editor" });
        var (trap, last, after) = (Button(page, "Trap"), Button(page, "Edit"), Button(page, "After"));

        // Not trapped at first: Tab leaves the scope from its last control.
        await last.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(after).ToBeFocusedAsync();

        await trap.ClickAsync();
        await Expect(scope).ToHaveAttributeAsync("data-trapped", "");
        await last.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(trap).ToBeFocusedAsync();

        await trap.ClickAsync();
        await Expect(scope).Not.ToHaveAttributeAsync("data-trapped", "");
        await last.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(after).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldKeepTabInsideAndReachEveryControl_WhenItEndsWithAWebComponent(string browser)
    {
        var page = await OpenScopeAsync(browser);
        var (trap, edit) = (Button(page, "Trap"), Button(page, "Edit"));
        // Its own buttons are around one the page gave it, and one it holds can't be used. Of the two after it, one
        // hands the focus it gets to the button inside it, and the other is out of the tab order with all it holds.
        await page.GetByRole(AriaRole.Region, new() { Name = "Editor" }).EvaluateAsync("""
            scope => {
                const map = document.createElement('trail-map');
                map.innerHTML = '<button>Legend</button>';
                map.attachShadow({ mode: 'open' }).innerHTML =
                    '<button>Zoom in</button><slot></slot><button>Zoom out</button><button disabled>Print</button>';
                const search = document.createElement('trail-search');
                search.tabIndex = 0;
                search.attachShadow({ mode: 'open', delegatesFocus: true }).innerHTML = '<button>Find</button>';
                const layers = document.createElement('trail-layers');
                layers.tabIndex = -1;
                layers.attachShadow({ mode: 'open' }).innerHTML = '<button>Layers</button>';
                scope.append(map, search, layers);
            }
            """);
        await trap.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Editor" }))
            .ToHaveAttributeAsync("data-trapped", "");

        await edit.FocusAsync();
        foreach (var name in new[] { "Zoom in", "Legend", "Zoom out", "Find", "Trap" })
        {
            await page.Keyboard.PressAsync("Tab");
            await Expect(Button(page, name)).ToBeFocusedAsync();
        }

        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Button(page, "Find")).ToBeFocusedAsync();

        // Focus that code takes out of the scope comes back to the control that had it.
        await Button(page, "After").EvaluateAsync("button => button.focus()");
        await Expect(Button(page, "Find")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldGiveTheFocusBack_WhenAHoldEndsWithTheFocusInAWebComponent(string browser)
    {
        var page = await OpenScopeAsync(browser);
        var (block, outside) = (Button(page, "Block"), Button(page, "Outside"));
        await page.GetByRole(AriaRole.Region, new() { Name = "Editor" }).EvaluateAsync("""
            scope => {
                const map = document.createElement('trail-map');
                map.attachShadow({ mode: 'open' }).innerHTML = '<button>Save</button>';
                scope.append(map);
            }
            """);

        // A click from script leaves the focus where it is, so the hold starts from outside the scope.
        await outside.FocusAsync();
        await block.DispatchEventAsync("click");
        await Expect(page.Locator("[data-tb-blocked]").First).ToBeAttachedAsync();
        await Button(page, "Save").FocusAsync();
        await block.DispatchEventAsync("click");

        await Expect(page.Locator("[data-tb-blocked]")).ToHaveCountAsync(0);
        await Expect(outside).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldGiveTheFocusBack_WhenAPressDuringAHoldFocusedAnElementAroundIt(string browser)
    {
        var page = await OpenScopeAsync(browser);
        var (block, outside) = (Button(page, "Block"), Button(page, "Outside"));
        await MakePressesFocusAroundButtonsAsync(page);
        // A click from script leaves the focus where it is, so the hold starts from outside the scope.
        await outside.FocusAsync();
        await block.DispatchEventAsync("click");
        await Expect(page.Locator("[data-tb-blocked]").First).ToBeAttachedAsync();

        // The hold makes this inert, so the press lands on what is around both.
        var held = (await page.GetByTestId("outside").BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(held.X + held.Width / 2, held.Y + held.Height / 2);
        await Expect(page.Locator("main")).ToBeFocusedAsync();
        await block.DispatchEventAsync("click");

        await Expect(page.Locator("[data-tb-blocked]")).ToHaveCountAsync(0);
        await Expect(outside).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldHoldWhatIsOutsideAndGiveItBack_WhenBlockingChangesAfterItStarted(string browser)
    {
        var page = await OpenScopeAsync(browser);
        var (block, outside) = (Button(page, "Block"), Button(page, "Outside"));

        await block.ClickAsync();

        await Expect(page.Locator("[data-tb-blocked]").First).ToBeAttachedAsync();
        Assert.True(await outside.EvaluateAsync<bool>("element => element.closest('[inert]') !== null"));
        Assert.False(await block.EvaluateAsync<bool>("element => element.closest('[inert]') !== null"));

        await block.ClickAsync();

        await Expect(page.Locator("[data-tb-blocked], [inert]")).ToHaveCountAsync(0);
        await outside.ClickAsync();
        await Expect(page.GetByTestId("outside")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldKeepTheFocusInside_WhenAHoldThatStartedInsideItEnds(string browser)
    {
        var page = await OpenScopeAsync(browser);
        var block = Button(page, "Block");

        await PressAsync(block);
        await Expect(page.Locator("[data-tb-blocked]").First).ToBeAttachedAsync();
        await PressAsync(block);
        await Expect(page.Locator("[data-tb-blocked]")).ToHaveCountAsync(0);
        // The scope hears that the hold ended a moment after the hold has gone. A click from script leaves the focus
        // alone, and the mark it brings shows the scope has heard everything that was sent before it.
        await Button(page, "Trap").DispatchEventAsync("click");
        var scope = page.GetByRole(AriaRole.Region, new() { Name = "Editor" });
        await Expect(scope).ToHaveAttributeAsync("data-trapped", "");

        // The focus stays on the control that ended the hold, and doesn't go to Show, which had it as the scope
        // started.
        await Expect(block).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scope_ShouldFocusItsFirstControl_WhenTheControlThatStartedTheHoldInsideItIsGone(string browser)
    {
        var page = await OpenScopeAsync(browser);

        // Edit gives way to Done as the hold starts, and Done goes as it ends, with the focus on it.
        await PressAsync(Button(page, "Edit"));
        await PressAsync(Button(page, "Done"));

        await Expect(page.Locator("[data-tb-blocked]")).ToHaveCountAsync(0);
        await Expect(Button(page, "Trap")).ToBeFocusedAsync();
    }
}
