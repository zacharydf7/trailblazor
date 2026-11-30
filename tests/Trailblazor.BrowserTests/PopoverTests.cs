using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class PopoverTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Trigger(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Panel_ShouldMatchTheTriggersWidthStopAtItsHeightAndKeepItsGap_WhenSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Map layers on the trail" });
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Map layers on the trail" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");

        await trigger.ClickAsync();
        // The panel is placed in the frame after it opens, and gets data-side once it is.
        await Expect(panel).ToHaveAttributeAsync("data-side", "bottom");
        // The panel moves a few pixels as it fades in, so it is measured once it has stopped.
        await WaitForFadesAsync(page);

        var (button, box) = ((await trigger.BoundingBoxAsync())!, (await panel.BoundingBoxAsync())!);
        Assert.Equal(button.Width, box.Width, tolerance: 1);
        Assert.Equal(button.Y + button.Height + 4, box.Y, tolerance: 1);
        // 10rem tall at most, with the rest of the layers a scroll away.
        Assert.True(box.Height <= 161);
        Assert.True(await panel.EvaluateAsync<bool>("panel => panel.scrollHeight > panel.clientHeight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Panel_ShouldKeepItsOwnHeight_WhenItsPopoverIsInsideOneWithAMaxHeight(string browser)
    {
        var page = await OpenAsync(browser, "/popover-nested-height");
        var outer = page.GetByRole(AriaRole.Button, new() { Name = "Trip" });
        await Expect(outer).ToHaveAttributeAsync("data-ready", "");
        await outer.ClickAsync();
        var inner = page.GetByRole(AriaRole.Button, new() { Name = "Packing list" });
        await Expect(inner).ToHaveAttributeAsync("data-ready", "");

        await inner.ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Packing list" });
        await Expect(panel).ToHaveAttributeAsync("data-side", new Regex("."));

        Assert.True((await panel.BoundingBoxAsync())!.Height > 100);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenThroughTheTestingHelper_WhenItAttachesOnFirstUse(string browser)
    {
        var page = await OpenAsync(browser, "/popover-on-use");

        var panel = await page.Tb().Popover("Filters").OpenAsync();

        await Expect(panel).ToContainTextAsync("Filter options");
        await Expect(Trigger(page, "Filters")).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenOnTheFirstHover_WhenItAttachesOnFirstUseAndOpensOnHover(string browser)
    {
        var page = await OpenAsync(browser, "/popover-on-use");
        await Expect(Trigger(page, "Details")).ToHaveAttributeAsync("data-attach-on-use", "");

        await Trigger(page, "Details").HoverAsync();

        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Details" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldLeaveFocusWhereItWent_WhenAnotherControlTakesItBeforeThePopoverHearsItClosed(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Filters");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();
        await HoldBackTheClosedToggleAsync(page, "[data-part=panel]");

        await page.Keyboard.PressAsync("Escape");
        await Expect(panel).ToBeHiddenAsync();
        var elsewhere = await FocusElsewhereBeforeTheCloseIsHeardAsync(page);

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(elsewhere).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldTakeFocusAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Filters");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();

        // Both in one task, so the browser reports one toggle, from open to open.
        await panel.EvaluateAsync("panel => { panel.hidePopover(); panel.showPopover(); }");

        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldGiveFocusToItsTrigger_WhenItWasOpenedFromCodeAndEscapeClosesIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        await Expect(Trigger(page, "Filters")).ToHaveAttributeAsync("data-ready", "");
        // This button has the focus as the panel opens, where the browser would put it back. The trigger gets it.
        await page.GetByRole(AriaRole.Button, new() { Name = "Show filter options" }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(panel).ToBeHiddenAsync();
        await Expect(Trigger(page, "Filters")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldGiveFocusToItsTrigger_WhenTheControlItWasOpenedFromIsGoneAsItCloses(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        await Expect(Trigger(page, "Filters")).ToHaveAttributeAsync("data-ready", "");
        var opener = page.GetByRole(AriaRole.Button, new() { Name = "Show filter options" });
        // Enter, since a click doesn't give a button focus in every browser.
        await opener.PressAsync("Enter");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();
        await opener.EvaluateAsync("button => { button.style.display = 'none'; }");
        await Expect(opener).ToBeHiddenAsync();

        await page.Keyboard.PressAsync("Escape");

        // The browser would have nowhere to put focus back, and the trigger has it before the panel hides.
        await Expect(panel).ToBeHiddenAsync();
        await Expect(Trigger(page, "Filters")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldTakeFocusAndGiveItBack_WhenOpenedAndClosedWithTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Filters");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(panel).ToBeVisibleAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();
        // The panel is placed in the frame after it opens, and gets data-side once it is.
        await Expect(panel).ToHaveAttributeAsync("data-side", "bottom");
        await WaitForFadesAsync(page);
        var (button, box) = ((await trigger.BoundingBoxAsync())!, (await panel.BoundingBoxAsync())!);
        Assert.True(box.Y >= button.Y + button.Height, "The panel should open below its trigger.");

        await page.Keyboard.PressAsync("Escape");

        await Expect(panel).ToBeHiddenAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldPlaceItselfAndTakeFocus_WhenClickedBeforeItsScriptHasLoaded(string browser)
    {
        var (page, script) = await OpenWithAScriptHeldAsync(browser, "/examples/popover", "**/popover.*js");
        var trigger = Trigger(page, "Filters");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });

        await trigger.ClickAsync();
        await Expect(panel).ToBeVisibleAsync();
        await Expect(trigger).Not.ToHaveAttributeAsync("data-ready", "");
        script.SetResult();

        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(panel).ToHaveAttributeAsync("style", new Regex("--_tb-anchored-offset"));
    }

    // A toggle still queued when the script replays the opening must not open the panel a second time.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldLeaveFocusWhereItIs_WhenAnOpeningIsReportedTwice(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Filters");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(panel.GetByLabel("Only open items")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(panel.GetByLabel("Only open items")).Not.ToBeFocusedAsync();

        await panel.EvaluateAsync(
            "panel => panel.dispatchEvent(Object.assign(new Event('toggle'), { newState: 'open' }))");

        await Expect(panel.GetByLabel("Only open items")).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldCloseFromCodeAndOnAClickElsewhere_WhenItsOpenIsBound(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");

        var panel = await page.Tb().Popover("Filters").OpenAsync();
        await panel.GetByLabel("Only open items").CheckAsync();
        await panel.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();
        await Expect(panel).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Filter state", Exact = true }))
            .ToHaveTextAsync("Open items");

        await page.Tb().Popover("Filters").OpenAsync();
        await page.Mouse.ClickAsync(5, 5);
        await Expect(panel).ToBeHiddenAsync();
        await Expect(Trigger(page, "Filters")).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldStayClosed_WhenEscapeClosesItBeforeTheHoverDelayEnds(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Keyboard shortcuts");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        // The click's pointer starts the hover delay; a paused clock keeps Escape inside it even on a slow machine.
        await HoldTimersAsync(page);

        await trigger.ClickAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Clock.RunForAsync(400);

        Assert.Equal("false", await trigger.GetAttributeAsync("aria-expanded"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenWithoutTakingFocusAndCloseOnEscape_WhenHovered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Keyboard shortcuts");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" });

        await trigger.HoverAsync();
        await Expect(panel).ToBeVisibleAsync();
        await Expect(trigger).Not.ToBeFocusedAsync();
        var (button, box) = ((await trigger.BoundingBoxAsync())!, (await panel.BoundingBoxAsync())!);
        // It opens on top, or flips below when the page has no room above the trigger.
        Assert.True(box.Y + box.Height <= button.Y || box.Y >= button.Y + button.Height,
            "The panel should open beside its trigger, not over it.");
        await panel.HoverAsync();
        await page.WaitForTimeoutAsync(600);
        await Expect(panel).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(panel).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldStayOpenAndTakeFocus_WhenTheTriggerIsClickedAfterAHover(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Keyboard shortcuts");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" });
        await trigger.HoverAsync();
        await Expect(panel).ToBeVisibleAsync();

        await trigger.ClickAsync();
        await page.Mouse.MoveAsync(5, 5);
        await page.WaitForTimeoutAsync(600);

        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldStayOpen_WhenTheUserWorksInAHoverOpenedPanelAndThePointerLeaves(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var trigger = Trigger(page, "Keyboard shortcuts");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" });
        await trigger.HoverAsync();
        await Expect(panel).ToBeVisibleAsync();

        await panel.ClickAsync();
        await page.Mouse.MoveAsync(5, 5);
        await page.WaitForTimeoutAsync(600);

        await Expect(panel).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldNotCloseAnotherPopover_WhenAHoverTriggerIsRestedOn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var filters = await page.Tb().Popover("Filters").OpenAsync();

        await Trigger(page, "Keyboard shortcuts").HoverAsync();
        await page.WaitForTimeoutAsync(600);

        await Expect(filters).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" })).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenOnHover_WhenItSitsInsideAnotherOpenPopover(string browser)
    {
        var page = await OpenAsync(browser, "/popover");
        var filters = await page.Tb().Popover("Filters").OpenAsync();
        var hint = Trigger(page, "What does status mean?");
        await Expect(hint).ToHaveAttributeAsync("data-ready", "");

        await hint.HoverAsync();

        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "What does status mean?" })).ToBeVisibleAsync();
        await Expect(filters).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldClose_WhenTabMovesFocusOutOfThePanel(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");
        var panel = await page.Tb().Popover("Filters").OpenAsync();
        await panel.GetByRole(AriaRole.Button, new() { Name = "Apply" }).FocusAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(panel).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenFromAnIconTriggerAndFromCode_WhenAskedEitherWay(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");

        var notifications = await page.Tb().Popover("Notifications").OpenAsync();
        await Expect(notifications).ToHaveTextAsync("You're all caught up.");
        await page.Tb().Popover("Notifications").CloseAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Show filter options" }).ClickAsync();

        var filters = page.GetByRole(AriaRole.Dialog, new() { Name = "Filter the report" });
        await Expect(filters).ToBeVisibleAsync();
        await Expect(filters.GetByLabel("Only open items")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PopoverHelper_ShouldOpenAndCloseAPopover_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-popover");

        var panel = await page.Tb().Popover("Help").OpenAsync();
        await Expect(panel).ToHaveTextAsync("Ask the team in the help channel.");
        await page.Tb().Popover("Help").CloseAsync();

        await Expect(panel).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenFromACustomTrigger_WhenItsAttributesAreOnAButton(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover");

        var panel = await page.Tb().Popover("Ada Lovelace").OpenAsync();

        await Expect(panel).ToHaveAccessibleNameAsync("Ada Lovelace");
        await Expect(panel.GetByRole(AriaRole.Link, new() { Name = "Account settings" })).ToBeFocusedAsync();
        await page.Tb().Popover("Ada Lovelace").CloseAsync();
        await Expect(panel).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldOpenNeitherOnAClickNorOnHover_WhenDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/popover-disabled");
        var help = Trigger(page, "Help");
        var account = page.GetByRole(AriaRole.Button, new() { Name = "Account" });
        await Expect(help).ToHaveAttributeAsync("data-ready", "");

        await help.HoverAsync(new() { Force = true });
        await page.WaitForTimeoutAsync(600);
        await help.ClickAsync(new() { Force = true });
        await account.ClickAsync(new() { Force = true });

        await Expect(help).ToBeDisabledAsync();
        await Expect(account).ToBeDisabledAsync();
        await Expect(page.Locator("[data-part=panel]:popover-open")).ToHaveCountAsync(0);
    }

    // Closing the panel in the task that opened it merges the two toggle events into one that says it stayed closed.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldTellTheParentItClosed_WhenItClosesBeforeTheOpeningFromCodeIsReported(string browser)
    {
        Assert.SkipWhen(Popped, PatchesTheWindow);
        var page = await OpenAsync(browser, "/popover");
        await Expect(Trigger(page, "Notes")).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("""
            () => {
                const show = HTMLElement.prototype.showPopover;
                HTMLElement.prototype.showPopover = function (...options) {
                    show.apply(this, options);
                    this.hidePopover();
                    window.openedFromCode = true;
                };
            }
            """);

        await page.GetByRole(AriaRole.Button, new() { Name = "Open the notes" }).ClickAsync();
        // The server renders the popover open before it asks the script to open it, so a "closed" after this can only
        // come from the report.
        await page.WaitForFunctionAsync("() => window.openedFromCode");

        await Expect(page.GetByTestId("notes-open")).ToHaveTextAsync("closed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldClose_WhenTabLeavesItsLastControlAndNothingFollowsOnThePage(string browser)
    {
        Assert.SkipWhen(browser == "firefox", "Headless Firefox keeps focus on the last control when Tab has nowhere "
            + "to go, where a browser with a toolbar moves it to the toolbar.");
        var page = await OpenAsync(browser, "/popover-last");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Trail notes" });
        await trigger.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Clear notes" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldStayOpen_WhenFocusLeavesThePageAfterATabAControlKept(string browser)
    {
        var page = await OpenAsync(browser, "/popover-last");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Indent notes" });
        await trigger.ClickAsync();
        var field = page.GetByLabel("Indented");
        await Expect(field).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");
        // Focus leaves with no related target, as when the window loses focus.
        await field.EvaluateAsync("field => field.blur()");

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
    }
}
