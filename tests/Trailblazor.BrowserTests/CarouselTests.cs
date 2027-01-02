using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class CarouselTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Featured(IPage page) =>
        page.GetByRole(AriaRole.Region, new() { Name = "Featured trails" });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldShowTheNextSlideAndReadItOut_WhenNextIsPressedFromTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var next = Featured(page).GetByRole(AriaRole.Button, new() { Name = "Next slide" });
        await next.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(Featured(page).GetByRole(AriaRole.Group, new() { Name = "2 of 3" })).ToBeVisibleAsync();
        await Expect(Featured(page).GetByRole(AriaRole.Group, new() { Name = "1 of 3" })).ToBeHiddenAsync();
        await Expect(page.GetByText("Showing Cedar Flats.")).ToBeVisibleAsync();
        await Expect(next).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldPutASlideInItsPlace_WhenItComesLaterThanTheOnesAfterIt(string browser)
    {
        var page = await OpenAsync(browser, "/carousel-late-slide");
        var carousel = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });
        await Expect(carousel).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Button, new() { Name = "Promote a trail" }).ClickAsync();

        await Expect(carousel.GetByRole(AriaRole.Group, new() { Name = "2 of 4" })).ToHaveTextAsync("Pine");
        await Expect(page.GetByTestId("shown")).ToHaveTextAsync("1");
        await carousel.GetByRole(AriaRole.Button, new() { Name = "Previous slide" }).ClickAsync();
        await Expect(carousel.GetByRole(AriaRole.Group, new() { Name = "1 of 4" })).ToHaveTextAsync("Aspen");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldStepAndJumpBetweenSlides_WhenThePageIsInteractive(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var trails = page.Tb().Carousel("Featured trails");

        await trails.NextAsync();
        await trails.GoToAsync(2);
        await trails.NextAsync();

        Assert.Equal((3, 0), (await trails.CountAsync(), await trails.ActiveIndexAsync()));
        await Expect(page.GetByText("Showing Pine Hollow loop.")).ToBeVisibleAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => page.Tb().Carousel("Trip steps").PreviousAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldStepSlidesThatTurnByThemselves_WhenTheyAreTurning(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var photos = page.Tb().Carousel("Trail photos");

        await photos.NextAsync();
        var first = await photos.ActiveIndexAsync();
        await photos.NextAsync();
        await photos.PreviousAsync();
        var back = await photos.ActiveIndexAsync();
        await photos.GoToAsync(2);

        // The pointer rests on the slides, which pauses them, so the slide the helper moved to stays shown.
        Assert.Equal((first, 2), (back, await photos.ActiveIndexAsync()));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldMoveTheCarouselOnceInteractive_WhenThePageIsStillPrerendered(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/examples/carousel");

        var moving = page.Tb().Carousel("Featured trails").NextAsync();
        await page.WaitForTimeoutAsync(300);
        held.SetResult();
        await moving;

        await Expect(page.GetByText("Showing Cedar Flats.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldTabThroughItsControlsInOrder_WhenTabbedInto(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        await Featured(page).GetByRole(AriaRole.Button, new() { Name = "Previous slide" }).FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(Featured(page).GetByRole(AriaRole.Button, new() { Name = "Next slide" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(Featured(page).GetByRole(AriaRole.Button, new() { Name = "Slide 1" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldPauseItsTurningSlides_WhenThePointerIsOverIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var photos = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "off");

        await photos.HoverAsync();

        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "polite");
        await page.Mouse.MoveAsync(0, 0);
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "off");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldStartWithItsSlidesStill_WhenTheUserAsksForReducedMotion(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel", new() { ReducedMotion = ReducedMotion.Reduce });
        var photos = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });

        await Expect(photos.GetByRole(AriaRole.Button, new() { Name = "Start slide rotation" })).ToBeVisibleAsync();
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "polite");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldKeepFocusOnNext_WhenTheKeysReachTheLastSlideOfOneThatDoesntLoop(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var steps = page.GetByRole(AriaRole.Region, new() { Name = "Trip steps" });
        var next = steps.GetByRole(AriaRole.Button, new() { Name = "Next slide" });
        await next.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");

        await Expect(steps.GetByRole(AriaRole.Group, new() { Name = "Step 3, sign in" })).ToBeVisibleAsync();
        await Expect(next).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(next).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldStopItsSlidesAtTheStopButton_WhenTabbedInto(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var photos = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "off");
        // A button just before the carousel, so one Tab moves focus into it.
        await photos.EvaluateAsync("section => { const before = document.createElement('button'); "
            + "before.textContent = 'Before'; section.before(before); before.focus(); }");

        await page.Keyboard.PressAsync("Tab");
        await page.Mouse.MoveAsync(0, 0);

        await Expect(photos.GetByRole(AriaRole.Button, new() { Name = "Start slide rotation" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "polite");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldKeepItsSlidesTurning_WhenAClickFocusesAButtonAndThePointerLeaves(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var photos = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "off");

        await photos.GetByRole(AriaRole.Button, new() { Name = "Next slide" }).ClickAsync();
        await page.Locator("body").ClickAsync(new() { Position = new() { X = 1, Y = 1 } });

        await Expect(photos.GetByRole(AriaRole.Button, new() { Name = "Stop slide rotation" })).ToBeVisibleAsync();
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "off");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldStopItsSlides_WhenTabMovesFocusOnFromAClickedButton(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel");
        var photos = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });
        var next = photos.GetByRole(AriaRole.Button, new() { Name = "Next slide" });
        await Expect(photos.Locator("[data-part=slides]")).ToHaveAttributeAsync("aria-live", "off");
        await next.ClickAsync();
        // Safari doesn't focus a button when it's clicked, so focus it here as the other browsers' clicks do.
        await next.FocusAsync();

        // Tab and not Shift+Tab, which moves nothing after a click in WebKit on Linux.
        await page.Keyboard.PressAsync("Tab");
        await page.Mouse.MoveAsync(0, 0);

        await Expect(photos.GetByRole(AriaRole.Button, new() { Name = "Start slide rotation" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldMarkTheShownSlidesButtonInTheSystemHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel", new() { ForcedColors = ForcedColors.Active });
        var picks = Featured(page).Locator("[data-part=pick]");

        var colors = await picks.EvaluateAllAsync<string[]>(
            "picks => picks.map(pick => getComputedStyle(pick, '::before').backgroundColor)");

        Assert.Equal(await SystemColorAsync(page, "Highlight"), colors[0]);
        Assert.NotEqual(colors[0], colors[1]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickTemplate_ShouldRingTheShownSlidesButtonAndKeepEachEasyToPress_WhenGiven(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel/templates");
        var picks = page.Locator("[data-part=pick]");

        await Expect(picks.First).ToHaveCSSAsync("box-shadow", new Regex("0px 0px 0px 2px"));
        await Expect(picks.Nth(1)).ToHaveCSSAsync("box-shadow", "none");
        Assert.True(await picks.EvaluateAllAsync<bool>("""
            picks => picks.map(pick => pick.getBoundingClientRect()).every(box => box.width >= 24 && box.height >= 24)
            """));
        // Forced colors take shadows away, so an outline shows it there.
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        await Expect(picks.First).ToHaveCSSAsync("outline-color", await SystemColorAsync(page, "Highlight"));
        await Expect(picks.First).ToHaveCSSAsync("outline-width", "2px");
        await Expect(picks.Nth(1)).ToHaveCSSAsync("outline-style", "none");
    }
}
