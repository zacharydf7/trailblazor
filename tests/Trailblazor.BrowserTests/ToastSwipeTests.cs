namespace Trailblazor.BrowserTests;

// Swipes are sent as the pointer events a browser sends for a touch it doesn't take over for scrolling, which works in
// every browser. Reduced motion lets a toast rest at once.
public class ToastSwipeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly BrowserNewContextOptions Still = new() { ReducedMotion = ReducedMotion.Reduce };

    private async Task<(IPage Page, ILocator Toast)> OpenToastAsync(string browser,
        BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/toasts", options ?? Still);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ask for a rating" }).ClickAsync();
        var toast = page.Locator("[data-part=toast]");
        await Expect(toast).ToBeVisibleAsync();
        return (page, toast);
    }

    // Puts a pointer down in the middle of the part, moves it halfway and then all the way, and lifts it there after
    // holding still for the given milliseconds, or at once, as a flick, for 0. Gives how far the toast had moved just
    // before the lift.
    private static async Task<double> SwipeAsync(ILocator part, int dx, int hold = 200, string pointerType = "touch",
        string end = "pointerup")
    {
        var moved = await part.EvaluateAsync<double>("""
            async (part, [dx, hold, pointerType, end]) => {
                const toast = part.closest('[data-part=toast]');
                const box = part.getBoundingClientRect();
                const start = toast.getBoundingClientRect();
                const send = (type, share) => part.dispatchEvent(new PointerEvent(type, {
                    bubbles: true, cancelable: true, pointerId: 7, pointerType, isPrimary: true,
                    button: type === 'pointermove' ? -1 : 0, clientX: box.left + box.width / 2 + share * Number(dx),
                    clientY: box.top + box.height / 2 }));
                send('pointerdown', 0);
                send('pointermove', 0.5);
                send('pointermove', 1);
                const moved = toast.getBoundingClientRect().left - start.left;
                if (Number(hold) > 0) {
                    await new Promise(resolve => setTimeout(resolve, Number(hold)));
                }

                send(end, 1);
                return moved;
            }
            """, new object[] { dx, hold, pointerType, end });
        return Math.Round(moved);
    }

    private static ILocator Message(ILocator toast) => toast.Locator("[data-part=message]");

    public static MatrixTheoryData<string, int> Ways => new(AllBrowsers.Names, [130, -130, -400]);

    // A third of the toast's 352 pixels is about 117. The finger holds still before it lifts, so the toast closes for
    // the distance, not as a flick, and it keeps going the way it was going.
    [Theory, MemberData(nameof(Ways))]
    public async Task Toast_ShouldFollowTheFingerAndCloseAsWithDismiss_WhenSlidPastAThirdOfItsWidth(string browser,
        int distance)
    {
        var (page, toast) = await OpenToastAsync(browser, new());
        await toast.EvaluateAsync("""
            toast => {
                const start = toast.getBoundingClientRect().left;
                new MutationObserver(() => {
                    toast.getAnimations().forEach(each => each.finish());
                    window.goesTo = toast.getBoundingClientRect().left - start;
                }).observe(toast, { attributeFilter: ['data-leaving'] });
            }
            """);

        Assert.Equal(distance, await SwipeAsync(Message(toast), distance));

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("rating closed: CloseButton");
        await Expect(toast).ToHaveCountAsync(0);
        var left = await page.EvaluateAsync<double>("() => window.goesTo");
        Assert.Equal(distance switch { 130 => 352, -130 => -352, _ => -400 }, Math.Round(left));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldClose_WhenFlickedShortOfAThirdOfItsWidth(string browser)
    {
        var (_, toast) = await OpenToastAsync(browser);

        await SwipeAsync(Message(toast), 60, hold: 0);

        await Expect(toast).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldSlideBack_WhenLetGoTooSoonOrTheBrowserTakesTheTouchOver(string browser)
    {
        var (_, toast) = await OpenToastAsync(browser);

        // Slowly short of a third, a flick short of the swipe distance, and a scroll that began as a slide.
        Assert.Equal(100, await SwipeAsync(Message(toast), 100));
        await Expect(toast).ToHaveCSSAsync("translate", "none");
        Assert.Equal(-30, await SwipeAsync(Message(toast), -30, hold: 0));
        await Expect(toast).ToHaveCSSAsync("translate", "none");
        Assert.Equal(200, await SwipeAsync(Message(toast), 200, end: "pointercancel"));

        await Expect(toast).ToHaveCSSAsync("translate", "none");
        await Expect(toast).Not.ToHaveAttributeAsync("data-leaving", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldStayPut_WhenAMouseOrPenDragsItOrAFingerDragsASliderInIt(string browser)
    {
        var (_, toast) = await OpenToastAsync(browser);

        Assert.Equal(0, await SwipeAsync(Message(toast), 200, pointerType: "mouse"));
        Assert.Equal(0, await SwipeAsync(Message(toast), 200, pointerType: "pen"));
        Assert.Equal(0, await SwipeAsync(toast.GetByRole(AriaRole.Slider, new() { Name = "Rating" }), 200));
        Assert.Equal(0, await SwipeAsync(toast.Locator(".tb-slider__track").First, 200));

        await Expect(toast).ToBeVisibleAsync();
        await Expect(toast).Not.ToHaveAttributeAsync("data-leaving", "");
    }

    // Only Chromium takes a real touch. A slide up or down is the page's to scroll with.
    [Fact]
    public async Task Toast_ShouldCloseOrLetThePageScroll_WhenARealFingerSlidesItSidewaysOrUp()
    {
        var page = await OpenAsync("chromium", "/toasts",
            new() { HasTouch = true, IsMobile = true, ViewportSize = new() { Width = 390, Height = 844 } });
        await page.EvaluateAsync("() => document.body.style.minHeight = '3000px'");
        await page.GetByRole(AriaRole.Button, new() { Name = "Upload" }).TapAsync();
        var toast = page.Locator("[data-part=toast]");
        await Expect(toast).ToHaveCSSAsync("opacity", "1");
        var box = (await Message(toast).BoundingBoxAsync())!;
        var (x, y) = (box.X + 40, box.Y + box.Height / 2);

        await DialogMoveAndResizeTests.SwipeAsync(page, (x, y), (x + 20, y - 300));
        await page.WaitForFunctionAsync("() => scrollY > 100");
        await Expect(toast).ToHaveCSSAsync("translate", "none");
        await DialogMoveAndResizeTests.SwipeAsync(page, (x, y), (x + 200, y));

        await Expect(toast).ToHaveCountAsync(0);
    }
}
