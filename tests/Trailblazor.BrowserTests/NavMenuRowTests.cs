using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class NavMenuRowTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Menu(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Site" });

    private static ILocator Toggle(IPage page, string group) =>
        Menu(page).GetByRole(AriaRole.Button, new() { Name = group });

    private static ILocator Link(IPage page, string name) => Menu(page).GetByRole(AriaRole.Link, new() { Name = name });

    // The script marks the button once it can close the popup on Escape and when focus leaves.
    private static async Task<IPage> ReadyAsync(IPage page)
    {
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("data-ready", "");
        await Expect(Toggle(page, "Settings")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private async Task<IPage> OpenRowAsync(string browser, BrowserNewContextOptions? options = null) =>
        await ReadyAsync(await OpenAsync(browser, "/nav-menu-row", options));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldOpenBelowItsButtonAndKeepFocusThere_WhenItsButtonIsPressed(string browser)
    {
        var page = await OpenRowAsync(browser);
        var trails = Toggle(page, "Trails");
        await trails.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(Link(page, "Ridge loop")).ToBeVisibleAsync();
        await Expect(trails).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(trails).ToBeFocusedAsync();
        var button = (await trails.BoundingBoxAsync())!;
        var popup = (await page.Locator("[data-part=group-items]:popover-open").BoundingBoxAsync())!;
        Assert.True(popup.Y >= button.Y + button.Height, $"The popup starts at {popup.Y}, above the button's bottom.");
        Assert.True(Math.Abs(popup.X - button.X) < 1, $"The popup starts at {popup.X}, the button at {button.X}.");
        // WebKit, as Safari does by default, leaves links out of Tab.
        if (browser != "webkit")
        {
            await page.Keyboard.PressAsync("Tab");
            await Expect(Link(page, "Ridge loop")).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldCloseAndGiveFocusBackToItsButton_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenRowAsync(browser);
        var trails = Toggle(page, "Trails");
        await trails.ClickAsync();
        await Link(page, "Ridge loop").FocusAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(Link(page, "Ridge loop")).ToBeHiddenAsync();
        await Expect(trails).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(trails).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldClose_WhenTheUserClicksOutsideIt(string browser)
    {
        var page = await OpenRowAsync(browser);
        await Toggle(page, "Trails").ClickAsync();
        await Expect(Link(page, "Ridge loop")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Heading, new() { Level = 1 }).ClickAsync();

        await Expect(Link(page, "Ridge loop")).ToBeHiddenAsync();
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldClose_WhenFocusLeavesIt(string browser)
    {
        var page = await OpenRowAsync(browser);
        await Toggle(page, "Trails").ClickAsync();
        await Link(page, "Lake walk").FocusAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(Toggle(page, "Settings")).ToBeFocusedAsync();
        await Expect(Link(page, "Lake walk")).ToBeHiddenAsync();
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Link(page, "Profile")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Toggle(page, "Trails")).ToBeFocusedAsync();
        await Expect(Link(page, "Profile")).ToBeHiddenAsync();
        await Expect(Toggle(page, "Settings")).ToHaveAttributeAsync("aria-expanded", "false");
    }

    // The server marks a closed group's list hidden only once it hears the browser closed it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldStayHidden_WhenItsClosedPopupLacksTheHiddenAttribute(string browser)
    {
        var page = await OpenRowAsync(browser);

        await page.Locator("[data-part=group-items]").First.EvaluateAsync("list => list.removeAttribute('hidden')");

        await Expect(Link(page, "Ridge loop")).ToBeHiddenAsync();
    }

    // Blazor's script never loads, so the page stays as the server rendered it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldMarkItsButton_WhenItHoldsThePageBeforeThePageIsInteractive(string browser)
    {
        var page = await OpenStaticAsync(browser, "/nav-menu-row/trails/ridge");
        await page.RouteAsync("**/_framework/blazor.web*.js", route => route.AbortAsync());

        await page.ReloadAsync();

        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("data-current", "");
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Toggle(page, "Settings")).Not.ToHaveAttributeAsync("data-current", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldCloseTheOtherGroup_WhenItOpens(string browser)
    {
        var page = await OpenRowAsync(browser);
        await Toggle(page, "Trails").ClickAsync();
        await Expect(Link(page, "Ridge loop")).ToBeVisibleAsync();

        await Toggle(page, "Settings").ClickAsync();

        await Expect(Link(page, "Profile")).ToBeVisibleAsync();
        await Expect(Link(page, "Ridge loop")).ToBeHiddenAsync();
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Toggle(page, "Settings")).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Link_ShouldCloseItsGroupAndMarkTheGroupsButton_WhenFollowed(string browser)
    {
        var page = await OpenRowAsync(browser);
        await Toggle(page, "Trails").ClickAsync();

        await Link(page, "Lake walk").ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/nav-menu-row/trails/lake$"));
        await Expect(Link(page, "Lake walk")).ToBeHiddenAsync();
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Toggle(page, "Trails")).ToHaveAttributeAsync("data-current", "");
        await Expect(Toggle(page, "Settings")).Not.ToHaveAttributeAsync("data-current", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldOpenBelowItsButtonFromTheRight_WhenTheTextRunsRightToLeft(string browser)
    {
        var page = await OpenRowAsync(browser);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        var settings = Toggle(page, "Settings");

        await settings.ClickAsync();

        await Expect(Link(page, "Profile")).ToBeVisibleAsync();
        var button = (await settings.BoundingBoxAsync())!;
        var popup = (await page.Locator("[data-part=group-items]:popover-open").BoundingBoxAsync())!;
        var (buttonEnd, popupEnd) = (button.X + button.Width, popup.X + popup.Width);
        Assert.True(Math.Abs(popupEnd - buttonEnd) < 1, $"The popup ends at {popupEnd}, the button at {buttonEnd}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldHighlightItsButton_WhenItHoldsTheCurrentPageAndColorsAreForced(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, "/nav-menu-row/trails/ridge",
            new() { ForcedColors = ForcedColors.Active }));
        var highlight = await page.EvaluateAsync<string>(@"() => {
            const probe = document.body.appendChild(document.createElement('div'));
            probe.style.cssText = 'background: Highlight; forced-color-adjust: none';
            return getComputedStyle(probe).backgroundColor; }");

        await Expect(Toggle(page, "Trails")).ToHaveCSSAsync("background-color", highlight);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldOpenFollowAndCloseThroughThePopups_WhenTheMenuIsARow(string browser)
    {
        var page = await OpenAsync(browser, "/nav-menu-row");
        var menu = page.Tb().NavMenu("Site");

        await menu.ExpandAsync("Settings");
        var opened = await menu.IsExpandedAsync("Settings");
        await menu.CollapseAsync("Settings");
        var closed = await menu.IsExpandedAsync("Settings");
        await menu.FollowAsync("Trails", "Ridge loop");

        Assert.Equal((true, false), (opened, closed));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("trails/ridge");
        Assert.Equal("Ridge loop", await menu.CurrentAsync());
    }
}
