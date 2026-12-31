using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class VerticalSliderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    internal static ILocator Thumb(IPage page, string name) =>
        page.GetByRole(AriaRole.Slider, new() { Name = name, Exact = true });

    [Theory, MemberData(nameof(SliderTests.BrowsersAndDirections), MemberType = typeof(SliderTests))]
    public async Task Sliders_ShouldRaiseTheValueWithUpAndRight_WhenVerticalInEitherTextDirection(string browser,
        bool rightToLeft)
    {
        var page = await OpenAsync(browser, "/vertical-slider");
        string[] names = rightToLeft ? ["Flipped volume", "Flipped band Minimum"] : ["Volume", "Band Minimum"];

        foreach (var thumb in names.Select(name => Thumb(page, name)))
        {
            var start = int.Parse(await thumb.InputValueAsync(), CultureInfo.InvariantCulture);
            await thumb.FocusAsync();
            // The value text comes from the server, so it shows the slider's value changed, not only the input's.
            foreach (var (key, change) in
                new[] { ("ArrowUp", 10), ("ArrowRight", 20), ("ArrowDown", 10), ("ArrowLeft", 0) })
            {
                await page.Keyboard.PressAsync(key);
                await Expect(thumb).ToHaveAttributeAsync("aria-valuetext", $"{start + change}");
            }

            await page.Keyboard.PressAsync("PageUp");
            await Expect(thumb).Not.ToHaveAttributeAsync("aria-valuetext", $"{start}");
            Assert.True(int.Parse(await thumb.InputValueAsync(), CultureInfo.InvariantCulture) > start);
            await page.Keyboard.PressAsync("PageDown");
            await Expect(thumb).ToHaveAttributeAsync("aria-valuetext", $"{start}");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldFillUpFromTheBottomInSystemColors_WhenVerticalWithColorsForced(string browser)
    {
        var page = await OpenAsync(browser, "/vertical-slider", new() { ForcedColors = ForcedColors.Active });

        // Forced colors turn an author background into the page's own, so the parts are compared with system colors.
        var colors = await page.EvaluateAsync<string[]>("""
            () => {
                const probe = color => {
                    const element = document.body.appendChild(document.createElement('div'));
                    element.style.cssText = `forced-color-adjust: none; background: ${color}`;
                    return getComputedStyle(element).backgroundColor;
                };
                const slider = document.querySelector('.tb-slider--vertical');
                return [probe('CanvasText'), probe('Highlight'),
                    getComputedStyle(slider.querySelector('[data-part=track]')).backgroundColor,
                    getComputedStyle(slider.querySelector('[data-part=fill]')).backgroundColor];
            }
            """);

        Assert.Equal(colors[..2], colors[2..]);
        // Both sliders sit at 50, so the fill reaches from the bottom to the thumb's center, halfway along the track
        // less the 18px thumb.
        foreach (var name in new[] { "Volume", "Flipped volume" })
        {
            var slider = page.Locator(".tb-slider").Filter(new() { Has = Thumb(page, name) });
            var track = (await slider.Locator("[data-part=track]").BoundingBoxAsync())!;
            var fill = (await slider.Locator("[data-part=fill]").BoundingBoxAsync())!;
            Assert.Equal(track.Y + track.Height, fill.Y + fill.Height, tolerance: 1);
            Assert.Equal(9 + (track.Height - 18) / 2, fill.Height, tolerance: 1);
            Assert.Equal(track.Width, fill.Width, tolerance: 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldKeepItsMarkLabelsAndValueInside_WhenVerticalAndAsWideAsItsContent(string browser)
    {
        var page = await OpenAsync(browser, "/vertical-slider");
        var slider = page.Locator(".tb-slider").Filter(new() { Has = Thumb(page, "Level") });
        await Expect(slider.Locator("[data-part=value]")).ToHaveTextAsync("70 dB");

        var area = (await slider.BoundingBoxAsync())!;
        var parts = await slider.Locator("[data-part=mark], [data-part=value]").AllAsync();

        Assert.Equal(3, parts.Count);
        foreach (var part in parts)
        {
            var box = (await part.BoundingBoxAsync())!;
            Assert.True(box.X >= area.X - 1 && box.X + box.Width <= area.X + area.Width + 1,
                $"{await part.TextContentAsync()} runs from {box.X} to {box.X + box.Width}, outside {area.X} to "
                + $"{area.X + area.Width}.");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldCenterEachMarkLabelOnItsValue_WhenVertical(string browser)
    {
        var page = await OpenAsync(browser, "/vertical-slider");

        foreach (var (name, value, label) in new[] { ("Level", 0, "Silent"), ("Level", 100, "Loudest"),
                     ("Murmur", 0, "Silent"), ("Murmur", 100, "Loudest") })
        {
            var slider = page.Locator(".tb-slider").Filter(new() { Has = Thumb(page, name) });
            var control = (await slider.Locator(".tb-slider__control").BoundingBoxAsync())!;
            await page.Tb().Slider(name).SetAsync(value);
            await Expect(slider.Locator("[data-part=value]")).ToHaveTextAsync($"{value} dB");

            // The shown value is centered on the thumb.
            var bubble = (await slider.Locator("[data-part=value]").BoundingBoxAsync())!;
            var markLabel = slider.Locator("[data-part=mark]").GetByText(label);
            var mark = (await markLabel.BoundingBoxAsync())!;
            var tick = await markLabel.EvaluateAsync<double>(
                "mark => parseFloat(getComputedStyle(mark, '::before').bottom)");
            var middle = bubble.Y + bubble.Height / 2;
            Assert.InRange(mark.Y + mark.Height / 2, middle - 1, middle + 1);
            Assert.InRange(tick, mark.Height / 2 - 1, mark.Height / 2 + 1);
            Assert.InRange(mark.Y, control.Y - 1, control.Y + control.Height - mark.Height + 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldMoveTheSliders_WhenTheyAreVertical(string browser)
    {
        var page = await OpenAsync(browser, "/vertical-slider");

        await page.Tb().Slider("Volume").SetAsync(30);
        await page.Tb().RangeSlider("Band").SetAsync(40, 90);

        Assert.Equal(30, await page.Tb().Slider("Volume").ValueAsync());
        Assert.Equal((40m, 90m), await page.Tb().RangeSlider("Band").RangeAsync());
        await Expect(page.Locator("output")).ToHaveTextAsync("1");
    }
}

// Dragging a thumb captures the pointer, which Firefox can leak into parallel pages, so it runs with the other drags.
[Collection(nameof(PointerDrags))]
public class VerticalSliderDragTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The point for a value from 0 to 100 on a vertical thumb's input, centered across it and allowing for the 18px
    // thumbs.
    private static async Task<(float X, float Y)> PointAsync(ILocator thumb, float value)
    {
        var box = (await thumb.BoundingBoxAsync())!;
        return (box.X + box.Width / 2, box.Y + box.Height - 9 - (box.Height - 18) * value / 100);
    }

    private static async Task DragAsync(IPage page, float x, float from, float to)
    {
        await page.Mouse.MoveAsync(x, from);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, to, new() { Steps = 5 });
        await page.Mouse.UpAsync();
    }

    [Theory, MemberData(nameof(SliderTests.BrowsersAndDirections), MemberType = typeof(SliderTests))]
    public async Task Slider_ShouldFollowTheThumbUpAndCommit_WhenItsVerticalThumbIsDragged(string browser,
        bool rightToLeft)
    {
        var page = await OpenAsync(browser, "/vertical-slider");
        var thumb = VerticalSliderTests.Thumb(page, rightToLeft ? "Flipped volume" : "Volume");
        await Expect(thumb).ToHaveAttributeAsync("data-ready", "");
        var (x, from) = await PointAsync(thumb, 50);
        var (_, to) = await PointAsync(thumb, 80);

        await DragAsync(page, x, from, to);

        await Expect(thumb).ToHaveAttributeAsync("aria-valuetext", "80");
        await Expect(page.Locator("output")).ToHaveTextAsync("1");
    }

    [Theory, MemberData(nameof(SliderTests.BrowsersAndDirections), MemberType = typeof(SliderTests))]
    public async Task RangeSlider_ShouldMoveTheNearerThumbAndStopItAtTheOther_WhenAVerticalTrackIsPressedAndDragged(
        string browser, bool rightToLeft)
    {
        var page = await OpenAsync(browser, "/vertical-slider");
        var band = rightToLeft ? "Flipped band" : "Band";
        var start = VerticalSliderTests.Thumb(page, $"{band} Minimum");
        var end = VerticalSliderTests.Thumb(page, $"{band} Maximum");
        await Expect(start).ToHaveAttributeAsync("data-ready", "");
        var (x, from) = await PointAsync(start, 30);
        var (_, past) = await PointAsync(start, 95);

        await page.Mouse.MoveAsync(x, from);
        await page.Mouse.DownAsync();
        await Expect(start).ToHaveValueAsync("30");
        await page.Mouse.MoveAsync(x, past, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(start).ToHaveAttributeAsync("aria-valuetext", "80");
        await Expect(end).ToHaveAttributeAsync("aria-valuetext", "80");
    }

    [Fact]
    public async Task Slider_ShouldFollowAFingerWithoutScrollingThePage_WhenItsVerticalThumbIsDragged()
    {
        var page = await OpenTallAsync();
        var thumb = VerticalSliderTests.Thumb(page, "Volume");
        await Expect(thumb).ToHaveAttributeAsync("data-ready", "");
        var (x, y) = await PointAsync(thumb, 50);
        var (_, to) = await PointAsync(thumb, 20);

        await DialogMoveAndResizeTests.SwipeAsync(page, (x, y), (x, to));

        await Expect(thumb).ToHaveAttributeAsync("aria-valuetext", "20");
        Assert.Equal(0, await page.EvaluateAsync<double>("() => scrollY"));
    }

    [Fact]
    public async Task RangeSlider_ShouldStayPutAndLetThePageScroll_WhenAFingerSlidesSidewaysFromAVerticalTrack()
    {
        var page = await OpenTallAsync();
        var start = VerticalSliderTests.Thumb(page, "Band Minimum");
        await Expect(start).ToHaveAttributeAsync("data-ready", "");
        var (x, y) = await PointAsync(start, 50);

        await DialogMoveAndResizeTests.SwipeAsync(page, (x, y), (x - 60, y));

        await page.WaitForFunctionAsync("() => scrollX > 0");
        await Expect(start).ToHaveAttributeAsync("aria-valuetext", "20");
        await Expect(VerticalSliderTests.Thumb(page, "Band Maximum")).ToHaveAttributeAsync("aria-valuetext", "80");
    }

    // The page can scroll both ways.
    private async Task<IPage> OpenTallAsync()
    {
        var page = await OpenAsync("chromium", "/vertical-slider", new() { HasTouch = true });
        await page.EvaluateAsync("""
            () => {
                document.body.style.inlineSize = '3000px';
                document.body.style.blockSize = '3000px';
            }
            """);
        return page;
    }

    [Fact]
    public async Task RangeSlider_ShouldFollowAFinger_WhenItSlidesUpAVerticalTrack()
    {
        var page = await OpenAsync("chromium", "/vertical-slider", new() { HasTouch = true });
        var start = VerticalSliderTests.Thumb(page, "Band Minimum");
        await Expect(start).ToHaveAttributeAsync("data-ready", "");
        // Far enough from both thumbs that the browser doesn't take the touch as meant for one.
        var (x, y) = await PointAsync(start, 40);
        var (_, to) = await PointAsync(start, 70);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", x, (y + to) / 2);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", x, to);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(start).ToHaveAttributeAsync("aria-valuetext", "70");
        await Expect(start).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldStopAThumbAtTheOther_WhenItsVerticalThumbIsDraggedPastIt(string browser)
    {
        var page = await OpenAsync(browser, "/vertical-slider");
        var start = VerticalSliderTests.Thumb(page, "Band Minimum");
        var end = VerticalSliderTests.Thumb(page, "Band Maximum");
        await Expect(end).ToHaveAttributeAsync("data-ready", "");
        var (x, from) = await PointAsync(end, 80);
        var (_, past) = await PointAsync(end, 5);

        await DragAsync(page, x, from, past);

        await Expect(end).ToHaveAttributeAsync("aria-valuetext", "20");
        await Expect(start).ToHaveAttributeAsync("aria-valuetext", "20");
    }
}
