namespace Trailblazor.BrowserTests;

// Swipes are sent as the pointer events a browser sends for a touch it doesn't take over for scrolling, which works
// in every browser.
public class CarouselSwipeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Carousel(IPage page, string name = "Trail photos") =>
        page.GetByRole(AriaRole.Region, new() { Name = name });

    private static ILocator ShownSlides(ILocator carousel) => carousel.Locator("[data-part=slide]:not([hidden])");

    private async Task<IPage> OpenSwipingAsync(string browser, bool rtl = false,
        BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, $"/carousel-swipe?rtl={rtl}", options);
        await Expect(Carousel(page)).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    // Puts a pointer down in the middle of the shown slide, moves it halfway and lifts it at the end of the drag.
    private static Task SendDragAsync(ILocator carousel, int dx, int dy, string pointerType = "touch") =>
        ShownSlides(carousel).First.EvaluateAsync("""
            (slide, [dx, dy, pointerType]) => {
                const box = slide.getBoundingClientRect();
                const send = (type, part) => slide.dispatchEvent(new PointerEvent(type, {
                    bubbles: true, cancelable: true, pointerId: 7, pointerType, isPrimary: true,
                    button: type === 'pointermove' ? -1 : 0, clientX: box.left + box.width / 2 + part * Number(dx),
                    clientY: box.top + box.height / 2 + part * Number(dy) }));
                send('pointerdown', 0);
                send('pointermove', 0.5);
                send('pointerup', 1);
            }
            """, new object[] { dx, dy, pointerType });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldTurnTheWayTheFingerSwipes_WhenSwipedSideways(string browser)
    {
        var carousel = Carousel(await OpenSwipingAsync(browser));

        await SendDragAsync(carousel, -120, 10);
        await Expect(ShownSlides(carousel)).ToHaveTextAsync(["Cedar"]);
        await SendDragAsync(carousel, 120, -10);

        await Expect(ShownSlides(carousel)).ToHaveTextAsync(["Pine"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldTurnTheOtherWay_WhenSwipedInRightToLeftText(string browser)
    {
        var carousel = Carousel(await OpenSwipingAsync(browser, rtl: true));

        await SendDragAsync(carousel, 120, 0);
        await Expect(ShownSlides(carousel)).ToHaveTextAsync(["Cedar"]);
        await SendDragAsync(carousel, -120, 0);

        await Expect(ShownSlides(carousel)).ToHaveTextAsync(["Pine"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldLeaveTheSlideAndTheScrollToThePage_WhenAFingerDragsUpOrAMouseDragsSideways(
        string browser)
    {
        var carousel = Carousel(await OpenSwipingAsync(browser));

        await SendDragAsync(carousel, -60, 150);
        await SendDragAsync(carousel, -120, 0, "mouse");
        await SendDragAsync(carousel, -30, 0);
        // A swipe that counts turns once, so the drags before it turned nothing.
        await SendDragAsync(carousel, -120, 0);

        await Expect(ShownSlides(carousel)).ToHaveTextAsync(["Cedar"]);
        // Up and down drags are the browser's, which scrolls the page with them.
        Assert.Equal("pan-y pinch-zoom", await carousel.Locator("[data-part=slides]")
            .EvaluateAsync<string>("slides => getComputedStyle(slides).touchAction"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldIgnoreSwipes_WhenSwipeableIsOff(string browser)
    {
        var maps = Carousel(await OpenSwipingAsync(browser), "Trail maps");
        await Expect(maps).ToHaveAttributeAsync("data-ready", "");

        await SendDragAsync(maps, -120, 0);
        await maps.GetByRole(AriaRole.Button, new() { Name = "Next slide" }).ClickAsync();

        await Expect(ShownSlides(maps)).ToHaveTextAsync(["Cedar map"]);
        Assert.Equal("auto", await maps.Locator("[data-part=slides]")
            .EvaluateAsync<string>("slides => getComputedStyle(slides).touchAction"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldTurnWithoutAMove_WhenSwipedWithReducedMotion(string browser)
    {
        var page = await OpenSwipingAsync(browser, options: new() { ReducedMotion = ReducedMotion.Reduce });
        var carousel = Carousel(page);
        await carousel.EvaluateAsync("""
            carousel => new MutationObserver(() => window.moved ||= carousel.querySelector('[data-move]') !== null)
                .observe(carousel, { subtree: true, attributes: true })
            """);

        await SendDragAsync(carousel, -120, 0);
        await Expect(ShownSlides(carousel)).ToHaveTextAsync(["Cedar"]);

        Assert.False(await page.EvaluateAsync<bool>("() => window.moved === true"));
    }
}
