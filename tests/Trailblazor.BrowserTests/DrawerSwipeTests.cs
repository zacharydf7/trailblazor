namespace Trailblazor.BrowserTests;

// Swipes are sent as the pointer events a browser sends for a touch it doesn't take over, which the header's
// touch-action makes every touch on it, and which works in every browser. Reduced motion lets a drawer rest at once.
public class DrawerSwipeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly BrowserNewContextOptions Still = new() { ReducedMotion = ReducedMotion.Reduce };

    private async Task<(IPage Page, ILocator Drawer)> OpenDrawerAsync(string browser, string opener, string title,
        string direction = "ltr")
    {
        var page = await OpenAsync(browser, "/examples/drawer", Still);
        await page.EvaluateAsync("direction => document.documentElement.dir = direction", direction);
        await page.GetByRole(AriaRole.Button, new() { Name = opener }).ClickAsync();
        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = title });
        await Expect(drawer).ToBeVisibleAsync();
        return (page, drawer);
    }

    private static ILocator Title(ILocator drawer) => drawer.GetByRole(AriaRole.Heading);

    // Puts a pointer down in the middle of the handle, moves it halfway and then all the way, and lifts it there after
    // holding still for the given milliseconds, or at once, as a flick, for 0. Gives how far the drawer had moved just
    // before the lift.
    private static async Task<(double X, double Y)> SwipeAsync(ILocator handle, int dx, int dy, int hold = 200,
        string pointerType = "touch")
    {
        var moved = await handle.EvaluateAsync<double[]>("""
            async (handle, [dx, dy, hold, pointerType]) => {
                const drawer = handle.closest('dialog');
                const box = handle.getBoundingClientRect();
                const start = drawer.getBoundingClientRect();
                const send = (type, part) => handle.dispatchEvent(new PointerEvent(type, {
                    bubbles: true, cancelable: true, pointerId: 7, pointerType, isPrimary: true,
                    button: type === 'pointermove' ? -1 : 0, clientX: box.left + box.width / 2 + part * Number(dx),
                    clientY: box.top + box.height / 2 + part * Number(dy) }));
                send('pointerdown', 0);
                send('pointermove', 0.5);
                send('pointermove', 1);
                const end = drawer.getBoundingClientRect();
                if (Number(hold) > 0) {
                    await new Promise(resolve => setTimeout(resolve, Number(hold)));
                }

                send('pointerup', 1);
                return [end.left - start.left, end.top - start.top];
            }
            """, new object[] { dx, dy, hold, pointerType });
        return (Math.Round(moved[0]), Math.Round(moved[1]));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldFollowTheFingerAndClose_WhenABottomSheetIsDraggedDownFarEnough(string browser)
    {
        var (page, drawer) = await OpenDrawerAsync(browser, "Open a bottom sheet", "Share trail");
        var opener = page.GetByRole(AriaRole.Button, new() { Name = "Open a bottom sheet" });
        // Touches on the header are the script's, not the browser's to scroll with.
        Assert.Equal("pinch-zoom", await drawer.Locator("[data-part=header]")
            .EvaluateAsync<string>("header => getComputedStyle(header).touchAction"));

        // Held still before the lift, so it closes for the distance, not as a flick.
        Assert.Equal((0, 300), await SwipeAsync(Title(drawer), 10, 300, hold: 1000));

        await Expect(drawer).ToBeHiddenAsync();
        await Expect(opener).ToBeFocusedAsync();
        // The drawer's Open turned false, so the button opens it again.
        await opener.ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldSlideBack_WhenLetGoSlowlyBeforeAThirdOfItsWidthOrDraggedAwayFromItsEdge(
        string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Filters", "Trail filters");

        Assert.Equal((0, 0), await SwipeAsync(Title(drawer), -200, 0));
        Assert.Equal((60, 0), await SwipeAsync(Title(drawer), 60, 0));

        // Read at once, not waited for: reduced motion puts it back without a slide.
        Assert.Equal("none", await drawer.EvaluateAsync<string>("drawer => getComputedStyle(drawer).translate"));
        await Expect(drawer).ToBeVisibleAsync();
    }

    // A third of the drawer's 384 pixels is 128. A finger held still before it lifts has no speed left, however fast
    // it moved first.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldSlideBack_WhenHeldStillShortOfAThirdBeforeLettingGo(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Filters", "Trail filters");

        Assert.Equal((100, 0), await SwipeAsync(Title(drawer), 100, 0, hold: 1000));
        Assert.Equal((100, 0), await SwipeAsync(Title(drawer), 100, 0, hold: 150));

        await Expect(drawer).ToHaveCSSAsync("translate", "none");
        await Expect(drawer).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldClose_WhenFlickedTowardItsEdge(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Filters", "Trail filters");

        await SwipeAsync(Title(drawer), 60, 0, hold: 0);

        await Expect(drawer).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldSlideBack_WhenFlickedLessThanTheSwipeDistance(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Filters", "Trail filters");

        Assert.Equal((30, 0), await SwipeAsync(Title(drawer), 30, 0, hold: 0));

        await Expect(drawer).ToHaveCSSAsync("translate", "none");
        await Expect(drawer).ToBeVisibleAsync();
    }

    // The attribute is what the drawer renders while it's Busy, as the bUnit tests check.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldStayPut_WhenSwipedWhileBusy(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Filters", "Trail filters");
        await drawer.EvaluateAsync("drawer => drawer.setAttribute('data-busy', '')");

        Assert.Equal((0, 0), await SwipeAsync(Title(drawer), 200, 0, hold: 0));

        await Expect(drawer).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldStayPut_WhenAMouseDragsItsHeaderOrAFingerDragsItsBody(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Open a bottom sheet", "Share trail");

        Assert.Equal((0, 0), await SwipeAsync(Title(drawer), 0, 300, pointerType: "mouse"));
        Assert.Equal((0, 0), await SwipeAsync(drawer.Locator("[data-part=body]"), 0, 300));

        await Expect(drawer).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldIgnoreSwipes_WhenNotMarkedSwipeable(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Open a bottom sheet", "Share trail");
        await drawer.EvaluateAsync("drawer => drawer.removeAttribute('data-swipe')");

        Assert.Equal((0, 0), await SwipeAsync(Title(drawer), 0, 300));

        await Expect(drawer).ToBeVisibleAsync();
        Assert.Equal("auto", await drawer.Locator("[data-part=header]")
            .EvaluateAsync<string>("header => getComputedStyle(header).touchAction"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldIgnoreSwipes_WhenItHasNoCloseButton(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Open a bottom sheet", "Share trail");
        await drawer.EvaluateAsync("drawer => drawer.querySelector('[data-part=close]').remove()");

        Assert.Equal((0, 0), await SwipeAsync(Title(drawer), 0, 300));

        await Expect(drawer).ToBeVisibleAsync();
        Assert.Equal("auto", await drawer.Locator("[data-part=header]")
            .EvaluateAsync<string>("header => getComputedStyle(header).touchAction"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldCloseTowardTheRight_WhenAStartDrawerIsSwipedInRightToLeftText(string browser)
    {
        var (_, drawer) = await OpenDrawerAsync(browser, "Open at the start", "Share trail", "rtl");

        Assert.Equal((0, 0), await SwipeAsync(Title(drawer), -300, 0));
        await Expect(drawer).ToBeVisibleAsync();
        await SwipeAsync(Title(drawer), 300, 0);

        await Expect(drawer).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drawer_ShouldSlideBack_WhenCanDismissKeepsItOpen(string browser)
    {
        var (page, drawer) = await OpenDrawerAsync(browser, "Trip note", "Trip note");
        await drawer.GetByRole(AriaRole.Textbox, new() { Name = "Note" }).FillAsync("Bring the ford map and water.");

        await SwipeAsync(Title(drawer), 300, 0);
        var confirm = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Discard the changes?" });
        await Expect(confirm).ToBeVisibleAsync();
        // While the app decides, the drawer waits where the finger left it.
        await Expect(drawer).Not.ToHaveCSSAsync("translate", "none");
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Keep editing" }).ClickAsync();

        await Expect(drawer).ToHaveCSSAsync("translate", "none");
        await Expect(drawer).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AppShell_ShouldCloseItsNavigationDrawer_WhenItsTitleBarIsSwipedTowardTheStart(string browser)
    {
        var page = await OpenAsync(browser, "/app-shell", new()
        {
            ViewportSize = new() { Width = 600, Height = 800 }, ReducedMotion = ReducedMotion.Reduce,
        });
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Navigation" });
        await button.ClickAsync();
        var drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" });
        await Expect(drawer).ToBeVisibleAsync();

        await SwipeAsync(Title(drawer), -300, 0, hold: 1000);

        await Expect(drawer).ToBeHiddenAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
    }
}
