using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class OverlayTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Overlay(IPage page) => page.Locator("[data-part=overlay]");

    private async Task<ILocator> OpenClosableAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Closable" }).ClickAsync();
        var overlay = page.Locator("[data-part=overlay]:has([data-part=trigger])");
        await Expect(overlay).ToHaveAttributeAsync("data-ready", "");
        return overlay;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheMenuAndLeaveTheOverlay_WhenAMenuIsOpenAboveIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = await OpenClosableAsync(page);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Above menu" })).ToHaveAttributeAsync("aria-expanded", "false");
        await page.GetByRole(AriaRole.Button, new() { Name = "Above menu" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Stay" })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Menu)).ToBeHiddenAsync();
        await Expect(overlay).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(overlay).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheOverlayBeforeTheDialog_WhenAClosableOverlayIsOpenInsideIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        await page.GetByRole(AriaRole.Button, new() { Name = "Holder" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Holder dialog" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cover the dialog" }).ClickAsync();
        var overlay = dialog.Locator("[data-part=overlay]");
        await Expect(overlay).ToHaveAttributeAsync("data-ready", "");

        await page.Keyboard.PressAsync("Escape");

        await Expect(overlay).ToHaveCountAsync(0);
        await Expect(dialog).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseAPageLayerModal_WhenTheTopmostLayerIsAPageOverlayBelowIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        await page.GetByRole(AriaRole.Button, new() { Name = "Page-layer modal" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Page-layer dialog" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cover the dialog" }).ClickAsync();
        await Expect(dialog.Locator("[data-part=overlay]")).ToHaveAttributeAsync("data-ready", "");
        // The dialog's overlay covers the button, so the click is dispatched straight to the button.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cover the page" }).DispatchEventAsync("click");
        await Expect(page.Locator("[data-part=overlay]", new() { HasText = "Above menu" }))
            .ToHaveAttributeAsync("data-ready", "");

        await page.Keyboard.PressAsync("Escape");

        await Expect(dialog).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheFocusedWindow_WhenAnotherWindowHoldsTheTopmostLayer(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        await page.GetByRole(AriaRole.Button, new() { Name = "Windows" }).ClickAsync();
        var left = page.GetByRole(AriaRole.Dialog, new() { Name = "Left window" });
        var right = page.GetByRole(AriaRole.Dialog, new() { Name = "Right window" });
        // The windows open on top of each other, so the clicks go straight to their buttons.
        foreach (var (window, name) in new[] { (left, "Cover left"), (right, "Cover right") })
        {
            await window.GetByRole(AriaRole.Button, new() { Name = name }).DispatchEventAsync("click");
            await Expect(window.Locator("[data-part=overlay]")).ToHaveAttributeAsync("data-ready", "");
        }

        await left.GetByRole(AriaRole.Button, new() { Name = "Cover left" }).FocusAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(left).ToBeHiddenAsync();
        await Expect(right.Locator("[data-part=overlay]")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseThePopoverAndLeaveTheOverlay_WhenAPopoverIsOpenAboveIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = await OpenClosableAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Above popover" }).ClickAsync();
        await Expect(page.GetByText("Details")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByText("Details")).ToBeHiddenAsync();
        await Expect(overlay).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheDialogAndLeaveTheOverlay_WhenADialogIsOpenAboveIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = await OpenClosableAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Above dialog" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Dialog above" })).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Dialog above" })).ToBeHiddenAsync();
        await Expect(overlay).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(overlay).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheDialogAndLeaveTheOverlay_WhenAModalDialogIsOpenAboveIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = await OpenClosableAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Above modal" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Modal above" })).ToBeVisibleAsync();
        // A modal takes the key wherever focus is, even with none in it.
        await page.EvaluateAsync("() => document.activeElement.blur()");

        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Modal above" })).ToBeHiddenAsync();
        await Expect(overlay).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(overlay).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheOverlay_WhenAModelessDialogAboveItHasNoFocus(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = await OpenClosableAsync(page);
        var above = page.GetByRole(AriaRole.Button, new() { Name = "Above dialog" });
        await above.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Dialog above" })).ToBeVisibleAsync();
        await above.FocusAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(overlay).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseTheOverlay_WhenAManualPopoverIsOpen(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = await OpenClosableAsync(page);
        await page.EvaluateAsync("""
            () => {
                const notice = document.createElement('div');
                notice.popover = 'manual';
                document.body.append(notice);
                notice.showPopover();
            }
            """);

        await page.Keyboard.PressAsync("Escape");

        await Expect(overlay).ToHaveCountAsync(0);
    }

    // Forced colors keep a fill's alpha, so the scrim still dims the page in the system's own page color.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scrim_ShouldStaySeeThrough_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay", new() { ForcedColors = ForcedColors.Active });

        await page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" }).ClickAsync();
        await Expect(Overlay(page)).ToHaveAttributeAsync("data-ready", "");

        // When a computed color has an alpha, it's the last number before the closing parenthesis, after a comma or
        // a slash.
        var alpha = await Overlay(page).Locator("[data-part=scrim]").EvaluateAsync<double>("""
            scrim => Number(getComputedStyle(scrim).backgroundColor.match(/[,/]\s*([\d.]+)\)$/)?.[1])
            """);
        Assert.InRange(alpha, 0.1, 0.9);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldCloseOnAClickOnTheScrimOrEscape_WhenCloseOnClickIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var show = page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" });

        await show.ClickAsync();
        await Expect(Overlay(page)).ToHaveAttributeAsync("data-ready", "");
        await page.GetByText("Click outside this box").ClickAsync();
        await Expect(Overlay(page)).ToBeVisibleAsync();
        await page.Mouse.ClickAsync(5, 5);
        await Expect(Overlay(page)).ToHaveCountAsync(0);

        await show.ClickAsync();
        await Expect(Overlay(page)).ToHaveAttributeAsync("data-ready", "");
        await page.Keyboard.PressAsync("Escape");
        await Expect(Overlay(page)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldKeepFocusFromThePageAndGiveItBack_WhenAPageOverlayIsBlocking(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var show = page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" });

        // From the keyboard, since a click doesn't focus a button in Safari.
        await show.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Overlay(page)).ToHaveAttributeAsync("data-ready", "");
        await Expect(show).Not.ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body "
            + "|| !!document.activeElement.closest('[data-part=overlay]')"));
        Assert.False(await page.Locator("[data-part=announcer]")
            .EvaluateAsync<bool>("live => !!live.closest('[inert]')"));
        await page.Keyboard.PressAsync("Escape");
        await Expect(show).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldGiveTheFocusBack_WhenAPressOnItsScrimFocusesAnElementAroundIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var show = page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" });
        // As in an app shell, whose main area can take focus.
        await page.EvaluateAsync("() => document.querySelector('main').tabIndex = -1");
        await show.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Overlay(page)).ToHaveAttributeAsync("data-ready", "");
        await Expect(show).Not.ToBeFocusedAsync();

        await page.Mouse.ClickAsync(5, 5);

        await Expect(Overlay(page)).ToHaveCountAsync(0);
        await Expect(show).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldMoveFocusOntoItsContent_WhenItBlocksAFocusedControl(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var show = page.GetByRole(AriaRole.Button, new() { Name = "First", Exact = true });
        await show.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("[data-open-order] > [data-part=content]").First).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldKeepThePageBlocked_WhenTheFirstOfTwoBlockingOverlaysClosesFirst(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var first = page.GetByRole(AriaRole.Button, new() { Name = "First", Exact = true });
        await first.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Second" }).ClickAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Close the first" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Second", IncludeHidden = true }))
            .ToHaveCountAsync(0);

        Assert.True(await first.EvaluateAsync<bool>("button => !!button.closest('[inert]')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldLeaveTheLaterOverlayUsable_WhenTwoBlockingOverlaysOpenTogether(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        await page.GetByRole(AriaRole.Button, new() { Name = "Both" }).ClickAsync();
        await Expect(page.Locator("[inert]").GetByText("Second", new() { Exact = true })).ToHaveCountAsync(1);
        var close = page.GetByRole(AriaRole.Button, new() { Name = "Close the first" });

        Assert.False(await close.EvaluateAsync<bool>("button => !!button.closest('[inert]')"));
        await close.ClickAsync();

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Second", IncludeHidden = true }))
            .ToHaveCountAsync(0);
        Assert.True(await page.GetByRole(AriaRole.Button, new() { Name = "First", Exact = true })
            .EvaluateAsync<bool>("button => !!button.closest('[inert]')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldKeepALaterContainedOverlayInert_WhenAPageOverlayIsBlockingAboveIt(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");

        await page.GetByRole(AriaRole.Button, new() { Name = "Page and card" }).ClickAsync();

        await Expect(page.Locator("[inert]").GetByText("Cancel loading")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldMakeOnlyItsRegionInert_WhenAContainedOverlayIsBlocking(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var report = page.GetByRole(AriaRole.Region, new() { Name = "Quarterly report" });
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Load the report" });

        await toggle.ClickAsync();

        await Expect(report.Locator("[inert]")).Not.ToHaveCountAsync(0);
        Assert.True(await report.GetByRole(AriaRole.Button, new() { Name = "Open the details", IncludeHidden = true })
            .EvaluateAsync<bool>("button => !!button.closest('[inert]')"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Finish loading" }).ClickAsync();
        await Expect(report.Locator("[inert]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldStopThePageScrolling_WhileAPageOverlayLocksScroll(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var html = page.Locator("html");
        await Expect(html).ToHaveCSSAsync("overflow-y", "visible");

        await page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" }).ClickAsync();

        await Expect(html).ToHaveCSSAsync("overflow-y", "hidden");
        await Expect(Overlay(page)).ToHaveAttributeAsync("data-ready", "");
        await page.Keyboard.PressAsync("Escape");
        await Expect(html).ToHaveCSSAsync("overflow-y", "visible");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldCoverOnlyItsRegionAndCatchClicksThere_WhenContained(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay");
        var report = page.GetByRole(AriaRole.Region, new() { Name = "Quarterly report" });

        await page.GetByRole(AriaRole.Button, new() { Name = "Load the report" }).ClickAsync();

        var cover = (await Overlay(page).BoundingBoxAsync())!;
        var region = (await report.BoundingBoxAsync())!;
        // It covers the region inside its 1px border.
        Assert.Equal(region.X + 1, cover.X, tolerance: 0.5);
        Assert.Equal(region.Y + 1, cover.Y, tolerance: 0.5);
        Assert.Equal(region.Width - 2, cover.Width, tolerance: 0.5);
        Assert.Equal(region.Height - 2, cover.Height, tolerance: 0.5);
        var hit = await page.GetByRole(AriaRole.Button, new() { Name = "Open the details", IncludeHidden = true })
            .EvaluateAsync<string?>("""
                button => {
                    const box = button.getBoundingClientRect();
                    return document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2)?.dataset.part;
                }
                """);
        Assert.Equal("scrim", hit);
        await Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "Loading the report" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Overlay_ShouldAppearWithoutFading_WhenReducedMotionIsPreferred(string browser)
    {
        var page = await OpenAsync(browser, "/examples/overlay", new() { ReducedMotion = ReducedMotion.Reduce });

        await page.GetByRole(AriaRole.Button, new() { Name = "Show page overlay" }).ClickAsync();

        await Expect(Overlay(page)).ToHaveCSSAsync("animation-duration", "0s");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldCloseTheOverlayWithEscapeOrAClick_WhenItClosesOnClick(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        var overlay = page.Tb().Overlay();
        var closable = page.GetByRole(AriaRole.Button, new() { Name = "Closable" });

        await closable.ClickAsync();
        await Expect(overlay.Element).ToBeVisibleAsync();
        var opened = await overlay.IsOpenAsync();
        await overlay.PressEscapeAsync();
        var afterEscape = await overlay.IsOpenAsync();
        await closable.ClickAsync();
        await overlay.ClickAsync();

        Assert.Equal((true, false, false), (opened, afterEscape, await overlay.IsOpenAsync()));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldWaitForTheAppsOnClick_WhenTheOverlayDoesntCloseOnClick(string browser)
    {
        var page = await OpenAsync(browser, "/overlays");
        await page.GetByRole(AriaRole.Button, new() { Name = "Slow" }).ClickAsync();

        await page.Tb().Overlay("Slow cover").ClickAsync();

        Assert.Equal("1", await page.GetByTestId("slow").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldClickOnceInteractive_WhenTheOverlayIsOpenOnAPrerenderedPage(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/overlay-open");

        var clicking = page.Tb().Overlay("Loading cover").ClickAsync();
        await page.WaitForTimeoutAsync(300);
        held.SetResult();
        await clicking;

        Assert.Equal("1", await page.GetByTestId("clicks").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldRefuseToClick_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-overlay");

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(page.Tb().Overlay("Static cover").ClickAsync);

        Assert.Equal("On a static page the overlay does nothing; render the page interactively to use it.",
            refused.Message);
    }
}
