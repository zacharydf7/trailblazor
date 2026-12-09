using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Dragging a thumb captures the pointer, which Firefox can leak into parallel pages, so it runs with the other drags.
[Collection(nameof(PointerDrags))]
public class MultiSliderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Thumb(IPage page, string slider, int number) =>
        page.GetByRole(AriaRole.Slider, new() { Name = $"{slider} Value {number}", Exact = true });

    // Where a value of 0 to 100 sits on the track, allowing for the fixture's 18px thumbs, at the track's mid-height.
    private static async Task<(float X, float Y)> PointAsync(IPage page, string slider, float value)
    {
        await Thumb(page, slider, 1).ScrollIntoViewIfNeededAsync();
        var box = (await Thumb(page, slider, 1).BoundingBoxAsync())!;
        return (box.X + 9 + (box.Width - 18) * value / 100, box.Y + box.Height / 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldStopAThumbAtTheNextOne_WhenItsKeysPushItPast(string browser)
    {
        var page = await OpenAsync(browser, "/multi-slider");
        await Thumb(page, "Apart", 1).FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Thumb(page, "Apart", 1)).ToHaveAttributeAsync("aria-valuetext", "30");
        await page.Keyboard.PressAsync("End");
        await Expect(Thumb(page, "Apart", 1)).ToHaveAttributeAsync("aria-valuetext", "50");
        await Expect(Thumb(page, "Apart", 1)).ToHaveValueAsync("50");
        await Expect(page.GetByTestId("commits")).ToHaveTextAsync("2");
        // The second End leaves the field's value as it was, so the browser's 100 has to be put back too.
        await page.Keyboard.PressAsync("End");

        await Expect(Thumb(page, "Apart", 1)).ToHaveValueAsync("50");
        await Expect(page.GetByTestId("values")).ToContainTextAsync("50,50,80 |");
        await page.Keyboard.PressAsync("Tab");
        await Expect(Thumb(page, "Apart", 2)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldMoveTheNearestThumbToThePointer_WhenTheTrackIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/multi-slider");
        var (middle, y) = await PointAsync(page, "Apart", 60);
        var (high, _) = await PointAsync(page, "Apart", 90);

        await page.Mouse.ClickAsync(middle, y);
        await Expect(Thumb(page, "Apart", 2)).ToHaveValueAsync("60");
        await Expect(Thumb(page, "Apart", 2)).ToBeFocusedAsync();
        await page.Mouse.ClickAsync(high, y);

        await Expect(Thumb(page, "Apart", 3)).ToHaveValueAsync("90");
        await Expect(page.GetByTestId("values")).ToContainTextAsync("20,60,90 |");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldPartThumbsTheWayThePointerGoes_WhenTheyShareAValue(string browser)
    {
        foreach (var (to, moving, still) in new[] { (30, 2, 3), (70, 3, 2) })
        {
            var page = await OpenAsync(browser, "/multi-slider");
            var (from, y) = await PointAsync(page, "Shared", 50);
            var (target, _) = await PointAsync(page, "Shared", to);

            await page.Mouse.MoveAsync(from, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(target, y, new() { Steps = 5 });
            await page.Mouse.UpAsync();

            await Expect(Thumb(page, "Shared", moving)).ToHaveValueAsync(to.ToString(CultureInfo.InvariantCulture));
            await Expect(Thumb(page, "Shared", moving)).ToBeFocusedAsync();
            await Expect(Thumb(page, "Shared", still)).ToHaveValueAsync("50");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldLetAThumbPassTheOthersAndKeepItsPlace_WhenCrossingIsAllowed(string browser)
    {
        var page = await OpenAsync(browser, "/multi-slider");
        await Thumb(page, "Crossing", 1).FocusAsync();

        await page.Keyboard.PressAsync("End");

        await Expect(page.GetByTestId("values")).ToContainTextAsync("| 100,50,80 |");
        await Expect(Thumb(page, "Crossing", 1)).ToHaveValueAsync("100");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldMoveTheNearestThumbAndRaiseOneWithUp_WhenVertical(string browser)
    {
        var page = await OpenAsync(browser, "/multi-slider");
        var low = Thumb(page, "Levels", 1);
        await low.ScrollIntoViewIfNeededAsync();
        var box = (await low.BoundingBoxAsync())!;

        // 70 from the bottom, allowing for the 18px thumbs, is nearer the 80 than the 20.
        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height - 9 - (box.Height - 18) * 0.7f);
        await Expect(Thumb(page, "Levels", 2)).ToHaveValueAsync("70");
        await low.FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");

        await Expect(low).ToHaveAttributeAsync("aria-valuetext", "30");
        await Expect(Thumb(page, "Levels", 2)).ToHaveValueAsync("70");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldDrawAThumbThatMoves_WhenTheAppAddsAValue(string browser)
    {
        var page = await OpenAsync(browser, "/multi-slider");

        await page.GetByRole(AriaRole.Button, new() { Name = "Add a value" }).ClickAsync();
        var (from, y) = await PointAsync(page, "Growing", 90);
        var (target, _) = await PointAsync(page, "Growing", 60);
        await page.Mouse.MoveAsync(from, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(target, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(page.GetByTestId("values")).ToContainTextAsync("| 30,60");
        await Expect(Thumb(page, "Growing", 1)).ToHaveValueAsync("30");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldMoveTheThumbAndWaitForTheField_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/multi-slider");
        var slider = page.Tb().MultiSlider("Apart");

        await slider.MoveAsync(1, 70);
        await slider.MoveAsync(0, 90);

        Assert.Equal([70m, 70m, 80m], await slider.ValuesAsync());
        await Expect(page.GetByTestId("commits")).ToHaveTextAsync("2");
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => slider.MoveAsync(3, 10));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiSlider_ShouldPostEachValue_WhenUsedInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-slider");

        await page.Tb().MultiSlider("Stops").MoveAsync(1, 60);
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("50 | 800-2400 | 25,60");
        Assert.Equal([25m, 60m], await page.Tb().MultiSlider("Stops").ValuesAsync());
    }
}
