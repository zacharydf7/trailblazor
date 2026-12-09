using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SliderTests(BrowserFixture fixture) : SliderKeysTests(fixture)
{
    public static TheoryData<string, bool> BrowsersAndDirections => new(
        from browser in AllBrowsers.Names
        from rightToLeft in new[] { false, true }
        select (browser, rightToLeft));

    // The end marks' labels once hung half past the slider and widened a phone's page.
    [Theory, MemberData(nameof(BrowsersAndDirections))]
    public async Task Marks_ShouldKeepTheirLabelsInTheSliderAndTicksOnTheirValues_WhenThePageIsNarrow(string browser,
        bool rightToLeft)
    {
        var page = await OpenAsync(browser, rightToLeft ? "/examples/slider?dir=rtl" : "/examples/slider",
            new() { ViewportSize = new() { Width = 320, Height = 640 } });
        var marks = page.Locator(".tb-slider")
            .Filter(new() { Has = page.GetByRole(AriaRole.Slider, new() { Name = "Steepest grade" }) })
            .Locator(".tb-slider__marks");

        // Each label's left and right edges, and its tick's middle: the label's left edge plus the tick's offset.
        var placed = await marks.EvaluateAsync<double[][]>("""
            marks => [...marks.querySelectorAll('[data-part=mark]')].map(mark => {
                const box = mark.getBoundingClientRect();
                return [box.left, box.right, box.left + parseFloat(getComputedStyle(mark, '::before').left) + 0.5];
            })
            """);
        var area = (await marks.BoundingBoxAsync())!;
        var (start, end) = rightToLeft ? (area.X + area.Width - 9, area.X + 9) : (area.X + 9, area.X + area.Width - 9);

        Assert.All(placed, label => Assert.True(label[0] >= area.X - 1 && label[1] <= area.X + area.Width + 1));
        Assert.Equal(start, placed[0][2], tolerance: 1.5);
        Assert.Equal(start + (end - start) / 3, placed[1][2], tolerance: 1.5);
        Assert.Equal(end, placed[^1][2], tolerance: 1.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldMoveItsThumbAndFillToThePointer_WhenTheTrackIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var grade = Slider(page, "Steepest grade");
        var box = (await grade.BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + box.Width - 2, box.Y + box.Height / 2);

        // The fill moves in the render that sets aria-valuetext.
        await Expect(grade).ToHaveAttributeAsync("aria-valuetext", "30");
        var fill = page.Locator(".tb-slider").Filter(new() { Has = grade }).Locator("[data-part=fill]");
        var track = page.Locator(".tb-slider").Filter(new() { Has = grade }).Locator("[data-part=track]");
        Assert.True((await fill.BoundingBoxAsync())!.Width > (await track.BoundingBoxAsync())!.Width * 0.9);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldBeSetByFill_WhenATestFillsIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");

        await Slider(page, "Map brightness").FillAsync("80");

        await Expect(page.Locator(".tb-slider [data-part=value]").First).ToHaveTextAsync("80%");
        await Expect(page.GetByText("Saved at")).ToHaveTextAsync("Saved at 80%");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldPostItsValues_WhenUsedInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-slider");

        await Slider(page, "Brightness").FillAsync("70");
        await Slider(page, "Elevation Maximum").FillAsync("3000");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("70 | 800-3000 | 25,75");
        await Expect(Slider(page, "Elevation Maximum")).ToHaveValueAsync("3000");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldDrawItsTrackAndFill_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider", new() { ForcedColors = ForcedColors.Active });

        // Forced colors turn an author background into the page's own, so the parts are compared with system colors.
        var colors = await page.EvaluateAsync<string[]>("""
            () => {
                const probe = color => {
                    const element = document.body.appendChild(document.createElement('div'));
                    element.style.cssText = `forced-color-adjust: none; background: ${color}`;
                    return getComputedStyle(element).backgroundColor;
                };
                const slider = document.querySelector('.tb-slider');
                return [probe('CanvasText'), probe('Highlight'),
                    getComputedStyle(slider.querySelector('[data-part=track]')).backgroundColor,
                    getComputedStyle(slider.querySelector('[data-part=fill]')).backgroundColor];
            }
            """);

        Assert.Equal(colors[..2], colors[2..]);
    }

    // getComputedStyle can't read the thumb's ring, so the test compares screenshots: focus must change how it looks.
    [Fact]
    public async Task Slider_ShouldRingItsThumb_WhenFocusedWithColorsForced()
    {
        var page = await OpenAsync("chromium", "/examples/slider", new() { ForcedColors = ForcedColors.Active });
        var slider = page.Locator(".tb-slider").First;
        var input = slider.Locator("[data-part=input]");
        var unfocused = await slider.ScreenshotAsync();

        await input.FocusAsync();

        Assert.True(await input.EvaluateAsync<bool>("input => input.matches(':focus-visible')"));
        Assert.NotEqual(unfocused, await slider.ScreenshotAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldFillFromTheRightAndCenterItsValue_WhenTheTextIsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var slider = page.Locator(".tb-slider").Filter(new() { Has = Slider(page, "Trail length") });

        var track = (await slider.Locator("[data-part=track]").BoundingBoxAsync())!;
        var fill = (await slider.Locator("[data-part=fill]").BoundingBoxAsync())!;
        var bubble = (await slider.Locator("[data-part=value]").BoundingBoxAsync())!;
        var thumb = track.X + track.Width - 9 - (track.Width - 18) * 0.3;

        Assert.Equal(track.X + track.Width, fill.X + fill.Width, tolerance: 1);
        Assert.Equal(thumb, bubble.X + bubble.Width / 2, tolerance: 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldWrapItsLabel_WhenTheLabelIsLongerThanTheSliderIsWide(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");

        var longLabel = await page.GetByText("How far from the trailhead").BoundingBoxAsync();
        var shortLabel = await page.GetByText("Steepest grade").BoundingBoxAsync();

        Assert.True(longLabel!.Height > shortLabel!.Height * 1.5, $"The label is {longLabel.Height}px tall.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldMoveTheSliderAndWaitForTheField_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var brightness = page.Tb().Slider("Map brightness");

        await brightness.SetAsync(35);

        Assert.Equal(35, await brightness.ValueAsync());
        await Expect(brightness.Input).ToHaveAttributeAsync("aria-valuetext", "35%");
        await Expect(page.GetByText("Saved at")).ToHaveTextAsync("Saved at 35%");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldLandOnTheNearestStep_WhenTheValueIsBetweenSteps(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var grade = page.Tb().Slider("Steepest grade");

        await grade.SetAsync(12);

        Assert.Equal(10, await grade.ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldMoveBothThumbs_WhenTheNewStartIsPastTheOldEnd(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var elevation = page.Tb().RangeSlider("Elevation");

        await elevation.SetAsync(3000, 3600);
        Assert.Equal((3000m, 3600m), await elevation.RangeAsync());
        await elevation.SetAsync(200, 900);

        Assert.Equal((200m, 900m), await elevation.RangeAsync());
        await Expect(page.GetByText("Between")).ToHaveTextAsync("Between 200 and 900 m");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldMoveTheEndFirst_WhenTheStartSnapsPastAnEndBetweenSteps(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var uneven = page.Tb().RangeSlider("Uneven");

        // From 20 to 46 in steps of 10, a start of 45 lands on 50, past the end.
        await uneven.SetAsync(45, 60);

        Assert.Equal((50m, 60m), await uneven.RangeAsync());
    }

    [Theory]
    [MemberData(nameof(TurnedOffSliders))]
    public async Task SetAsync_ShouldFail_WhenTheSliderIsDisabledOrReadOnly(string browser, string label)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var slider = page.Tb().Slider(label);
        var before = await slider.ValueAsync();

        await Assert.ThrowsAsync<PlaywrightException>(() => slider.SetAsync(4));

        Assert.Equal(before, await slider.ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldWriteTheValueWithoutTrailingZeros_WhenGivenThem(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var brightness = page.Tb().Slider("Map brightness");

        await brightness.SetAsync(35.00m);

        Assert.Equal(35, await brightness.ValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetAsync_ShouldMoveTheInputsAndReadThemBack_WhenTheSlidersAreStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-slider");

        await page.Tb().Slider("Brightness").SetAsync(70);
        await page.Tb().RangeSlider("Elevation").SetAsync(1000, 3000);

        Assert.Equal(70, await page.Tb().Slider("Brightness").ValueAsync());
        Assert.Equal((1000m, 3000m), await page.Tb().RangeSlider("Elevation").RangeAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();
        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("70 | 1000-3000 | 25,75");
    }

    public static TheoryData<string, string> TurnedOffSliders => new(AllBrowsers.Names
        .SelectMany(browser => new[] { (browser, "Campfire level"), (browser, "Trail difficulty") }));
}

// Dragging a thumb captures the pointer, which Firefox can leak into parallel pages, so it runs with the other drags.
[Collection(nameof(PointerDrags))]
public class SliderDragTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Sends sixty input events a frame apart, then a change, timing them in the page. Reports are at least 50 ms
    // apart (see throttled-input.js), so the script returns the most reports that time allows.
    private const string MoveEveryFrame = """
        async input => {
            const started = performance.now();
            for (let step = 1; step <= 60; step++) {
                await new Promise(resolve => requestAnimationFrame(resolve));
                input.value = String(step * 5);
                input.dispatchEvent(new Event('input', { bubbles: true }));
            }

            const allowed = Math.floor((performance.now() - started) / 50) + 2;
            input.dispatchEvent(new Event('change', { bubbles: true }));
            return allowed;
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Slider_ShouldReportAFewTimesASecondAndCommitTheLastValue_WhenItMovesEveryFrame(string browser)
    {
        var page = await OpenAsync(browser, "/slider-drag");
        var volume = page.GetByRole(AriaRole.Slider, new() { Name = "Volume" });
        await Expect(volume).ToHaveAttributeAsync("data-ready", "");

        var allowed = await volume.EvaluateAsync<int>(MoveEveryFrame);

        await Expect(page.GetByTestId("committed")).ToHaveTextAsync("300");
        Assert.InRange(int.Parse(await page.GetByTestId("changes").TextContentAsync() ?? "0"), 4, allowed);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldCommitBothThumbsLastValues_WhenOneIsLetGoWhileTheOtherWaits(string browser)
    {
        var page = await OpenAsync(browser, "/slider-drag");
        var minimum = page.GetByRole(AriaRole.Slider, new() { Name = "Price Minimum", Exact = true });
        await Expect(minimum).ToHaveAttributeAsync("data-ready", "");

        // Both thumbs' inputs are still waiting their turn when the start thumb is let go.
        await minimum.EvaluateAsync("""
            start => {
                const end = start.closest('.tb-slider').querySelector('[data-part=end-thumb]');
                start.value = '100';
                start.dispatchEvent(new Event('input', { bubbles: true }));
                end.value = '900';
                end.dispatchEvent(new Event('input', { bubbles: true }));
                start.dispatchEvent(new Event('change', { bubbles: true }));
            }
            """);

        await Expect(page.GetByTestId("committed-price")).ToHaveTextAsync("100-900");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColorPickerSlider_ShouldReportAFewTimesASecond_WhenItMovesEveryFrame(string browser)
    {
        var page = await OpenAsync(browser, "/color-picker");
        var trigger = ColorPickerTests.Field(page, "Accent")
            .GetByRole(AriaRole.Button, new() { Name = "Choose a color" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        var hue = ColorPickerTests.Picker(page).GetByRole(AriaRole.Slider, new() { Name = "Hue" });
        var changes = page.GetByTestId("changes");
        var before = int.Parse(await changes.TextContentAsync() ?? "0");

        var allowed = await hue.EvaluateAsync<int>(MoveEveryFrame);

        await Expect(hue).ToHaveAttributeAsync("aria-valuetext", "300°");
        Assert.InRange(int.Parse(await changes.TextContentAsync() ?? "0") - before, 4, allowed);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldLetEachThumbBeDragged_WhenTheyShareATrack(string browser)
    {
        var page = await OpenAsync(browser, "/examples/slider");
        var minimum = page.GetByRole(AriaRole.Slider, new() { Name = "Elevation Minimum", Exact = true });
        var box = (await minimum.BoundingBoxAsync())!;

        // The start thumb sits at 800 of 4000; dragging it to the track's start takes it to 0.
        var thumb = box.X + 9 + (box.Width - 18) * 0.2f;
        await page.Mouse.MoveAsync(thumb, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X, box.Y + box.Height / 2, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(minimum).ToHaveValueAsync("0");
        await Expect(page.GetByRole(AriaRole.Slider, new() { Name = "Elevation Maximum", Exact = true }))
            .ToHaveValueAsync("2400");
    }

    private static ILocator Thumb(IPage page, string slider, string thumb) =>
        page.GetByRole(AriaRole.Slider, new() { Name = $"{slider} {thumb}", Exact = true });

    // Where a value of 0 to max sits on the track, allowing for the fixture's 18px thumbs, at the track's mid-height,
    // once the slider is scrolled into view.
    private static async Task<(float X, float Y)> PointAsync(IPage page, string slider, float value, int max = 100)
    {
        await Thumb(page, slider, "Minimum").ScrollIntoViewIfNeededAsync();
        var box = (await Thumb(page, slider, "Minimum").BoundingBoxAsync())!;
        return (box.X + 9 + (box.Width - 18) * value / max, box.Y + box.Height / 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldMoveTheNearerThumbToThePointer_WhenTheTrackIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (low, y) = await PointAsync(page, "Parted", 30);
        var (high, _) = await PointAsync(page, "Parted", 70);

        await page.Mouse.ClickAsync(low, y);
        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("30");
        await Expect(Thumb(page, "Parted", "Minimum")).ToBeFocusedAsync();
        await page.Mouse.ClickAsync(high, y);

        await Expect(Thumb(page, "Parted", "Maximum")).ToHaveValueAsync("70");
        await Expect(Thumb(page, "Parted", "Maximum")).ToBeFocusedAsync();
        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("30");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldHoldBackTheRingUntilAKey_WhenTheTrackIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (x, y) = await PointAsync(page, "Parted", 30);
        var thumb = Thumb(page, "Parted", "Minimum");

        await page.Mouse.ClickAsync(x, y);
        await Expect(thumb).ToBeFocusedAsync();
        var withoutRing = await thumb.ScreenshotAsync();

        // Shift moves nothing, so the two pictures differ only by the ring.
        await page.Keyboard.PressAsync("Shift");
        await Expect(thumb).Not.ToHaveAttributeAsync("data-pointer-focus", "");

        Assert.True(await thumb.EvaluateAsync<bool>("thumb => thumb.matches(':focus-visible')"));
        Assert.NotEqual(withoutRing, await thumb.ScreenshotAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldStopHoldingBackTheRing_WhenFocusLeavesTheThumb(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (x, y) = await PointAsync(page, "Parted", 30);
        var thumb = Thumb(page, "Parted", "Minimum");
        await page.Mouse.ClickAsync(x, y);
        await Expect(thumb).ToHaveAttributeAsync("data-pointer-focus", "");

        await page.Mouse.ClickAsync(1, 1);

        await Expect(thumb).Not.ToBeFocusedAsync();
        await Expect(thumb).Not.ToHaveAttributeAsync("data-pointer-focus", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldMoveTheNearerThumb_WhenTheTrackIsClickedInRightToLeftText(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var box = (await Thumb(page, "Flipped", "Minimum").BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + box.Width - 9 - (box.Width - 18) * 0.3f, box.Y + box.Height / 2);

        await Expect(Thumb(page, "Flipped", "Minimum")).ToHaveValueAsync("30");
        await Expect(Thumb(page, "Flipped", "Maximum")).ToHaveValueAsync("80");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldFollowThePointer_WhenATrackPressIsHeldAndDragged(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (from, y) = await PointAsync(page, "Parted", 30);
        var (past, _) = await PointAsync(page, "Parted", 95);

        await page.Mouse.MoveAsync(from, y);
        await page.Mouse.DownAsync();
        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("30");
        await page.Mouse.MoveAsync(past, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        // It stops at the other thumb.
        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("80");
        await Expect(Thumb(page, "Parted", "Maximum")).ToHaveValueAsync("80");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldPartItsThumbsTheWayThePointerGoes_WhenTheyShareAValue(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");

        foreach (var (slider, shared, to, minimum, maximum) in new[]
        {
            ("Middle", 50, 20, "20", "50"), ("Rising", 50, 80, "50", "80"), ("Top", 100, 70, "70", "100"),
            ("Bottom", 0, 30, "0", "30"),
        })
        {
            var (from, y) = await PointAsync(page, slider, shared);
            var (target, _) = await PointAsync(page, slider, to);

            await page.Mouse.MoveAsync(from, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(target, y, new() { Steps = 5 });
            await page.Mouse.UpAsync();

            await Expect(Thumb(page, slider, "Minimum")).ToHaveValueAsync(minimum);
            await Expect(Thumb(page, slider, "Maximum")).ToHaveValueAsync(maximum);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldChangeNothing_WhenAPressOnSharedThumbsDoesntMove(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (x, y) = await PointAsync(page, "Middle", 50);

        await page.Mouse.ClickAsync(x + 3, y);

        await Expect(Thumb(page, "Middle", "Maximum")).ToBeFocusedAsync();
        await Expect(Thumb(page, "Middle", "Minimum")).ToHaveValueAsync("50");
        await Expect(Thumb(page, "Middle", "Maximum")).ToHaveValueAsync("50");
        await Expect(page.Locator("output")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldCommitOnce_WhenSharedThumbsAreDraggedApart(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (from, y) = await PointAsync(page, "Middle", 50);
        var (target, _) = await PointAsync(page, "Middle", 20);

        await page.Mouse.MoveAsync(from, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(target, y, new() { Steps = 5 });
        await Expect(Thumb(page, "Middle", "Minimum")).ToHaveValueAsync("20");
        await Expect(page.Locator("output")).ToHaveTextAsync("0");
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldChangeNothing_WhenItsTrackIsPressedWhileReadOnlyOrDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (lockedX, lockedY) = await PointAsync(page, "Locked", 40);
        var (offX, offY) = await PointAsync(page, "Off", 40);
        var (fencedX, fencedY) = await PointAsync(page, "Fenced", 40);

        await page.Mouse.ClickAsync(lockedX, lockedY);
        await page.Mouse.ClickAsync(offX, offY);
        await page.Mouse.ClickAsync(fencedX, fencedY);

        await Expect(Thumb(page, "Locked", "Minimum")).ToHaveValueAsync("20");
        await Expect(Thumb(page, "Off", "Minimum")).ToHaveValueAsync("20");
        await Expect(Thumb(page, "Fenced", "Minimum")).ToHaveValueAsync("20");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldMoveTheThumbOnThatSide_WhenTheTrackIsClickedAwayFromSharedThumbs(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");

        foreach (var (slider, to, thumb, other, value, stays) in new[]
        {
            ("Middle", 80, "Maximum", "Minimum", "80", "50"), ("Rising", 20, "Minimum", "Maximum", "20", "50"),
            ("Top", 60, "Minimum", "Maximum", "60", "100"), ("Bottom", 30, "Maximum", "Minimum", "30", "0"),
        })
        {
            var (x, y) = await PointAsync(page, slider, to);

            await page.Mouse.ClickAsync(x, y);

            await Expect(Thumb(page, slider, thumb)).ToHaveValueAsync(value);
            await Expect(Thumb(page, slider, thumb)).ToBeFocusedAsync();
            await Expect(Thumb(page, slider, other)).ToHaveValueAsync(stays);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldLetADragChangeDirection_WhileItsThumbsShareAValue(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (middle, y) = await PointAsync(page, "Middle", 50);
        var (below, _) = await PointAsync(page, "Middle", 30);
        var (above, _) = await PointAsync(page, "Middle", 80);

        await page.Mouse.MoveAsync(middle, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(below, y, new() { Steps = 3 });
        await Expect(Thumb(page, "Middle", "Minimum")).ToHaveValueAsync("30");
        await Expect(Thumb(page, "Middle", "Minimum")).ToBeFocusedAsync();
        await page.Mouse.MoveAsync(above, y, new() { Steps = 6 });
        await page.Mouse.UpAsync();

        await Expect(Thumb(page, "Middle", "Maximum")).ToBeFocusedAsync();
        await Expect(Thumb(page, "Middle", "Minimum")).ToHaveValueAsync("50");
        await Expect(Thumb(page, "Middle", "Maximum")).ToHaveValueAsync("80");

        // At the bottom, a wobble off the low end can't lock in the start thumb, which has nowhere to go.
        var (bottom, bottomY) = await PointAsync(page, "Bottom", 0);
        var (up, _) = await PointAsync(page, "Bottom", 40);
        await page.Mouse.MoveAsync(bottom, bottomY);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(bottom - 8, bottomY);
        await page.Mouse.MoveAsync(up, bottomY, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(Thumb(page, "Bottom", "Maximum")).ToHaveValueAsync("40");
        await Expect(Thumb(page, "Bottom", "Minimum")).ToHaveValueAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldKeepDraggingAThumb_WhenItMeetsTheOtherAndComesBack(string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (thumb, y) = await PointAsync(page, "Parted", 20);
        var (other, _) = await PointAsync(page, "Parted", 80);
        var (back, _) = await PointAsync(page, "Parted", 40);

        await page.Mouse.MoveAsync(thumb, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(other, y, new() { Steps = 5 });
        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("80");
        await page.Mouse.MoveAsync(back, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("40");
        await Expect(Thumb(page, "Parted", "Maximum")).ToHaveValueAsync("80");
    }

    private static async Task<int> ValueAsync(IPage page, string slider, string thumb) =>
        int.Parse(await Thumb(page, slider, thumb).InputValueAsync(), CultureInfo.InvariantCulture);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldMoveTheThumbOnTheSideThePointerHeadsTo_WhenItsThumbsOverlap(string browser)
    {
        foreach (var (to, moving, still, stays) in
            new[] { (400, "Minimum", "Maximum", "503"), (600, "Maximum", "Minimum", "500") })
        {
            var page = await OpenAsync(browser, "/range-slider");
            var (from, y) = await PointAsync(page, "Close", 501.5f, 1000);
            var (target, _) = await PointAsync(page, "Close", to, 1000);

            await page.Mouse.MoveAsync(from, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(target, y, new() { Steps = 5 });
            await page.Mouse.UpAsync();

            await Expect(page.Locator("output")).ToHaveTextAsync("1");
            await Expect(Thumb(page, "Close", still)).ToHaveValueAsync(stays);
            await Expect(Thumb(page, "Close", moving)).ToBeFocusedAsync();
            Assert.InRange(await ValueAsync(page, "Close", moving), to - 10, to + 10);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeSlider_ShouldReturnTheThumbAWobblePicked_WhenADragFromOverlappingThumbsTurnsBack(
        string browser)
    {
        var page = await OpenAsync(browser, "/range-slider");
        var (from, y) = await PointAsync(page, "Close", 501.5f, 1000);
        var (target, _) = await PointAsync(page, "Close", 600, 1000);

        await page.Mouse.MoveAsync(from, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from - 2, y);
        await Expect(Thumb(page, "Close", "Minimum")).Not.ToHaveValueAsync("500");
        await page.Mouse.MoveAsync(target, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(Thumb(page, "Close", "Minimum")).ToHaveValueAsync("500");
        Assert.InRange(await ValueAsync(page, "Close", "Maximum"), 590, 610);
    }

    [Fact]
    public async Task RangeSlider_ShouldMoveTheThumbOnTheSideAFingerHeadsTo_WhenItsThumbsOverlap()
    {
        var page = await OpenAsync("chromium", "/range-slider", new() { HasTouch = true });
        var (x, y) = await PointAsync(page, "Close", 501.5f, 1000);
        var (to, _) = await PointAsync(page, "Close", 400, 1000);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", (x + to) / 2, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", to, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(page.Locator("output")).ToHaveTextAsync("1");
        await Expect(Thumb(page, "Close", "Maximum")).ToHaveValueAsync("503");
        Assert.InRange(await ValueAsync(page, "Close", "Minimum"), 390, 410);
    }

    [Fact]
    public async Task RangeSlider_ShouldStayPut_WhenAFingerStartsScrollingOnOverlappingThumbs()
    {
        var page = await OpenAsync("chromium", "/range-slider", new() { HasTouch = true });
        var (x, y) = await PointAsync(page, "Close", 501.5f, 1000);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        foreach (var distance in new[] { 5, 20, 40, 80 })
        {
            await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", x + 2, y - distance);
        }

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        await Expect(Thumb(page, "Close", "Minimum")).ToHaveValueAsync("500");
        await Expect(Thumb(page, "Close", "Maximum")).ToHaveValueAsync("503");
        await Expect(page.Locator("output")).ToHaveTextAsync("0");
        Assert.Equal("BODY", await page.EvaluateAsync<string>("() => document.activeElement.tagName"));
    }

    [Fact]
    public async Task RangeSlider_ShouldMoveTheNearerThumb_WhenTheTrackIsTapped()
    {
        var page = await OpenAsync("chromium", "/range-slider", new() { HasTouch = true });
        var (x, y) = await PointAsync(page, "Parted", 30);

        await page.Touchscreen.TapAsync(x, y);

        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("30");
        await Expect(Thumb(page, "Parted", "Minimum")).ToBeFocusedAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("1");
    }

    [Fact]
    public async Task RangeSlider_ShouldFollowAFinger_WhenItSlidesAcrossTheTrack()
    {
        var page = await OpenAsync("chromium", "/range-slider", new() { HasTouch = true });
        var (x, y) = await PointAsync(page, "Parted", 30);
        var (to, _) = await PointAsync(page, "Parted", 60);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", (x + to) / 2, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", to, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("60");
        await Expect(Thumb(page, "Parted", "Minimum")).ToBeFocusedAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("1");
    }

    [Fact]
    public async Task RangeSlider_ShouldSeparateItsThumbs_WhenAFingerSlidesFromThem()
    {
        var page = await OpenAsync("chromium", "/range-slider", new() { HasTouch = true });
        var (x, y) = await PointAsync(page, "Middle", 50);
        var (to, _) = await PointAsync(page, "Middle", 20);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", (x + to) / 2, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", to, y);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(Thumb(page, "Middle", "Minimum")).ToHaveValueAsync("20");
        await Expect(Thumb(page, "Middle", "Maximum")).ToHaveValueAsync("50");
    }

    [Fact]
    public async Task RangeSlider_ShouldStayPut_WhenAFingerStartsScrollingOnTheTrack()
    {
        var page = await OpenAsync("chromium", "/range-slider", new() { HasTouch = true });
        var (x, y) = await PointAsync(page, "Parted", 30);
        var touch = await page.Context.NewCDPSessionAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        foreach (var distance in new[] { 5, 20, 40, 80 })
        {
            await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", x + 2, y - distance);
        }

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        await Expect(Thumb(page, "Parted", "Minimum")).ToHaveValueAsync("20");
        await Expect(page.Locator("output")).ToHaveTextAsync("0");
        Assert.Equal("BODY", await page.EvaluateAsync<string>("() => document.activeElement.tagName"));
    }
}
