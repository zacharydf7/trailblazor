using System.Text.RegularExpressions;
using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;
using Box = Microsoft.Playwright.LocatorBoundingBoxResult;

namespace Trailblazor.BrowserTests;

public class MenuTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenChanged_ShouldBeRaisedAfterTheItemsHandlerStarts_WhenAnItemIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/menu-close");

        await page.Tb().Menu("Message").ChooseAsync("Resend");

        await Expect(page.Locator("output")).ToHaveTextAsync("opened resent closed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CloseAsync_ShouldCloseTheMenu_WhenOneOfItsSubmenusIsOpen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var more = page.Tb().Menu("More options");
        await more.OpenAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Share" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Email" })).ToBeVisibleAsync();

        await more.CloseAsync();

        Assert.False(await more.IsOpenAsync());
    }

    // The theming guide's claim: a menu keeps its popup inside its element, so a page's scoped CSS reaches it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldTakeThePagesScopedCss_WhenARuleReachesItsPopupThroughDeep(string browser)
    {
        var page = await OpenAsync(browser, "/scoped-css");

        await page.Tb().Menu("Trail").OpenAsync();

        await Expect(page.Locator("[data-part=menu]")).ToHaveCSSAsync("min-inline-size", "256px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenAsync_ShouldShowTheMenuUntilClosed_WhenUsedFromTheTestingHelpers(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var actions = page.Tb().Menu("Actions");

        await actions.OpenAsync();
        var opened = await actions.IsOpenAsync();
        await actions.CloseAsync();

        Assert.True(opened);
        Assert.False(await actions.IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFollowALink_WhenTheMenuIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-menu");

        await page.Tb().Menu("Go to").ChooseAsync("Help page");

        await Expect(page).ToHaveURLAsync(new Regex("/static-popover$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldChooseItemsThroughSubmenusAndCustomTriggers_WhenGivenTheirPath(string browser)
    {
        // Not waiting for the page to be interactive, which the helper waits for itself.
        var page = await OpenStaticAsync(browser, "/examples/menu");

        await page.Tb().Menu("More options").ChooseAsync("Share", "Copy link");
        await Expect(Output(page, "Last option")).ToHaveTextAsync("Copy link");
        await page.Tb().Menu("View").ChooseAsync("Elevation");
        await page.Tb().Menu("View").ChooseAsync("Kilometers");
        await Expect(Output(page, "View state")).ToHaveTextAsync("Kilometers, map, elevation");
        await page.Tb().Menu("RB account").ChooseAsync("Sign out");
        await Expect(Output(page, "Account action")).ToHaveTextAsync("Sign out");

        var disabled = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            page.Tb().Menu("Actions").ChooseAsync("Archive"));
        Assert.Equal("The menu item \"Archive\" is disabled.", disabled.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenWithTheFirstItemFocused_WhenTheTriggerIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });

        await trigger.ClickAsync();

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Actions" })).ToBeVisibleAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Duplicate" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldMoveFocusWithTheKeyboard_WhenOpen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        // The arrow keys work once the menu script has attached, which is when it sets aria-expanded.
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await trigger.FocusAsync();

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Delete")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Item(page, "Delete")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("r");

        await Expect(Item(page, "Rename")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldRunTheItemCloseAndRefocusTheTrigger_WhenAnItemIsChosenWithEnter(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await trigger.ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(Output(page, "Last action")).ToHaveTextAsync("Rename");
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Item_ShouldKeepItsNameAndDescribeItsHintAndShortcut_WhenGivenADescriptionAndAShortcut(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var route = page.Tb().Menu("Route");
        await route.OpenAsync();

        var reverse = Item(page, "Reverse");
        await Expect(reverse).ToHaveAccessibleNameAsync("Reverse");
        await Expect(reverse).ToHaveAccessibleDescriptionAsync("Starts from the other end");
        await Expect(reverse).ToHaveAttributeAsync("aria-keyshortcuts", "Alt+Shift+R");
        await Expect(reverse.Locator("[data-part=shortcut] kbd").First).ToBeVisibleAsync();
        await route.CloseAsync();
        await route.ChooseAsync("Print a map");
        await Expect(Output(page, "Last route action")).ToHaveTextAsync("Printed");
        await page.Keyboard.PressAsync("Alt+Shift+R");
        await Expect(Output(page, "Last route action")).ToHaveTextAsync("Reversed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayOpenAndDoNothing_WhenADisabledItemIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        // A forced click doesn't wait for the menu to settle, so it waits here for the script to place it.
        await OpenPlacedAsync(page, "Actions");

        // Playwright treats aria-disabled as disabled and would wait forever without Force.
        await Item(page, "Archive").ClickAsync(new() { Force = true });

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Actions" })).ToBeVisibleAsync();
        await Expect(Output(page, "Last action")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusADisabledItemButNotChooseIt_WhenEnterOrSpaceIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await trigger.FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item(page, "Archive")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        // Checked between the keys: a close on Enter would refocus the trigger, and Space would then reopen it.
        await Expect(Item(page, "Archive")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Actions" })).ToBeVisibleAsync();
        await Expect(Output(page, "Last action")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldChooseTheItem_WhenSpaceIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Space");

        await Expect(Output(page, "Last action")).ToHaveTextAsync("Duplicate");
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldCloseAndRefocusTheTrigger_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await trigger.ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldLeaveFocusWhereItWent_WhenAnotherControlTakesItBeforeTheMenuHearsItClosed(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await trigger.ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
        await HoldBackTheClosedToggleAsync(page, "[role=menu]");

        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        var elsewhere = await FocusElsewhereBeforeTheCloseIsHeardAsync(page);

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(elsewhere).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusItsFirstItemAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await trigger.ClickAsync();
        // The menu focuses its first item a moment after it opens, which would undo a key pressed before then.
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
        await Item(page, "Duplicate").PressAsync("ArrowDown");
        await Expect(Item(page, "Rename")).ToBeFocusedAsync();

        // Both in one task, so the browser reports one toggle, from open to open.
        await page.GetByRole(AriaRole.Menu).EvaluateAsync("menu => { menu.hidePopover(); menu.showPopover(); }");

        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldGiveFocusToItsTrigger_WhenItWasOpenedFromCodeAndEscapeClosesIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-open");
        var tools = page.GetByRole(AriaRole.Menu, new() { Name = "Tools" });
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Report" })).ToHaveAttributeAsync("data-ready", "");
        // The button that opens the menu from code has the focus as the menu opens, where the browser would put it
        // back. The trigger gets it instead.
        await page.GetByRole(AriaRole.Button, new() { Name = "Open the tools" }).ClickAsync();
        await Expect(tools.GetByRole(AriaRole.Menuitem).First).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(tools).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Tools", Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldCloseAndMoveOn_WhenTabIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");

        // The next example's menu trigger is the next stop.
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Route" })).ToBeFocusedAsync();
    }

    // The click leaves focus on the page, as a click on a button does in Safari.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldCloseAndMoveOn_WhenTabComesAsItOpens(string browser)
    {
        var page = await OpenAsync(browser, "/menu-open");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Tools", Exact = true });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");

        await TabAsItOpensAsync(page, trigger);

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Report" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Tools" })).ToBeHiddenAsync();
    }

    public static MatrixTheoryData<string, int> TabIndexes => new(AllBrowsers.Names, [-1, 0]);

    // With an element around the button that can take focus, a click in Safari leaves it there.
    [Theory, MemberData(nameof(TabIndexes))]
    public async Task Menu_ShouldMoveOnFromItsTrigger_WhenTabComesAsItOpensInAnElementWithFocus(string browser,
        int tabIndex)
    {
        var page = await OpenAsync(browser, "/menu-open");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Tools", Exact = true });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.EvaluateAsync("""
            (trigger, tabIndex) => {
                trigger.parentElement.tabIndex = tabIndex;
                trigger.parentElement.focus();
            }
            """, tabIndex);

        await TabAsItOpensAsync(page, trigger);

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Report" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Tools" })).ToBeHiddenAsync();
    }

    // The busy page has the Tab waiting as the menu opens, so it comes before the menu's toggle event.
    private static async Task TabAsItOpensAsync(IPage page, ILocator trigger)
    {
        await trigger.EvaluateAsync("""
            trigger => {
                setTimeout(() => {
                    trigger.click();
                    const until = performance.now() + 500;
                    while (performance.now() < until) { }
                });
            }
            """);
        await page.Keyboard.PressAsync("Tab");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenBelowTheTrigger_WhenThereIsRoom(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");

        var (triggerBox, menuBox) = await OpenPlacedAsync(page, "Actions");

        Assert.True(menuBox.Y >= triggerBox.Y + triggerBox.Height - 1, "The menu should open below its trigger.");
        Assert.Equal(triggerBox.X, menuBox.X, tolerance: 1);
    }

    private Task<(IPage Page, TaskCompletionSource Script)> OpenWithTheScriptHeldAsync(string browser) =>
        OpenWithAScriptHeldAsync(browser, "/examples/menu", "**/menu.*js");

    // A toggle still queued when the script replays the opening must not open the menu a second time.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldLeaveFocusWhereItIs_WhenAnOpeningIsReportedTwice(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Duplicate" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.EvaluateAsync("() => document.activeElement.dataset.second = ''");
        var second = page.Locator("[data-second]");
        await Expect(second).Not.ToHaveAccessibleNameAsync("Duplicate");

        await page.GetByRole(AriaRole.Menu, new() { Name = "Actions" }).EvaluateAsync(
            "menu => menu.dispatchEvent(Object.assign(new Event('toggle'), { newState: 'open' }))");

        await Expect(second).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldPlaceItselfAndFocusTheFirstItem_WhenClickedBeforeItsScriptHasLoaded(string browser)
    {
        var (page, script) = await OpenWithTheScriptHeldAsync(browser);
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        var menu = page.GetByRole(AriaRole.Menu, new() { Name = "Actions" });

        await trigger.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await Expect(trigger).Not.ToHaveAttributeAsync("data-ready", "");
        script.SetResult();

        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Duplicate" })).ToBeFocusedAsync();
        await Expect(menu).ToHaveAttributeAsync("style", new Regex("--_tb-anchored-offset"));
        await Expect(menu).ToHaveAttributeAsync("data-open", "");
        await page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldPlaceItselfAndTakeFocus_WhenClickedBeforeTheScriptHasLoaded(string browser)
    {
        var (page, script) = await OpenWithTheScriptHeldAsync(browser);
        var submenu = page.GetByRole(AriaRole.Menu, new() { Name = "Share" });

        await page.GetByRole(AriaRole.Button, new() { Name = "More options" }).ClickAsync();
        await Item(page, "Share").ClickAsync();
        await Expect(submenu).ToBeVisibleAsync();
        script.SetResult();

        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await Expect(Item(page, "Share")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(submenu).ToHaveAttributeAsync("style", new Regex("--_tb-anchored-offset"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldOpenBesideItsItemWithTheFirstItemFocused_WhenItsItemIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "More options" }).ClickAsync();

        await Item(page, "Share").ClickAsync();

        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await Expect(Item(page, "Share")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "More options" })).ToBeVisibleAsync();
        var itemBox = await Item(page, "Share").BoundingBoxAsync();
        var submenuBox = await page.GetByRole(AriaRole.Menu, new() { Name = "Share" }).BoundingBoxAsync();
        Assert.Equal(itemBox!.X + itemBox.Width, submenuBox!.X, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldHighlightTheItemThatOpenedIt_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu", new() { ForcedColors = ForcedColors.Active });
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "More options" });
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await trigger.FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Move to")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Share")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await Expect(Item(page, "Share")).ToHaveCSSAsync("background-color", await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldKeepTheKeysWithinEachList_WhenOpenedAndClosedWithTheArrowKeys(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "More options" });
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await trigger.FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Move to")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Share")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Copy link")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Share" })).ToBeHiddenAsync();
        await Expect(Item(page, "Share")).ToBeFocusedAsync();
        await Expect(Item(page, "Share")).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Keyboard.PressAsync("e");
        await Expect(Item(page, "Export")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldOpenWithTheLeftArrow_WhenThePageIsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "More options" });
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await trigger.FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Move to")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Share")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Item(page, "Share")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldCloseOneLevelAtATime_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "More options" });
        await trigger.ClickAsync();
        await Item(page, "Share").ClickAsync();
        await Expect(Item(page, "Email")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Share" })).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "More options" })).ToBeVisibleAsync();
        await Expect(Item(page, "Share")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "More options" })).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldRunTheItemAndCloseEveryMenu_WhenOneOfItsItemsIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "More options" });
        await trigger.ClickAsync();
        await Item(page, "Share").ClickAsync();

        await Item(page, "Email").ClickAsync();

        await Expect(Output(page, "Last option")).ToHaveTextAsync("Email");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await Expect(trigger).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldHaveNoAccessibilityViolations_WhenOpen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "More options" }).ClickAsync();
        await Item(page, "Share").ClickAsync();
        await Expect(Item(page, "Email")).ToBeFocusedAsync();

        var result = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(result.Violations.Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenAboveLinedUpWithTheTriggersEnd_WhenPlacedOnTopAlignedToTheEnd(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");

        var (trigger, menu) = await OpenPlacedAsync(page, "Above");

        Assert.True(menu.Y + menu.Height <= trigger.Y + 1, "The menu should open above its trigger.");
        Assert.Equal(trigger.X + trigger.Width, menu.X + menu.Width, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenBesideCenteredOnTheTrigger_WhenPlacedAtTheEndAlignedToTheCenter(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");

        var (trigger, menu) = await OpenPlacedAsync(page, "Beside");

        Assert.True(menu.X >= trigger.X + trigger.Width - 1, "The menu should open after its trigger.");
        Assert.Equal(trigger.Y + trigger.Height / 2, menu.Y + menu.Height / 2, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayOnScreenAndScroll_WhenNoSideHasRoomForAllItsItems(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");
        await page.SetViewportSizeAsync(800, 400);

        var (_, menu) = await OpenPlacedAsync(page, "Long");

        Assert.True(menu.Y >= 0 && menu.Y + menu.Height <= 400, $"The menu spans {menu.Y} to {menu.Y + menu.Height}.");
        var last = page.GetByRole(AriaRole.Menuitem, new() { Name = "Stop 30" });
        await last.ScrollIntoViewIfNeededAsync();
        await Expect(last).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStretchTheTriggerAndOpenAtLeastAsWide_WhenFullWidth(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");

        var (trigger, menu) = await OpenPlacedAsync(page, "Wide");

        Assert.Equal(480, trigger.Width, tolerance: 1);
        Assert.True(menu.Width >= trigger.Width - 1, $"The menu is {menu.Width}px wide, under its trigger's 480px.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayAtLeastAsWideAsItsTrigger_WhenTheFullWidthTriggerGrowsWhileItIsOpen(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");
        await page.EvaluateAsync(
            "() => { window.errors = []; addEventListener('error', event => errors.push(event.message)); }");
        await OpenPlacedAsync(page, "Wide");

        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Wide", Exact = true });
        var width = await trigger.EvaluateAsync<int>("""
            trigger => {
                trigger.closest('.tb-menu').parentElement.style.width = '40rem';
                return trigger.offsetWidth;
            }
            """);

        var menu = page.GetByRole(AriaRole.Menu, new() { Name = "Wide", Exact = true });
        await Expect(menu).ToHaveCSSAsync("min-width", $"{width}px");
        // Following the trigger mustn't make the browser report a ResizeObserver loop, which apps may log as an error.
        await page.EvaluateAsync(
            "() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => window.errors"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldKeepItsOwnMinimumWidth_WhenFullWidthInANarrowContainer(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");

        var (trigger, menu) = await OpenPlacedAsync(page, "Narrow");

        Assert.Equal(128, trigger.Width, tolerance: 1);
        Assert.True(menu.Width >= 160, $"The menu is {menu.Width}px wide, under its own 10rem minimum.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenAtItsOwnWidth_WhenFullWidthIsTurnedOffAfterItOpened(string browser)
    {
        var page = await OpenAsync(browser, "/menu-placement");
        await OpenPlacedAsync(page, "Wide");
        await page.Keyboard.PressAsync("Escape");

        await page.GetByRole(AriaRole.Button, new() { Name = "Fit the wide menu" }).ClickAsync();
        // The server's render has dropped Wide's class once only Narrow is still full width.
        await Expect(page.Locator(".tb-menu--full-width")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Wide", Exact = true }).ClickAsync();

        // The stylesheet's 10rem, rather than the 480px trigger's width left from the first open.
        var menu = page.GetByRole(AriaRole.Menu, new() { Name = "Wide", Exact = true });
        await Expect(menu).ToHaveCSSAsync("min-width", "160px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenFromACustomTriggerWithTheKeyboard_WhenGivenATrigger(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var account = page.GetByRole(AriaRole.Button, new() { Name = "RB account" });
        await Expect(account).ToHaveAttributeAsync("aria-expanded", "false");
        await account.FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "RB account" })).ToBeVisibleAsync();
        await Expect(Item(page, "Profile")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Output(page, "Account action")).ToHaveTextAsync("Profile");
        await Expect(account).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadWhetherAnItemIsChecked_WhenTheMenuIsClosed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var view = page.Tb().Menu("View");

        var before = (await view.IsCheckedAsync("Map"), await view.IsCheckedAsync("Elevation"),
            await view.IsCheckedAsync("Miles"));
        await view.ChooseAsync("Elevation");

        Assert.Equal((true, false, true), before);
        Assert.Equal((false, true), (await view.IsOpenAsync(), await view.IsCheckedAsync("Elevation")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadWhetherAnItemIsDisabled_WhenTheMenuIsClosed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var actions = page.Tb().Menu("Actions");

        Assert.Equal((true, false), (await actions.IsDisabledAsync("Archive"), await actions.IsDisabledAsync("Rename")));
        Assert.False(await actions.IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Item_ShouldShowItsToneUnlessItIsDisabled_WhenItHasOne(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var actions = page.Tb().Menu("Actions");
        var delete = page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete" });
        await actions.OpenAsync();

        Assert.Equal((Tone.Danger, null), (await actions.ToneAsync("Delete 3"), await actions.ToneAsync("Rename")));
        var danger = await delete.EvaluateAsync<string>("item => getComputedStyle(item).color");
        await delete.EvaluateAsync("item => item.setAttribute('aria-disabled', 'true')");
        var archive = await page.GetByRole(AriaRole.Menuitem, new() { Name = "Archive" })
            .EvaluateAsync<string>("item => getComputedStyle(item).color");

        await Assertions.Expect(delete).ToHaveCSSAsync("color", archive);
        Assert.NotEqual(archive, danger);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadOnlyTheItemOnItsPath_WhenASubmenuRepeatsAName(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        var layers = page.Tb().Menu("Layers");

        var read = (await layers.IsCheckedAsync("Grid"), await layers.IsCheckedAsync("Overlays", "Trails"),
            await layers.IsCheckedAsync("Overlays", "Grid"));
        var offPath = await Assert.ThrowsAsync<InvalidOperationException>(() => layers.IsCheckedAsync("Trails"));

        Assert.Equal((true, true, false), read);
        Assert.Equal("The menu has no checkbox or radio item named \"Trails\".", offPath.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CheckboxItem_ShouldToggleAndCloseTheMenu_WhenChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var view = page.GetByRole(AriaRole.Button, new() { Name = "View" });
        var map = page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Map" });
        var elevation = page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Elevation" });
        await view.ClickAsync();
        await Expect(map).ToBeCheckedAsync();
        await Expect(map).ToBeFocusedAsync();

        await map.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        // The menu gives focus back to its button a moment after it closes; a click before that would race it.
        await Expect(view).ToBeFocusedAsync();
        await view.ClickAsync();
        await Expect(map).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(elevation).ToBeFocusedAsync();
        await page.Keyboard.PressAsync(" ");

        await Expect(Output(page, "View state")).ToHaveTextAsync("Miles, elevation");
        await Expect(view).ToBeFocusedAsync();
        await view.ClickAsync();
        await Expect(map).Not.ToBeCheckedAsync();
        await Expect(elevation).ToBeCheckedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldHaveNoAccessibilityViolations_WhenItHoldsGroupsCheckboxesAndRadios(string browser)
    {
        Assert.SkipWhen(Popped, ScansAnElement);
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "View" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "View" })).ToBeVisibleAsync();

        var results = await page.Locator(".tb-menu__list:popover-open").RunAxe();

        Assert.Empty(results.Violations);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LinkItem_ShouldFollowItsAddress_WhenChosenWithEnterOrSpace(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenAsync(browser, "/menu");
        var go = page.GetByRole(AriaRole.Button, new() { Name = "Go" });

        foreach (var key in new[] { "Enter", " " })
        {
            await page.EvaluateAsync("() => history.replaceState(null, '', location.pathname)");
            await go.ClickAsync();
            await Expect(Item(page, "Follow")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync(key);

            await Expect(page).ToHaveURLAsync(new Regex("/menu#followed$"));
            await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LinkItem_ShouldOpenANewTabAndSaySo_WhenNewTabIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Go" }).ClickAsync();
        var again = Item(page, "Again (opens in a new tab)");
        await Expect(again).ToHaveAttributeAsync("target", "_blank");
        Assert.False(await Item(page, "Nowhere").EvaluateAsync<bool>("item => item.hasAttribute('href')"));

        // Firefox doesn't say which window a tab opened from when the link is in a dock panel's window.
        var tab = await page.Context.RunAndWaitForPageAsync(() => again.ClickAsync());

        await Expect(tab).ToHaveURLAsync(new Regex("/menu$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayClosed_WhenAnArrowIsPressedWithAModifierOnTheTrigger(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await trigger.FocusAsync();

        foreach (var key in new[] { "Alt+ArrowDown", "Control+ArrowUp", "Meta+ArrowDown", "Shift+ArrowDown" })
        {
            await page.Keyboard.PressAsync(key);
            // A wrongly opened menu shows here at once, while focus would move into it only later.
            await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(0);
        }

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldChooseTheItemUnderThePointer_WhenEnterIsPressedAfterHovering(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await Item(page, "Delete").HoverAsync();
        await Expect(Item(page, "Delete")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Output(page, "Last action")).ToHaveTextAsync("Delete");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldMoveOnFromTheItemUnderThePointer_WhenAnArrowIsPressedAfterHovering(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await Item(page, "Rename").HoverAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(Item(page, "Archive")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusTheItemUnderThePointer_WhenTheItemIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Expect(Item(page, "Duplicate")).ToBeFocusedAsync();

        await Item(page, "Archive").HoverAsync();

        await Expect(Item(page, "Archive")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldHighlightOnlyTheFocusedItem_WhenAKeyMovesFocusOffTheItemUnderThePointer(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Item(page, "Rename").HoverAsync();
        await Expect(Item(page, "Rename")).Not.ToHaveCSSAsync("background-color", Transparent);
        await Expect(Item(page, "Archive")).ToHaveCSSAsync("background-color", Transparent);

        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(Item(page, "Archive")).Not.ToHaveCSSAsync("background-color", Transparent);
        await Expect(Item(page, "Rename")).ToHaveCSSAsync("background-color", Transparent);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldKeepTheItemEnterWouldChooseHighlighted_WhenThePointerLeaves(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Item(page, "Delete").HoverAsync();
        await Expect(Item(page, "Delete")).ToBeFocusedAsync();

        await page.Mouse.MoveAsync(1, 1);

        await Expect(Item(page, "Delete")).ToBeFocusedAsync();
        await Expect(Item(page, "Delete")).Not.ToHaveCSSAsync("background-color", Transparent);
        await Expect(Item(page, "Duplicate")).ToHaveCSSAsync("background-color", Transparent);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOutlineTheItemEnterWouldChoose_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu", new() { ForcedColors = ForcedColors.Active });
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Item(page, "Delete").HoverAsync();
        await Expect(Item(page, "Delete")).ToBeFocusedAsync();

        await page.Mouse.MoveAsync(1, 1);

        await Expect(Item(page, "Delete")).ToHaveCSSAsync("outline-style", "solid");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldHighlightTheItemUnderThePointer_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Go to" }).ClickAsync();

        await Item(page, "Help page").HoverAsync();

        await Expect(Item(page, "Help page")).Not.ToHaveCSSAsync("background-color", Transparent);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusTheItemUnderThePointerAgain_WhenThePointerMovesAfterAKey(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).ClickAsync();
        await Item(page, "Rename").HoverAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Item(page, "Archive")).ToBeFocusedAsync();

        await NudgePointerOnAsync(page, "Rename");

        await Expect(Item(page, "Rename")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldGoIntoTheSubmenu_WhenEnterIsPressedOnItsItemAfterThePointerOpenedIt(string browser) =>
        await PressOnPointerOpenedItemAsync(browser, "Enter");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldGoIntoTheSubmenu_WhenSpaceIsPressedOnItsItemAfterThePointerOpenedIt(string browser) =>
        await PressOnPointerOpenedItemAsync(browser, " ");

    private async Task PressOnPointerOpenedItemAsync(string browser, string key)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();

        await page.Keyboard.PressAsync(key);

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();
        await Expect(Item(page, "Bar")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldKeepFocusInside_WhenThePointerMovesOnItsItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Item(page, "Bar")).ToBeFocusedAsync();

        await NudgePointerOnAsync(page, "Chart");

        await Expect(Item(page, "Bar")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldLeaveFocusOnTheItemUnderThePointer_WhenThePointerMovesOffToAnotherItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Item(page, "Bar")).ToBeFocusedAsync();

        await Item(page, "Image").HoverAsync();

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeHiddenAsync();
        await Expect(Item(page, "Image")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldOpenWithoutTakingFocus_WhenThePointerRestsOnItsItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Expect(Item(page, "Shape")).ToBeFocusedAsync();
        await Item(page, "Table").HoverAsync();

        await Item(page, "Chart").HoverAsync();

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();
        await Expect(Item(page, "Chart")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Item(page, "Bar")).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldOpenOnHoverAgain_WhenTheMenuIsReopenedOverTheSameItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        var insert = page.GetByRole(AriaRole.Button, new() { Name = "Insert" });
        var chart = page.GetByRole(AriaRole.Menu, new() { Name = "Chart" });
        await insert.ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(chart).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);

        await insert.ClickAsync();
        await Item(page, "Chart").HoverAsync();

        await Expect(chart).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldClose_WhenThePointerRestsOnAnotherItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();

        await Item(page, "Image").HoverAsync();

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Insert" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldStayOpen_WhenThePointerPausesOnAnotherItemOnItsWayToTheSubmenu(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        var shape = page.GetByRole(AriaRole.Menu, new() { Name = "Shape" });
        await Item(page, "Shape").HoverAsync();
        await Expect(shape).ToBeVisibleAsync();

        var (start, pause, end) = await WayToStarAsync(page);

        // Pausing on Table for longer than the hover delay.
        var open = await MovePointerAsync(page, (start.X, start.Y, 0), (pause.X, pause.Y, 250), (end.X, end.Y, 250));

        Assert.Contains("Shape", open);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldKeepFocusOnItsItemUntilThePointerArrives_WhenThePointerCrossesAnotherItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();
        var (_, pause, end) = await WayToStarAsync(page);
        await HoldTimersAsync(page);

        await page.Mouse.MoveAsync(pause.X, pause.Y);
        await page.Clock.RunForAsync(200);
        await Expect(Item(page, "Shape")).ToBeFocusedAsync();

        await page.Mouse.MoveAsync(end.X, end.Y);
        await Expect(Item(page, "Star")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldCloseAndLoseItsItemsHighlight_WhenAKeyMovesFocusOffItsItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(Item(page, "Table")).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeHiddenAsync();
        await Expect(Item(page, "Shape")).ToHaveCSSAsync("background-color", Transparent);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldClose_WhenThePointerMovesOnAnotherItemAfterAKeyWentIntoIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Table").HoverAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Item(page, "Shape")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();

        await NudgePointerOnAsync(page, "Table");

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeHiddenAsync();
        await Expect(Item(page, "Table")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldKeepFocusInside_WhenEnterGoesInBeforeTheGraceTimeRunsOut(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        var shape = page.GetByRole(AriaRole.Menu, new() { Name = "Shape" });
        await Expect(shape).ToBeVisibleAsync();
        var (_, pause, _) = await WayToStarAsync(page);
        await HoldTimersAsync(page);
        await page.Mouse.MoveAsync(pause.X, pause.Y);

        await page.Keyboard.PressAsync("Enter");
        await page.Clock.RunForAsync(500);

        await Expect(shape).ToBeVisibleAsync();
        await Expect(shape.GetByRole(AriaRole.Menuitem).First).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldKeepALetterFromThePagesOwnShortcuts_WhenItJumpsToAnItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Item(page, "Shape")).ToBeFocusedAsync();
        await page.EvaluateAsync("() => { window.heard = []; addEventListener('keydown', "
            + "event => window.heard.push(`${event.key} ${event.defaultPrevented}`)); }");

        await page.Keyboard.PressAsync("t");

        await Expect(Item(page, "Table")).ToBeFocusedAsync();
        Assert.Equal(["t true"], await page.EvaluateAsync<string[]>("() => window.heard"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldClose_WhenALetterMovesFocusOffItsItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("t");

        await Expect(Item(page, "Table")).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldClose_WhenAKeyThatMovesNothingIsPressedBeforeTheHoverDelayEnds(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();
        await HoldTimersAsync(page);
        await Item(page, "Image").HoverAsync();
        await Expect(Item(page, "Image")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Clock.RunForAsync(400);

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeHiddenAsync();
        await Expect(Item(page, "Image")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldCloseOneLevel_WhenEscapeIsPressedBeforeTheHoverDelayEnds(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();
        await HoldTimersAsync(page);
        await Item(page, "Image").HoverAsync();
        await Expect(Item(page, "Image")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Insert" })).ToBeVisibleAsync();
        await Expect(Item(page, "Image")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldReopenAfterTheHoverDelay_WhenThePointerMovesOnItsItemAfterAKeyClosedIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        var chart = page.GetByRole(AriaRole.Menu, new() { Name = "Chart" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(chart).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(chart).ToBeHiddenAsync();
        await HoldTimersAsync(page);

        await NudgePointerOnAsync(page, "Chart");

        await Expect(Item(page, "Chart")).ToBeFocusedAsync();
        await Expect(chart).ToBeHiddenAsync();
        await page.Clock.RunForAsync(200);
        await Expect(chart).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldNotOpen_WhenAKeyMovesFocusBeforeTheHoverDelayEnds(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Insert" })).ToBeVisibleAsync();
        await HoldTimersAsync(page);

        await Item(page, "Chart").HoverAsync();
        await Expect(Item(page, "Chart")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Clock.RunForAsync(400);

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldCloseAndFocusTheItemUnderThePointer_WhenThePointerStaysOnAnotherItemPastTheGraceTime(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();
        var (_, pause, _) = await WayToStarAsync(page);
        await HoldTimersAsync(page);

        await page.Mouse.MoveAsync(pause.X, pause.Y);
        await page.Clock.RunForAsync(500);

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeHiddenAsync();
        await Expect(Item(page, "Table")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldCloseAfterTheHoverDelay_WhenThePointerHeadsAwayFromIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Shape").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Shape" })).ToBeVisibleAsync();
        var from = (await Item(page, "Shape").BoundingBoxAsync())!;
        var table = (await Item(page, "Table").BoundingBoxAsync())!;

        // Down and back towards the start, outside the way to the submenu, resting longer than the hover delay but
        // not the grace time.
        var open = await MovePointerAsync(page, (from.X + from.Width / 2, from.Y + from.Height / 2, 0),
            (table.X + 8, table.Y + table.Height / 2, 300));

        Assert.DoesNotContain("Shape", open);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldNotOpen_WhenThePointerCrossesItsItemAndLeavesTheMenu(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        var chart = (await Item(page, "Chart").BoundingBoxAsync())!;
        await Item(page, "Image").HoverAsync();
        // A paused clock keeps a slow machine's pointer steps within the hover delay.
        await HoldTimersAsync(page);

        // Down across Chart and out of the menu below it, well within the hover delay.
        await page.Mouse.MoveAsync(chart.X + 8, chart.Y + chart.Height + 60, new() { Steps = 4 });
        await page.Clock.RunForAsync(400);

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldStayClosed_WhenEscapeClosesItBeforeTheHoverDelayEnds(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Expect(Item(page, "Shape")).ToBeFocusedAsync();
        // A paused clock keeps a slow machine's Escape within the hover delay.
        await HoldTimersAsync(page);

        // The click arrives with the pointer, so its hover is still waiting when Escape closes the submenu.
        await Item(page, "Chart").ClickAsync();
        // The submenu takes focus in its toggle event, which a quick Escape would otherwise beat.
        await Expect(Item(page, "Chart")).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Escape");
        await page.Clock.RunForAsync(400);

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeHiddenAsync();
        await Expect(Item(page, "Chart")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldGoIntoTheSubmenu_WhenItsItemIsClickedAfterThePointerOpenedIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Insert" }).ClickAsync();
        await Item(page, "Chart").HoverAsync();
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();

        await Item(page, "Chart").ClickAsync();

        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Chart" })).ToBeVisibleAsync();
        await Expect(Item(page, "Bar")).ToBeFocusedAsync();
    }

    // Opens the menu and measures it once the positioning script has placed it.
    private static async Task<(Box Trigger, Box Menu)> OpenPlacedAsync(IPage page, string label)
    {
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true });
        var menu = page.GetByRole(AriaRole.Menu, new() { Name = label, Exact = true });
        await trigger.ClickAsync();
        await Expect(menu).ToHaveAttributeAsync("style", new Regex("--_tb-anchored-offset"));
        return ((await trigger.BoundingBoxAsync())!, (await menu.BoundingBoxAsync())!);
    }

    // From the middle of the Shape item toward the submenu's fourth item, along a line that crosses Table.
    private static async Task<((float X, float Y) Start, (float X, float Y) Pause, (float X, float Y) End)>
        WayToStarAsync(IPage page)
    {
        var from = (await Item(page, "Shape").BoundingBoxAsync())!;
        var table = (await Item(page, "Table").BoundingBoxAsync())!;
        var star = (await Item(page, "Star").BoundingBoxAsync())!;
        var start = (X: from.X + from.Width / 2, Y: from.Y + from.Height / 2);
        var end = (X: star.X + 12, Y: star.Y + star.Height / 2);
        var pauseY = table.Y + table.Height / 2;
        var pauseX = start.X + (end.X - start.X) * (pauseY - start.Y) / (end.Y - start.Y);
        Assert.True(pauseX < table.X + table.Width, "The pause should be over Table.");
        return (start, (pauseX, pauseY), end);
    }

    private static async Task NudgePointerOnAsync(IPage page, string item)
    {
        var box = (await Item(page, item).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 10, box.Y + box.Height / 2);
    }

    // Waits on the page's own timers, which fire in order with the menu's however slow the machine is.
    private static Task<string[]> MovePointerAsync(IPage page, params (double X, double Y, int Wait)[] steps) =>
        page.EvaluateAsync<string[]>("""
            async steps => {
                for (const [x, y, wait] of steps) {
                    document.elementFromPoint(x, y).dispatchEvent(new PointerEvent('pointermove',
                        { bubbles: true, clientX: x, clientY: y, pointerType: 'mouse' }));
                    await new Promise(resolve => setTimeout(resolve, wait));
                }

                return [...document.querySelectorAll('[role=menu]:popover-open')]
                    .map(menu => document.getElementById(menu.getAttribute('aria-labelledby')).textContent.trim());
            }
            """, steps.Select(step => new[] { step.X, step.Y, step.Wait }).ToArray());

    private const string Transparent = "rgba(0, 0, 0, 0)";

    private static ILocator Output(IPage page, string name) =>
        page.GetByRole(AriaRole.Status, new() { Name = name, Exact = true });

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayOpen_WhenAKeepOpenItemIsChosenByClickSpaceOrEnter(string browser)
    {
        var page = await OpenAsync(browser, "/examples/menu");
        var menu = page.GetByRole(AriaRole.Menu, new() { Name = "Filters" });
        var openNow = page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Open now" });
        var dogs = page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Dogs allowed" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Filters" }).ClickAsync();

        await openNow.ClickAsync();
        await Expect(openNow).ToBeCheckedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(dogs).ToBeFocusedAsync();
        await page.Keyboard.PressAsync(" ");
        await Expect(dogs).ToBeCheckedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(dogs).Not.ToBeCheckedAsync();
        await Expect(menu).ToBeVisibleAsync();
        await Expect(Output(page, "Filter state")).ToHaveTextAsync("open now by distance");

        await page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldWaitForAKeepOpenItemToTurnOver_WhenItIsChosen(string browser)
    {
        var page = await OpenStaticAsync(browser, "/examples/menu");

        await page.Tb().Menu("Filters").ChooseAsync("Dogs allowed");
        await page.Tb().Menu("Filters").ChooseAsync("Open now");
        await page.Tb().Menu("Filters").ChooseAsync("Dogs allowed");
        await page.Tb().Menu("Filters").ChooseAsync("Rating");
        await page.Tb().Menu("Filters").ChooseAsync("Rating");

        await Expect(Output(page, "Filter state")).ToHaveTextAsync("open now by rating");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Filters" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenFromCodeAndShowItemsAsTheyAreNow_WhenOpened(string browser)
    {
        var page = await OpenAsync(browser, "/menu-open");
        var tools = page.GetByRole(AriaRole.Menu, new() { Name = "Tools" });
        var report = page.GetByRole(AriaRole.Button, new() { Name = "Report" });
        await Expect(report).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Button, new() { Name = "Open the tools" }).ClickAsync();
        await Expect(tools).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(tools).ToBeHiddenAsync();
        await Expect(page.GetByTestId("open")).ToHaveTextAsync("closed");
        // A first open leaves data-open behind until the server hears the close, which the helper waits out.
        await report.ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Button, new() { Name = "Finish loading" }).ClickAsync();

        // The helper reads Export's state only once the menu has drawn it again, so it isn't refused as disabled.
        await page.Tb().Menu("Report").ChooseAsync("Export");
    }

    // Closing the menu in the task that opened it merges the two toggle events into one that says it stayed closed.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldTellTheParentItClosed_WhenItClosesBeforeTheOpeningFromCodeIsReported(string browser)
    {
        Assert.SkipWhen(Popped, PatchesTheWindow);
        var page = await OpenAsync(browser, "/menu-open");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Report" })).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("""
            () => {
                const toggle = HTMLElement.prototype.togglePopover;
                HTMLElement.prototype.togglePopover = function (force) {
                    const result = toggle.call(this, force);
                    if (force === true) {
                        this.hidePopover();
                        window.openedFromCode = true;
                    }

                    return result;
                };
            }
            """);

        await page.GetByRole(AriaRole.Button, new() { Name = "Open the tools" }).ClickAsync();
        // The server renders the menu open before it asks the script to open it, so a "closed" after this can only come
        // from the report.
        await page.WaitForFunctionAsync("() => window.openedFromCode");

        await Expect(page.GetByTestId("open")).ToHaveTextAsync("closed");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Tools" })).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFinish_WhenTheChosenItemRemovesItsMenu(string browser)
    {
        var page = await OpenStaticAsync(browser, "/menu-open");

        await page.Tb().Menu("Draft").ChooseAsync("Discard");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Draft" })).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(ChosenBy))]
    public async Task Menu_ShouldRingItsTriggerOnlyForTheKeyboard_WhenAnItemIsChosenWhileAFieldHadFocus(string browser,
        bool keyboard)
    {
        Assert.SkipWhen(Popped, ChangesThePagesMain);
        var page = await OpenAsync(browser, "/examples/menu");
        // A text field with focus first, whose ring Safari would carry along, since a click there doesn't move focus.
        await page.EvaluateAsync("() => document.querySelector('main').prepend(document.createElement('input'))");
        await page.Locator("main > input").FocusAsync();
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Actions" }).First;

        if (keyboard)
        {
            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.PressAsync("Enter");
        }
        else
        {
            await trigger.ClickAsync();
            await page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" }).First.ClickAsync();
        }

        await Expect(trigger).ToBeFocusedAsync();
        Assert.Equal(keyboard, await trigger.EvaluateAsync<bool>("button => button.matches(':focus-visible')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldSayWhatIsMissing_WhenACustomTriggerLeavesOutItsAttributes(string browser)
    {
        Assert.SkipWhen(Popped, ThePageFailsToRender);
        var from = Fixture.ServerLogs.GetSnapshot().Count;

        await OpenAsync(browser, "/menu-bare-trigger?mode=server");

        // The script's error ends the circuit, and the server logs it once the menu attaches.
        var said = false;
        for (var waited = 0; !said && waited < 5000; waited += 100)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            said = Fixture.ServerLogs.GetSnapshot().Skip(from).Any(record => record.Exception?.Message
                .Contains("A custom TbMenu trigger needs context.Attributes on its button.") == true);
        }

        Assert.True(said, "The server log should name the missing context.Attributes.");
    }

    public static TheoryData<string, bool> ChosenBy => new(
        from browser in AllBrowsers.Names from keyboard in new[] { true, false } select (browser, keyboard));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFollowALink_WhenTheMenuIsInteractive(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenAsync(browser, "/menu");

        await page.Tb().Menu("Go").ChooseAsync("Follow");

        await Expect(page).ToHaveURLAsync(new Regex("/menu#followed$"));
    }
}
