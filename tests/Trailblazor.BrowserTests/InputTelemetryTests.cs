namespace Trailblazor.BrowserTests;

// What a use says made it, in trailblazor.input, where the browser's own script works that out. The page runs on the
// server, whose meter the test can hear.
public sealed class InputTelemetryTests(BrowserFixture fixture, TrailblazorMeterListener meter)
    : BrowserTest(fixture), IClassFixture<TrailblazorMeterListener>
{
    // Sends the pointer events a browser sends for a swipe toward the start of the line.
    private static Task SwipeAsync(ILocator surface) => surface.EvaluateAsync("""
        surface => {
            const box = surface.getBoundingClientRect();
            const send = (type, moved) => surface.dispatchEvent(new PointerEvent(type, {
                bubbles: true, cancelable: true, pointerId: 7, pointerType: 'touch', isPrimary: true,
                button: type === 'pointermove' ? -1 : 0, clientX: box.left + box.width / 2 - moved,
                clientY: box.top + box.height / 2 }));
            send('pointerdown', 0);
            send('pointermove', 60);
            send('pointerup', 120);
        }
        """);

    private List<object?> Inputs(string name) => meter.Read("trailblazor.control.used", name, "trailblazor.input");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Swipe_ShouldCountAsAPointer_WhenItTurnsACarouselOrALightbox(string browser)
    {
        meter.Clear();
        var page = await OpenAsync(browser, "/input-telemetry?mode=server");
        var carousel = page.GetByRole(AriaRole.Region, new() { Name = "Trail photos" });
        await Expect(carousel).ToHaveAttributeAsync("data-ready", "");
        var frame = page.Locator("dialog.tb-lightbox [data-part=frame]");

        await SwipeAsync(carousel.Locator("[data-part=slide]:not([hidden])"));
        await Expect(carousel.Locator("[data-part=slide]:not([hidden])")).ToHaveTextAsync(["Cedar"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open photos" }).ClickAsync();
        await SwipeAsync(page.Locator("dialog.tb-lightbox [data-part=stage]"));
        await Expect(frame).ToHaveAttributeAsync("data-index", "1");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(frame).ToHaveAttributeAsync("data-index", "0");

        Assert.Equal(["pointer"], Inputs("photos"));
        Assert.Equal(["pointer", "keyboard"], Inputs("viewer"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldSayWhatOpenedIt_WhenClickedOrOpenedWithEnter(string browser)
    {
        meter.Clear();
        var page = await OpenAsync(browser, "/input-telemetry?mode=server");
        var opened = page.GetByTestId("opened");

        await page.GetByRole(AriaRole.Gridcell, new() { Name = "Pine" }).ClickAsync();
        await Expect(opened).ToHaveTextAsync("Pine");
        await page.Keyboard.PressAsync("Enter");
        await Expect(opened).ToHaveTextAsync("PinePine");

        Assert.Equal(["pointer", "keyboard"], Inputs("trails"));
    }
}
