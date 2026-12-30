using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class AccordionTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldMoveFocusToItsHeader_WhenCodeClosesItWithFocusInItsPanel(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var header = page.GetByRole(AriaRole.Button, new() { Name = "Editing", Exact = true });
        await Expect(header).ToHaveAttributeAsync("aria-expanded", "true");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(header).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(header).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldMoveFocusToItsHeader_WhenCodeClosesAnItemOnItsOwn(string browser)
    {
        var page = await OpenAsync(browser, "/accordion-item");
        var header = page.GetByRole(AriaRole.Button, new() { Name = "On its own", Exact = true });
        await page.GetByRole(AriaRole.Button, new() { Name = "Done" }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(header).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(header).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chevron_ShouldGrayWithTheTitle_WhenTheItemIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var header = page.GetByRole(AriaRole.Button, new() { Name = "Warranty" });
        await Expect(header).ToBeDisabledAsync();

        var title = await header.EvaluateAsync<string>("header => getComputedStyle(header).color");

        await Expect(header.Locator(".tb-accordion__chevron")).ToHaveCSSAsync("color", title);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Error_ShouldDescribeTheHeaderAndTakeTheDangerTone_WhenAnItemHasOne(string browser)
    {
        var page = await OpenAsync(browser, "/examples/accordion/errors");
        var delivery = page.Tb().AccordionItem("Delivery");

        await page.Tb().Button("Place order").ClickAsync();

        await Expect(delivery.Trigger).ToHaveAccessibleNameAsync("Delivery");
        await Expect(delivery.Trigger).ToHaveAccessibleDescriptionAsync("Add a postal code");
        Assert.Equal("Add a postal code", await delivery.ErrorAsync());
        // The header's color slides, so the check retries until it settles on the token's color.
        var danger = await SystemColorAsync(page, "var(--tb-color-danger-text)");
        await Expect(delivery.Trigger).ToHaveCSSAsync("color", danger);
        await delivery.ExpandAsync();
        await page.Tb().TextField("Postal code").EnterAsync("98101");
        Assert.Null(await delivery.ErrorAsync());
        await Expect(delivery.Trigger).ToHaveAccessibleDescriptionAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Error_ShouldShowInATooltipOnHoverAndKeyboardFocus_WhenAnItemHasOne(string browser)
    {
        var page = await OpenAsync(browser, "/examples/accordion/errors");
        var delivery = page.Tb().AccordionItem("Delivery");
        var tooltip = delivery.Trigger.Locator("[data-part=tooltip]");

        await page.Tb().Button("Place order").ClickAsync();
        await Expect(delivery.Trigger.Locator("[data-holder-focus][data-ready]")).ToBeAttachedAsync();
        await delivery.Trigger.Locator("[data-part=error-icon]").HoverAsync();

        await Expect(tooltip).ToBeVisibleAsync();
        await Expect(tooltip).ToHaveTextAsync("Add a postal code");
        await Expect(delivery.Trigger).ToHaveAccessibleNameAsync("Delivery");
        await Expect(delivery.Trigger).ToHaveAccessibleDescriptionAsync("Add a postal code");
        await page.Mouse.MoveAsync(0, 0);
        await Expect(tooltip).ToBeHiddenAsync();
        await page.Tb().AccordionItem("Payment").Trigger.FocusAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(delivery.Trigger).ToBeFocusedAsync();
        await Expect(tooltip).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(tooltip).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFindAnItemByItsTitleOrFullName_WhenItsHeaderShowsABadge(string browser)
    {
        var page = await OpenAsync(browser, "/accordion-item");

        await page.Tb().AccordionItem("On its own").CollapseAsync();
        var panel = await page.Tb().AccordionItem("Reviews").ExpandAsync();
        var shown = await panel.TextContentAsync();
        await page.Tb().AccordionItem("Reviews 3").CollapseAsync();

        Assert.Equal("Reviews content", shown?.Trim());
        await Expect(page.Tb().AccordionItem("Reviews").Trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task IsExpandedAsync_ShouldSayWhetherTheItemIsOpen_WhenItIsClosedAndOpened(string browser)
    {
        var page = await OpenAsync(browser, "/accordion-item");
        var item = page.Tb().AccordionItem("Reviews");

        await item.CollapseAsync();
        var closed = await item.IsExpandedAsync();
        await item.ExpandAsync();

        Assert.Equal((false, true), (closed, await item.IsExpandedAsync()));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldLeaveFocusAlone_WhenCodeClosesItWithFocusOutsideItsPanel(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var header = page.GetByRole(AriaRole.Button, new() { Name = "Editing", Exact = true });
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Toggle editing" });
        await Expect(header).ToHaveAttributeAsync("aria-expanded", "true");
        await toggle.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(header).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(toggle).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldOpenOneItemAtATimeFromTheKeyboard_WhenEnterOrSpaceIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var shipping = page.GetByRole(AriaRole.Button, new() { Name = "Shipping options" });
        var returns = page.GetByRole(AriaRole.Button, new() { Name = "Return policy" });
        await shipping.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(shipping).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Shipping options" })).ToBeVisibleAsync();

        await returns.FocusAsync();
        await page.Keyboard.PressAsync(" ");
        await Expect(returns).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Return policy" })).ToHaveTextAsync("Returns content");
        await Expect(shipping).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.GetByLabel("Notes")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldKeepWhatWasTyped_WhenAnItemIsClosedAndOpenedAgain(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Shipping options" });
        await trigger.ClickAsync();
        await page.GetByLabel("Notes").FillAsync("leave at the door");

        await trigger.ClickAsync();
        await Expect(page.GetByLabel("Notes")).ToBeHiddenAsync();
        await trigger.ClickAsync();

        await Expect(page.GetByLabel("Notes")).ToHaveValueAsync("leave at the door");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldMoveBetweenItsHeadersWithTheArrowsHomeAndEnd_WhenOneHasFocus(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        await Expect(page.Locator(".tb-accordion").First).ToHaveAttributeAsync("data-ready", "");
        ILocator Header(string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
        await Header("Shipping options").FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Header("Return policy")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Header("Care")).ToBeFocusedAsync();
        // Care's open panel holds a menu and a nested accordion, whose buttons aren't this accordion's headers.
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Header("Shipping options")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Header("Care")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Header("Shipping options")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");

        await Expect(Header("Care")).ToBeFocusedAsync();
        Assert.Equal(0, await page.EvaluateAsync<double>("() => scrollY"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldLeaveTheKeysToAMenuAndANestedAccordion_WhenTheyAreInAPanel(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        await Expect(page.Locator(".tb-accordion").First).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.Locator(".tb-accordion .tb-accordion")).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Button, new() { Name = "Washing" }).FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Drying" })).ToBeFocusedAsync();
        // The menu leaves Home alone, so focus stays only if the accordion does too.
        var menu = page.GetByRole(AriaRole.Button, new() { Name = "Care options" });
        await menu.FocusAsync();
        await page.Keyboard.PressAsync("Home");

        await Expect(menu).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldMarkItselfOpenOnceItsPanelStops_WhenItOpensAndCloses(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var policy = page.Tb().AccordionItem("Return policy");
        var item = policy.Trigger.Locator("xpath=ancestor::*[@data-part='item'][1]");
        // Whether the panel is still animating, checked once rather than retried like Expect.
        const string Moving = "item => item.querySelector(':scope > [data-part=panel]').getAnimations().length > 0";

        var panel = await policy.ExpandAsync();
        Assert.Equal("open", await item.GetAttributeAsync("data-state"));
        Assert.False(await item.EvaluateAsync<bool>(Moving));
        await Expect(panel).ToBeVisibleAsync();
        await policy.CollapseAsync();

        Assert.Equal("closed", await item.GetAttributeAsync("data-state"));
        Assert.False(await item.EvaluateAsync<bool>(Moving));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldMarkItselfOpenOnlyOnceItsLastMoveStops_WhenItIsReversedPartway(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/accordion");
        // Slow enough that each click lands before the move it reverses has stopped.
        await page.AddStyleTagAsync(new() { Content = ":root { --tb-motion-duration-normal: 2s; }" });
        var policy = page.Tb().AccordionItem("Return policy");
        var item = policy.Trigger.Locator("xpath=ancestor::*[@data-part='item'][1]");
        await Expect(policy.Trigger).ToHaveAttributeAsync("data-ready", "");

        // Open, close and open again, each reversing the move before it.
        for (var click = 0; click < 3; click++)
        {
            await policy.Trigger.ClickAsync();
            await Expect(item).ToHaveAttributeAsync("data-state", click % 2 == 0 ? "opening" : "closing");
        }

        await Expect(item).ToHaveAttributeAsync("data-state", "open");
        Assert.False(await item.EvaluateAsync<bool>(
            "item => item.querySelector(':scope > [data-part=panel]').getAnimations().length > 0"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldMarkItselfOpenAtOnce_WhenMotionIsReduced(string browser)
    {
        var page = await OpenAsync(browser, "/accordion", new() { ReducedMotion = ReducedMotion.Reduce });
        var item = page.Tb().AccordionItem("Return policy").Trigger.Locator("xpath=ancestor::*[@data-part='item'][1]");
        // Held, so the fallback timer can't be what marks it open.
        await HoldTimersAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Return policy" }).ClickAsync();

        await Expect(item).ToHaveAttributeAsync("data-state", "open");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionPanel_ShouldSlideOnlyWhenMotionIsAllowed_WhenAnItemOpens(string browser)
    {
        var moving = await OpenAsync(browser, "/accordion");
        var still = await OpenAsync(browser, "/accordion", new() { ReducedMotion = ReducedMotion.Reduce });
        // The open panel's transitioned properties, their durations and their delays.
        const string Transition = """
            panel => ['transitionProperty', 'transitionDuration', 'transitionDelay']
                .map(property => getComputedStyle(panel)[property])
            """;

        var opened = new List<string[]>();
        foreach (var page in new[] { moving, still })
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Return policy" }).ClickAsync();
            var panel = page.GetByRole(AriaRole.Region, new() { Name = "Return policy" });
            await Expect(panel).ToBeVisibleAsync();
            opened.Add(await panel.EvaluateAsync<string[]>(Transition));
        }

        Assert.StartsWith("grid-template-rows", opened[0][0]);
        Assert.NotEqual("0s", opened[0][1].Split(", ")[0]);
        // Opening shows the content at once, so it slides into view rather than appearing at the end.
        Assert.All(opened[0][2].Split(", "), delay => Assert.Equal("0s", delay));
        Assert.All(opened[1][1].Split(", "), duration => Assert.Equal("0s", duration));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldReachItsActionsAfterItsHeaderButLeaveThemToTab_WhenItHasHeaderActions(
        string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        await Expect(page.GetByTestId("trips")).ToHaveAttributeAsync("data-ready", "");
        var dayOne = page.GetByRole(AriaRole.Button, new() { Name = "Day one", Exact = true });
        var delete = page.GetByRole(AriaRole.Button, new() { Name = "Delete day one" });

        await dayOne.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(delete).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("deleted")).ToHaveTextAsync("1");
        await Expect(dayOne).ToHaveAttributeAsync("aria-expanded", "false");
        await dayOne.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Day two" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldOpenOnItsOwn_WhenNestedInAnotherItemsPanelOrOutsideAnAccordion(
        string browser)
    {
        // Reduced motion turns a chevron at once, so a wrongly turned one shows as soon as Day one opens.
        var page = await OpenAsync(browser, "/accordion", new() { ReducedMotion = ReducedMotion.Reduce });
        var dayOne = page.GetByRole(AriaRole.Button, new() { Name = "Day one", Exact = true });
        var gear = page.GetByRole(AriaRole.Button, new() { Name = "Gear list" });
        var packingTips = page.GetByRole(AriaRole.Button, new() { Name = "Packing tips" });

        await dayOne.ClickAsync();
        await Expect(dayOne).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(gear.Locator("[data-part=chevron]")).ToHaveCSSAsync("transform", "none");
        await gear.ClickAsync();
        await Expect(gear).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(dayOne).ToHaveAttributeAsync("aria-expanded", "true");
        await packingTips.ClickAsync();

        await Expect(packingTips).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Packing tips" })).ToHaveTextAsync(
            "Packing content");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldOpenTheItemHandBackItsPanelAndCloseIt_WhenGivenItsHeader(string browser)
    {
        var page = await OpenAsync(browser, "/examples/accordion");
        var sizing = page.Tb().AccordionItem("Sizing");

        var panel = await sizing.ExpandAsync();

        await Expect(panel).ToContainTextAsync("Sizes run true");
        await Expect(sizing.Trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await sizing.CollapseAsync();
        await Expect(sizing.Trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldOpenTheItem_WhenItIsOnItsOwnOrAlreadyOpen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/accordion");

        await page.Tb().AccordionItem("Care instructions").ExpandAsync();
        var shipping = await page.Tb().AccordionItem("Shipping").ExpandAsync();

        await Expect(page.Tb().AccordionItem("Care instructions").Trigger)
            .ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(shipping).ToContainTextAsync("two business days");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldThrow_WhenTheItemIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/accordion");

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().AccordionItem("Warranty").ExpandAsync());

        Assert.Contains("disabled", failure.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldOpenAnItemAndCloseTheOthers_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-disclosure");
        // The startup script, which handles the page until it's interactive, has loaded once the network is idle.
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var sizing = page.GetByRole(AriaRole.Button, new() { Name = "Sizing" });
        var care = page.GetByRole(AriaRole.Button, new() { Name = "Care" });
        // A disabled item that starts closed stays closed as the page loads.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Allergens" }))
            .ToHaveAttributeAsync("aria-expanded", "false");

        await care.ClickAsync();

        await Expect(care).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByText("Wash cold and hang to dry.")).ToBeVisibleAsync();
        await Expect(sizing).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.GetByText("Sizes run small.")).ToBeHiddenAsync();
        var recalls = page.Locator("[data-part=panel]", new() { HasText = "None this year." });
        await Expect(recalls).ToHaveAttributeAsync("inert", "");
        Assert.Null(await recalls.GetAttributeAsync("hidden"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldLeaveTheOthersOpen_WhenThePageIsStaticAndSeveralMayBeOpen(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-disclosure");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var returns = page.GetByRole(AriaRole.Button, new() { Name = "Returns" });

        await returns.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(returns).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Shipping" }))
            .ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldOpenTheItemHoldingTheText_WhenTheBrowserFindsItOnAStaticPage(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-disclosure#:~:text=hang%20to%20dry");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Care" }))
            .ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByText("Wash cold and hang to dry.")).ToBeVisibleAsync();
    }
}
