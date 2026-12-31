using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A drag belongs to the finger, mouse or pen that started it, whatever another finger does meanwhile. Only Chromium
// takes several of them from a test.
[Collection(nameof(PointerDrags))]
public class SecondFingerTests(BrowserFixture fixture) : DockManagerPage(fixture)
{
    private static BrowserNewContextOptions Touch => new() { HasTouch = true };

    [Theory]
    [InlineData("the header", false)]
    [InlineData("the header", true)]
    [InlineData("the grip", false)]
    [InlineData("the grip", true)]
    public async Task Dialog_ShouldFollowOnlyWhatStartedTheDrag_WhenAFingerLandsMeanwhile(string by, bool withTheMouse)
    {
        var page = await OpenAsync("chromium", "/dialogs", Touch);
        await page.GetByRole(AriaRole.Button, new() { Name = "Movable" }).TapAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Movable" });
        var resizes = by == "the grip";
        var handle = resizes ? dialog.GetByRole(AriaRole.Button, new() { Name = "Resize" })
            : dialog.GetByRole(AriaRole.Heading);

        await AssertFollowsWhatStartedAsync(page, withTheMouse, handle, async () =>
        {
            var box = (await dialog.BoundingBoxAsync())!;
            return resizes ? box.X + box.Width : box.X;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DockSeparator_ShouldFollowOnlyWhatStartedTheDrag_WhenAFingerLandsMeanwhile(bool withTheMouse)
    {
        var page = await OpenDockAsync("chromium", options: Touch);
        var separator = Separator(page, "Resize Trails");

        await AssertFollowsWhatStartedAsync(page, withTheMouse, separator,
            async () => (await separator.BoundingBoxAsync())!.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DockWindow_ShouldFollowOnlyWhatStartedTheDrag_WhenAFingerLandsMeanwhile(bool withTheMouse)
    {
        var page = await OpenDockAsync("chromium", options: Touch);
        await page.Tb().Dock().FloatAsync("Gear");
        var window = page.Locator(".tb-dock__group--floating");

        await AssertFollowsWhatStartedAsync(page, withTheMouse, window,
            async () => (await window.BoundingBoxAsync())!.X, 0.6f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GridColumn_ShouldFollowOnlyWhatStartedTheDrag_WhenAFingerLandsMeanwhile(bool withTheMouse)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync("chromium", "/examples/data-grid", Touch));
        var header = GridResizeTests.Header(page, "Name");

        await AssertFollowsWhatStartedAsync(page, withTheMouse, header.Locator("[data-part=resize]"),
            async () => (await header.BoundingBoxAsync())!.Width);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ColorPad_ShouldFollowOnlyWhatStartedTheDrag_WhenAFingerLandsMeanwhile(bool withTheMouse)
    {
        var page = await OpenAsync("chromium", "/color-picker", Touch);
        await ColorPickerTests.Field(page, "Accent").GetByRole(AriaRole.Button, new() { Name = "Choose a color" })
            .TapAsync();
        var pad = ColorPickerTests.Picker(page).Locator("[data-part=pad]");
        await Expect(pad).ToHaveAttributeAsync("data-ready", "");
        var thumb = pad.Locator(".tb-color-picker__pad-thumb");

        await AssertFollowsWhatStartedAsync(page, withTheMouse, pad,
            async () => (await thumb.BoundingBoxAsync())!.X, 0.4f);
    }

    [Fact]
    public async Task SignaturePad_ShouldDrawOnlyTheFirstFingersStroke_WhenASecondOneLandsDuringIt()
    {
        var page = await OpenAsync("chromium", "/signature-pad", Touch);
        var surface = page.Locator("[data-part=surface]");
        await Expect(surface).ToHaveAttributeAsync("data-ready", "");
        await surface.ScrollIntoViewIfNeededAsync();
        var box = (await surface.BoundingBoxAsync())!;
        var (x, y) = (box.X + 40, box.Y + 40);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await SplitterDragTests.FingersAsync(touch, "touchStart", (1, x, y));
        await SplitterDragTests.FingersAsync(touch, "touchMove", (1, x + 20, y + 10));
        await SplitterDragTests.FingersAsync(touch, "touchStart", (1, x + 20, y + 10), (2, x + 150, y));
        await SplitterDragTests.FingersAsync(touch, "touchMove", (1, x + 20, y + 10), (2, x + 170, y + 20));
        await SplitterDragTests.FingersAsync(touch, "touchMove", (1, x + 40, y + 20));
        await SplitterDragTests.FingersAsync(touch, "touchMove", (1, x + 50, y + 30));
        await SplitterDragTests.FingersAsync(touch, "touchEnd");

        await Expect(page.GetByText("1 strokes")).ToBeVisibleAsync();
        await Expect(surface.Locator("[data-part=draft] path")).ToHaveCountAsync(0);
        var stroke = (await surface.Locator("svg:not([data-part=draft]) path").BoundingBoxAsync())!;
        Assert.InRange(stroke.Width, 45, 60);
    }

    [Fact]
    public async Task SignaturePad_ShouldDrawThePensStroke_WhenAPalmTouchedItFirst()
    {
        var page = await OpenAsync("chromium", "/signature-pad", Touch);
        var surface = page.Locator("[data-part=surface]");
        await Expect(surface).ToHaveAttributeAsync("data-ready", "");
        await surface.ScrollIntoViewIfNeededAsync();
        var box = (await surface.BoundingBoxAsync())!;
        var (x, y) = (box.X + 40, box.Y + 40);
        var input = await page.Context.NewCDPSessionAsync(page);

        await SplitterDragTests.FingersAsync(input, "touchStart", (1, x + 150, y + 40));
        await PenAsync("mousePressed", x, y);
        await PenAsync("mouseMoved", x + 25, y + 10);
        await PenAsync("mouseMoved", x + 50, y + 30);
        await PenAsync("mouseReleased", x + 50, y + 30);
        await SplitterDragTests.FingersAsync(input, "touchEnd");

        await Expect(page.GetByText("1 strokes")).ToBeVisibleAsync();
        await Expect(surface.Locator("[data-part=draft] path")).ToHaveCountAsync(0);
        var stroke = (await surface.Locator("svg:not([data-part=draft]) path").BoundingBoxAsync())!;
        Assert.InRange(stroke.Width, 45, 60);

        Task PenAsync(string type, float penX, float penY) => input.SendAsync("Input.dispatchMouseEvent",
            new Dictionary<string, object>
            {
                ["type"] = type, ["x"] = penX, ["y"] = penY, ["button"] = "left", ["clickCount"] = 1,
                ["buttons"] = type == "mouseReleased" ? 0 : 1, ["pointerType"] = "pen",
            });
    }

    [Fact]
    public async Task Lightbox_ShouldGoOnPanning_WhenAFingerTapsTheZoomedImageDuringAMouseDrag()
    {
        var page = await OpenAsync("chromium", "/examples/lightbox", Touch);
        await page.GetByRole(AriaRole.Button, new() { Name = "Eagle Ridge above the lake at noon", Exact = true })
            .TapAsync();
        await page.Tb().Lightbox().ZoomInAsync();
        await page.Tb().Lightbox().ZoomInAsync();
        var stage = page.Locator("[data-part=stage]");
        var box = (await stage.BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
        var start = await stage.EvaluateAsync<double>("stage => stage.scrollLeft");
        var touch = await page.Context.NewCDPSessionAsync(page);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x - 40, y);
        await SplitterDragTests.FingersAsync(touch, "touchStart", (1, x + 30, y + 30));
        await SplitterDragTests.FingersAsync(touch, "touchEnd");
        await page.Mouse.MoveAsync(x - 100, y);
        await page.Mouse.UpAsync();

        Assert.InRange(await stage.EvaluateAsync<double>("stage => stage.scrollLeft") - start, 99, 101);
    }

    [Fact]
    public async Task DockSeparator_ShouldFollowAFinger_WhenAnotherOneAlreadyRestsElsewhere()
    {
        var page = await OpenDockAsync("chromium", options: Touch);
        var separator = Separator(page, "Resize Trails");
        var box = (await separator.BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await SplitterDragTests.FingersAsync(touch, "touchStart", (1, 2, 2));
        await SplitterDragTests.FingersAsync(touch, "touchStart", (1, 2, 2), (2, x, y));
        await SplitterDragTests.FingersAsync(touch, "touchMove", (1, 2, 2), (2, x + 20, y));
        await SplitterDragTests.FingersAsync(touch, "touchMove", (1, 2, 2), (2, x + 40, y));
        await DrawnAsync(page);

        Assert.Equal(box.X + 40, (await separator.BoundingBoxAsync())!.X, 1.5);
        await SplitterDragTests.FingersAsync(touch, "touchEnd");
    }

    // A finger or the mouse drags to the right. Another finger lands on the same handle, goes the other way and lifts,
    // and the first goes on. `across` is how far along the handle's width the drag starts, from 0 to 1.
    private static async Task AssertFollowsWhatStartedAsync(IPage page, bool withTheMouse, ILocator handle,
        Func<Task<float>> placeAsync, float across = 0.5f)
    {
        await handle.ScrollIntoViewIfNeededAsync();
        var box = (await handle.BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width * across, box.Y + box.Height / 2);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await page.Mouse.MoveAsync(x, y);
        await (withTheMouse ? page.Mouse.DownAsync() : SplitterDragTests.FingersAsync(touch, "touchStart", (1, x, y)));
        var before = await placeAsync();
        await DragToAsync(x + 20);
        await DragToAsync(x + 40);
        await DrawnAsync(page);
        var dragged = await placeAsync();
        Assert.True(dragged > before + 20, $"The drag took it from {before} to {dragged}.");

        await OtherAsync("touchStart", x + 40);
        await OtherAsync("touchMove", x + 10);
        await OtherAsync("touchMove", x - 10);
        await DrawnAsync(page);
        Assert.Equal(dragged, await placeAsync(), 0.5);

        // A finger that is no longer listed lifts, as the other one does here.
        await (withTheMouse ? SplitterDragTests.FingersAsync(touch, "touchEnd") : DragToAsync(x + 45));
        await DragToAsync(x + 50);
        await DragToAsync(x + 60);
        await DrawnAsync(page);
        Assert.Equal(dragged + 20, await placeAsync(), 1.5);
        await (withTheMouse ? page.Mouse.UpAsync() : SplitterDragTests.FingersAsync(touch, "touchEnd"));

        Task DragToAsync(float to) => withTheMouse ? page.Mouse.MoveAsync(to, y)
            : SplitterDragTests.FingersAsync(touch, "touchMove", (1, to, y));
        Task OtherAsync(string type, float at) => withTheMouse ? SplitterDragTests.FingersAsync(touch, type, (2, at, y))
            : SplitterDragTests.FingersAsync(touch, type, (1, x + 40, y), (2, at, y));
    }

    private static Task DrawnAsync(IPage page) => page.EvaluateAsync(
        "() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
}
