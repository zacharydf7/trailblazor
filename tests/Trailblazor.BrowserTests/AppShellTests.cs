using Trailblazor.Testing.Playwright;
using System.Text.RegularExpressions;

namespace Trailblazor.BrowserTests;

public class AppShellTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly BrowserNewContextOptions Narrow = new()
    {
        ViewportSize = new() { Width = 600, Height = 800 }, ReducedMotion = ReducedMotion.Reduce,
    };

    private static ILocator Beside(IPage page) => page.Locator("nav[data-part=navigation]");

    private static ILocator Aside(IPage page) => page.Locator("aside[data-part=aside]");

    // The shell closes its aside as the window narrows only once it knows the width, which data-ready marks.
    private static async Task<ILocator> DetailsAsync(IPage page)
    {
        await Expect(page.Locator("[data-part=app-shell][data-ready]")).ToHaveCountAsync(1);
        return Details(page);
    }

    private static ILocator Details(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Details" });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldMarkTheLinkToThePageItIsOn_WhenALinkIsFollowed(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        var home = Beside(page).GetByRole(AriaRole.Link, new() { Name = "Home" });
        var trips = Beside(page).GetByRole(AriaRole.Link, new() { Name = "Trips" });
        await Expect(home).ToHaveAttributeAsync("aria-current", "page");

        await trips.ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/app-shell/trips$"));
        await Expect(trips).ToHaveAttributeAsync("aria-current", "page");
        await Expect(home).Not.ToHaveAttributeAsync("aria-current", "page");
    }

    // Rendered on the server before the page is interactive, so the group is already open as it arrives.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldOpenTheGroupHoldingThePage_WhenThePageLoads(string browser)
    {
        var page = await OpenStaticAsync(browser, "/app-shell/settings/profile");

        await Expect(Beside(page).GetByRole(AriaRole.Button, new() { Name = "Settings" }))
            .ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Beside(page).GetByRole(AriaRole.Link, new() { Name = "Profile" }))
            .ToHaveAttributeAsync("aria-current", "page");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFollowALinkThroughItsGroupAndReadTheCurrentPage_WhenTheMenuIsBesideThePage(
        string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");

        await page.Tb().NavMenu("Main").FollowAsync("Settings", "Profile");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("settings/profile");
        Assert.Equal("Profile", await page.Tb().NavMenu("Main").CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldRefuseALinkInAClosedGroup_WhenThePathDoesntNameTheGroup(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");

        var closed = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().NavMenu("Main").FollowAsync("Profile"));

        Assert.Contains("closed group", closed.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadTheLinkWithTheLongestAddress_WhenALinkUnderAnotherIsCurrent(string browser)
    {
        var page = await OpenAsync(browser, "/nav-menu/trips/new");

        Assert.Equal("New trip", await page.Tb().NavMenu("Account").CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFollowTheLinkAtEachLevel_WhenALabelRepeatsInAGroup(string browser)
    {
        var page = await OpenAsync(browser, "/nav-menu");
        var heading = page.GetByRole(AriaRole.Heading, new() { Level = 1 });

        await page.Tb().NavMenu("Account").FollowAsync("Settings", "Overview");
        await Expect(heading).ToHaveTextAsync("settings/overview");
        await page.Tb().NavMenu("Account").FollowAsync("Overview");

        await Expect(heading).ToHaveTextAsync("overview");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldRefuseAGroupInAClosedGroup_WhenThePathDoesntNameTheOuterGroup(string browser)
    {
        var page = await OpenAsync(browser, "/nav-menu");

        var closed = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().NavMenu("Account").FollowAsync("Advanced", "Backups"));

        Assert.Contains("closed group", closed.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldOpenCloseAndReadAGroup_WhenGivenItsPath(string browser)
    {
        var page = await OpenAsync(browser, "/nav-menu");
        var menu = page.Tb().NavMenu("Account");

        await menu.ExpandAsync("Settings", "Advanced");
        var opened = (await menu.IsExpandedAsync("Settings"), await menu.IsExpandedAsync("Settings", "Advanced"));
        await menu.CollapseAsync("Settings");
        var closed = (await menu.IsExpandedAsync("Settings"), await menu.IsExpandedAsync("Settings", "Advanced"));
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => menu.CollapseAsync("Advanced"));
        await menu.CollapseAsync("Settings", "Advanced");

        Assert.Equal((true, true), opened);
        Assert.Equal((false, true), closed);
        Assert.Contains("closed group", refused.Message);
        Assert.Equal((true, false), (await menu.IsExpandedAsync("Settings"),
            await menu.IsExpandedAsync("Settings", "Advanced")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFollowTheDrawersLink_WhenTheDrawerIsOpenOnANarrowWindow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", new() { ViewportSize = new() { Width = 600, Height = 800 } });
        await page.GetByRole(AriaRole.Button, new() { Name = "Navigation" }).ClickAsync();

        await page.Tb().NavMenu().FollowAsync("Trips");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("trips");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldOpenTheGroupOnceInteractive_WhenThePageIsStillPrerendered(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/app-shell");

        var following = page.Tb().NavMenu("Main").FollowAsync("Settings", "Profile");
        await page.WaitForTimeoutAsync(300);
        held.SetResult();
        await following;

        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("settings/profile");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldRefuseToOpenAGroup_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-nav-menu");

        var still = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().NavMenu("Account").FollowAsync("Settings", "Profile"));

        Assert.Contains("static page", still.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SkipLink_ShouldShowAndMoveFocusToTheContent_WhenItIsUsed(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        var skip = page.GetByRole(AriaRole.Link, new() { Name = "Skip to content" });

        await skip.FocusAsync();
        Assert.True((await skip.BoundingBoxAsync())!.Width > 20, "The focused skip link is still hidden.");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("main[data-part=main]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "After the heading" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldKeepTheBarAndNavigationInView_WhenThePageScrolls(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");

        await page.EvaluateAsync("() => scrollTo(0, 1500)");
        await page.WaitForFunctionAsync("() => scrollY > 1000");

        var bar = (await page.Locator("[data-part=app-bar]").BoundingBoxAsync())!;
        var navigation = (await Beside(page).BoundingBoxAsync())!;
        Assert.Equal((0, Math.Round(bar.Height)), (Math.Round(bar.Y), Math.Round(navigation.Y)));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldScrollAFocusedControlOutFromUnderTheBar_WhenTheBarCoversIt(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        var button = page.GetByRole(AriaRole.Button, new() { Name = "After the heading" });
        await button.EvaluateAsync("button => scrollTo(0, button.getBoundingClientRect().top + scrollY - 10)");
        await page.WaitForFunctionAsync("() => scrollY > 0");

        await button.FocusAsync();

        var bar = (await page.Locator("[data-part=app-bar]").BoundingBoxAsync())!;
        Assert.True((await button.BoundingBoxAsync())!.Y >= bar.Height - 1, "The focused button is under the bar.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldScrollAFocusedControlOutFromUnderATallerBar_WhenTheRootSetsItsHeight(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        await page.EvaluateAsync("() => document.documentElement.style.setProperty('--tb-app-bar-height', '5rem')");
        var button = page.GetByRole(AriaRole.Button, new() { Name = "After the heading" });
        await button.EvaluateAsync("button => scrollTo(0, button.getBoundingClientRect().top + scrollY - 10)");
        await page.WaitForFunctionAsync("() => scrollY > 0");

        await button.FocusAsync();

        var bar = (await page.Locator("[data-part=app-bar]").BoundingBoxAsync())!;
        Assert.Equal(80, Math.Round(bar.Height));
        Assert.True((await button.BoundingBoxAsync())!.Y >= bar.Height - 1, "The focused button is under the bar.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldTakeItsHeightAndNavigationWidth_WhenTheRootSetsThem(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");

        await page.EvaluateAsync("""
            () => {
                document.documentElement.style.setProperty('--tb-app-shell-height', '2000px');
                document.documentElement.style.setProperty('--tb-app-shell-navigation-width', '300px');
            }
            """);

        await Expect(page.Locator(".tb-app-shell")).ToHaveCSSAsync("min-height", "2000px");
        Assert.Equal(300, Math.Round((await Beside(page).BoundingBoxAsync())!.Width));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MenuButton_ShouldNarrowTheNavigationToARail_WhenTheWindowIsWide(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        var wide = (await Beside(page).BoundingBoxAsync())!.Width;

        await page.GetByRole(AriaRole.Button, new() { Name = "Navigation" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Navigation" }))
            .ToHaveAttributeAsync("aria-expanded", "false");
        var rail = (await Beside(page).BoundingBoxAsync())!.Width;
        Assert.True(rail < wide / 2, $"The rail is {rail} wide, against {wide} open.");
        await Expect(Beside(page).GetByRole(AriaRole.Link, new() { Name = "Trips" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MenuButton_ShouldOpenTheNavigationInADrawer_WhenTheWindowIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", Narrow);
        await Expect(Beside(page)).ToBeHiddenAsync();
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Navigation" });

        await button.ClickAsync();
        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" });
        await Expect(drawer.GetByRole(AriaRole.Navigation, new() { Name = "Main" })).ToBeVisibleAsync();
        await drawer.GetByRole(AriaRole.Link, new() { Name = "Trips" }).ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/app-shell/trips$"));
        await Expect(drawer).ToBeHiddenAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldHighlightTheCurrentLink_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", new() { ForcedColors = ForcedColors.Active });
        var highlight = await page.EvaluateAsync<string>(@"() => {
            const probe = document.body.appendChild(document.createElement('div'));
            probe.style.cssText = 'background: Highlight; forced-color-adjust: none';
            return getComputedStyle(probe).backgroundColor; }");

        await Expect(Beside(page).GetByRole(AriaRole.Link, new() { Name = "Home" }))
            .ToHaveCSSAsync("background-color", highlight);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NavMenu_ShouldGrayADisabledLinkAndGroup_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/app-shell/disabled-links",
            new() { ForcedColors = ForcedColors.Active });
        var gray = await SystemColorAsync(page, "GrayText");

        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Reports" })).ToHaveCSSAsync("color", gray);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Admin" })).ToHaveCSSAsync("color", gray);
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Home" })).Not.ToHaveCSSAsync("color", gray);
    }

    [Theory]
    [InlineData("chromium", 767, false)]
    [InlineData("chromium", 768, true)]
    [InlineData("firefox", 767, false)]
    [InlineData("firefox", 768, true)]
    [InlineData("webkit", 767, false)]
    [InlineData("webkit", 768, true)]
    public async Task AppShell_ShouldKeepItsNavigationBesideOnlyFrom768px_WhenTheWindowIsAtTheBreakpoint(string browser,
        int width, bool beside)
    {
        var page = await OpenAsync(browser, "/app-shell",
            new() { ViewportSize = new() { Width = width, Height = 800 } });

        if (beside)
        {
            await Expect(Beside(page)).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Beside(page)).ToBeHiddenAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Aside_ShouldSitBesideThePageAtTheEnd_WhenOpenedOnAWideWindow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        await Details(page).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        var aside = page.GetByRole(AriaRole.Complementary, new() { Name = "Trip details" });
        await Expect(aside).ToBeVisibleAsync();
        var main = (await page.Locator("main[data-part=main]").BoundingBoxAsync())!;
        var shell = (await page.Locator("[data-part=app-shell]").BoundingBoxAsync())!;
        var box = (await aside.BoundingBoxAsync())!;
        Assert.Equal((Math.Round(main.X + main.Width), Math.Round(shell.X + shell.Width)),
            (Math.Round(box.X), Math.Round(box.X + box.Width)));
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Expect(Details(page)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Aside_ShouldOpenInADrawerAndGiveFocusBackOnEscape_WhenOpenedOnANarrowWindow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", Narrow);

        await Details(page).ClickAsync();
        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Trip details" });
        await Expect(drawer.GetByRole(AriaRole.Complementary, new() { Name = "Trip details" })).ToBeVisibleAsync();
        await Expect(drawer.GetByRole(AriaRole.Textbox, new() { Name = "Trip notes" })).ToBeFocusedAsync();
        var box = (await drawer.BoundingBoxAsync())!;
        Assert.Equal(600, Math.Round(box.X + box.Width));
        await page.Keyboard.PressAsync("Escape");

        await Expect(drawer).ToBeHiddenAsync();
        await Expect(Details(page)).ToBeFocusedAsync();
        await Expect(Details(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Aside(page)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Aside_ShouldCloseOnNarrowingAndMoveBesideThePageOnWidening_WhenTheWindowIsResized(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", new() { ReducedMotion = ReducedMotion.Reduce });
        await (await DetailsAsync(page)).ClickAsync();
        await Expect(Aside(page)).ToBeVisibleAsync();

        await page.SetViewportSizeAsync(600, 800);
        await Expect(Details(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Aside(page)).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Details(page).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Trip details" })).ToBeVisibleAsync();
        await page.SetViewportSizeAsync(1280, 800);

        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Expect(Aside(page)).ToBeVisibleAsync();
        await Expect(Details(page)).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory]
    [InlineData("chromium", "Lg", 1023, false)]
    [InlineData("chromium", "Lg", 1024, true)]
    [InlineData("chromium", "Xs", 390, true)]
    [InlineData("firefox", "Lg", 1023, false)]
    [InlineData("firefox", "Lg", 1024, true)]
    [InlineData("firefox", "Xs", 390, true)]
    [InlineData("webkit", "Lg", 1023, false)]
    [InlineData("webkit", "Lg", 1024, true)]
    [InlineData("webkit", "Xs", 390, true)]
    public async Task DrawerBelow_ShouldKeepTheNavigationBesideOnlyFromIt_WhenTheWindowIsAtIt(string browser,
        string breakpoint, int width, bool beside)
    {
        var page = await OpenAsync(browser, $"/app-shell?below={breakpoint}",
            new() { ViewportSize = new() { Width = width, Height = 800 } });
        var drawerButton = page.Locator("[data-part=menu-button]");

        if (beside)
        {
            await Expect(Beside(page)).ToBeVisibleAsync();
            await Expect(drawerButton).ToBeHiddenAsync();
        }
        else
        {
            await Expect(Beside(page)).ToBeHiddenAsync();
            await Expect(drawerButton).ToBeVisibleAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawerBelow_ShouldOpenTheAsideInADrawer_WhenTheWindowIsNarrowerThanIt(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?below=Lg",
            new() { ViewportSize = new() { Width = 1000, Height = 800 } });

        await Details(page).ClickAsync();

        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Trip details" });
        await Expect(drawer.GetByRole(AriaRole.Textbox, new() { Name = "Trip notes" })).ToBeFocusedAsync();
        await Expect(Aside(page)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawerBelow_ShouldMoveTheNavigationIntoItsDrawer_WhenTheWindowNarrowsPastIt(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?below=Lg", new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(Beside(page)).ToBeVisibleAsync();

        await page.SetViewportSizeAsync(1000, 800);
        await Expect(Beside(page)).ToBeHiddenAsync();
        await page.Locator("[data-part=menu-button]").ClickAsync();

        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" });
        await Expect(drawer.GetByRole(AriaRole.Navigation, new() { Name = "Main" })).ToBeVisibleAsync();
    }

    // Blazor's script never loads, so the page stays as the server rendered it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawerBelow_ShouldLayOutTheShell_WhenThePageIsNotInteractiveYet(string browser)
    {
        var page = await OpenStaticAsync(browser, "/app-shell?below=Lg",
            new() { ViewportSize = new() { Width = 1023, Height = 800 } });
        await page.RouteAsync("**/_framework/blazor.web*.js", route => route.AbortAsync());

        await page.ReloadAsync();

        await Expect(Beside(page)).ToBeHiddenAsync();
        await Expect(page.Locator("[data-part=menu-button]")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=collapse-button]")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Aside_ShouldGiveFocusToTheContent_WhenTheWindowNarrowsWithFocusInIt(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", new() { ReducedMotion = ReducedMotion.Reduce });
        await (await DetailsAsync(page)).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var notes = Aside(page).GetByRole(AriaRole.Textbox, new() { Name = "Trip notes" });
        await notes.FocusAsync();

        await page.SetViewportSizeAsync(600, 800);

        await Expect(Aside(page)).ToHaveCountAsync(0);
        await Expect(page.Locator("main[data-part=main]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Aside_ShouldLeaveFocusInThePage_WhenTheWindowNarrowsWithFocusThere(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", new() { ReducedMotion = ReducedMotion.Reduce });
        await (await DetailsAsync(page)).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Aside(page)).ToBeVisibleAsync();
        var button = page.GetByRole(AriaRole.Button, new() { Name = "After the heading" });
        await button.FocusAsync();

        await page.SetViewportSizeAsync(600, 800);

        await Expect(Aside(page)).ToHaveCountAsync(0);
        await Expect(button).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task BottomNavigation_ShouldStayAtTheBottomAndMarkThePage_WhenTheWindowIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?bottom=true", Narrow);
        var bar = page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
        var trips = bar.GetByRole(AriaRole.Link, new() { Name = "Trips" });
        await Expect(bar.GetByRole(AriaRole.Link, new() { Name = "Home" }))
            .ToHaveAttributeAsync("aria-current", "page");
        var box = (await bar.BoundingBoxAsync())!;
        Assert.Equal(800, Math.Round(box.Y + box.Height));

        await trips.ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/app-shell/trips\\?bottom=true$"));
        await Expect(trips).ToHaveAttributeAsync("aria-current", "page");
    }

    // How far a link's text runs past each side of the link, or 0 where it doesn't.
    private static Task<double[]> OverrunAsync(ILocator link, string text) => link.EvaluateAsync<double[]>("""
        (link, text) => {
            const label = link.querySelector('[data-part=label]');
            label.textContent = text;
            const range = document.createRange();
            range.selectNodeContents(label);
            const [inner, outer] = [range.getBoundingClientRect(), link.getBoundingClientRect()];
            return [outer.left - inner.left, inner.right - outer.right, outer.top - inner.top,
                inner.bottom - outer.bottom].map(past => Math.max(0, past));
        }
        """, text);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Navigation_ShouldShowAllOfALongLabel_WhenCollapsedToARail(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell");
        await page.GetByRole(AriaRole.Button, new() { Name = "Navigation" }).ClickAsync();
        await Expect(page.Locator(".tb-app-shell--collapsed")).ToBeVisibleAsync();

        var link = Beside(page).GetByRole(AriaRole.Link, new() { Name = "Trips" });

        Assert.All(await OverrunAsync(link, "Administration and saved places"), past => Assert.InRange(past, 0, 0.5));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task BottomNavigation_ShouldShowALabelOnTwoLines_WhenItIsTooLongForOne(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?bottom=true", Narrow);

        var link = page.Locator("[data-part=bottom-navigation]").GetByRole(AriaRole.Link, new() { Name = "Trips" });

        Assert.All(await OverrunAsync(link, "Trips we saved for later"), past => Assert.InRange(past, 0, 0.5));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task BottomNavigation_ShouldBeHidden_WhenTheWindowIsWide(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?bottom=true");

        await Expect(Beside(page)).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=bottom-navigation]")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task BottomNavigation_ShouldScrollAFocusedControlOutFromUnderTheBar_WhenTheBarCoversIt(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?bottom=true", Narrow);
        var button = page.GetByRole(AriaRole.Button, new() { Name = "At the end" });
        await button.EvaluateAsync(
            "button => scrollTo(0, button.getBoundingClientRect().top + scrollY - innerHeight + 20)");
        await page.WaitForFunctionAsync("() => scrollY > 0");

        await button.FocusAsync();

        var bar = (await page.Locator("[data-part=bottom-navigation]").BoundingBoxAsync())!;
        var box = (await button.BoundingBoxAsync())!;
        Assert.True(box.Y + box.Height <= bar.Y + 1,
            $"The focused button ends at {box.Y + box.Height}, under the bar at {bar.Y}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadTheBottomBarOrFollowTheDrawersLink_WhenTheWindowIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?bottom=true", Narrow);
        var current = await page.Tb().NavMenu("Main").CurrentAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Navigation" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" })).ToBeVisibleAsync();

        await page.Tb().NavMenu("Main").FollowAsync("Trips");

        Assert.Equal("Home", current);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("trips");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TopNavigation_ShouldSitInARowInTheAppBar_WhenTheWindowIsWide(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell?top=true");
        var bar = page.Locator("header[data-part=app-bar]");
        var navigation = bar.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
        var home = navigation.GetByRole(AriaRole.Link, new() { Name = "Home" });
        var trips = navigation.GetByRole(AriaRole.Link, new() { Name = "Trips" });

        await Expect(home).ToHaveAttributeAsync("aria-current", "page");
        await Expect(page.Locator("nav.tb-app-shell__navigation")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=collapse-button]")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=menu-button]")).ToBeHiddenAsync();
        var (homeBox, tripsBox) = ((await home.BoundingBoxAsync())!, (await trips.BoundingBoxAsync())!);
        Assert.Equal(homeBox.Y, tripsBox.Y);
        Assert.True(tripsBox.X > homeBox.X, $"Trips starts at {tripsBox.X}, before Home at {homeBox.X}.");
        var mainBox = (await page.Locator("main[data-part=main]").BoundingBoxAsync())!;
        var barBox = (await bar.BoundingBoxAsync())!;
        Assert.Equal(barBox.X, mainBox.X);
        await Expect(navigation.GetByRole(AriaRole.Button, new() { Name = "Settings" }))
            .ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TopNavigation_ShouldOpenInTheDrawerAsAColumn_WhenTheWindowIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell/settings/profile?top=true&bottom=true", Narrow);
        await Expect(page.Locator("header [data-part=navigation]")).ToBeHiddenAsync();
        await Expect(page.Locator("[data-part=bottom-navigation]")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Navigation" }).ClickAsync();

        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" });
        var settings = drawer.GetByRole(AriaRole.Button, new() { Name = "Settings" });
        await Expect(settings).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(drawer.GetByRole(AriaRole.Link, new() { Name = "Profile" })).ToBeVisibleAsync();
        await Expect(drawer.Locator("ul.tb-nav-menu")).ToHaveCSSAsync("flex-direction", "column");
        await Expect(drawer.Locator("[data-part=group-items]")).Not.ToHaveAttributeAsync("popover", "auto");
    }
}
