namespace Trailblazor.BrowserTests;

// At 400% zoom a field near the middle of the viewport has room for its whole list on neither side.
public class CrampedListTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const int Height = 256;

    // A select's list, a filterable select's popup, an autocomplete's list (through a time picker) and a cascader's
    // popup.
    public static TheoryData<string, string, string> Fields => new(
        from browser in AllBrowsers.Names
        from shown in new[] { ("/select", "Size"), ("/select-extras", "Park"), ("/examples/time-picker", "Start time"),
            ("/examples/cascader/basic", "Trailhead") }
        select (browser, shown.Item1, shown.Item2));

    [Theory, MemberData(nameof(Fields))]
    public async Task List_ShouldFitTheRoomierSideAndScrollToItsLastOption_WhenNeitherSideHasRoomForAll(
        string browser, string path, string name)
    {
        var popup = await OpenCrampedAsync(browser, path, name);

        await Expect(popup).ToHaveAttributeAsync("data-side", "top");
        var popupBox = (await popup.BoundingBoxAsync())!;
        AssertWithin(new() { Y = 0, Height = Height }, popupBox);

        // The list's box sits inside the popup, so scrolling the list alone brings its last option into view.
        var last = popup.GetByRole(AriaRole.Option).Last;
        AssertWithin(popupBox, (await last.Locator("xpath=ancestor::*[@role='listbox'][1]").BoundingBoxAsync())!);
        await last.ScrollIntoViewIfNeededAsync();
        AssertWithin(popupBox, (await last.BoundingBoxAsync())!);
    }

    // Placing the popup again measures it uncapped for a moment, which mustn't cost its list the place it's scrolled to.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task List_ShouldKeepItsScrolledPlace_WhenThePageScrollsUnderTheCrampedPopup(string browser)
    {
        var popup = await OpenCrampedAsync(browser, "/select-extras", "Park");
        await Expect(popup).ToHaveAttributeAsync("data-side", "top");

        var places = await popup.GetByRole(AriaRole.Listbox).EvaluateAsync<double[]>("""
            list => new Promise(resolve => {
                list.scrollTop = list.scrollHeight;
                const end = list.scrollTop;
                addEventListener('scroll', () => requestAnimationFrame(() => resolve([end, list.scrollTop])),
                    { once: true });
                scrollBy({ top: 5, behavior: 'instant' });
            })
            """);

        Assert.True(places[0] > 0, "The list should have scrolled.");
        Assert.Equal(places[0], places[1]);
    }

    // Room to scroll either way lets the field's top sit at 120px, so a little more room is left above it.
    private async Task<ILocator> OpenCrampedAsync(string browser, string path, string name)
    {
        var page = await OpenAsync(browser, path, new() { ViewportSize = new() { Width = 320, Height = Height } });
        var field = page.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        await field.EvaluateAsync("""
            field => {
                document.body.style.paddingBlock = '100vh';
                scrollBy({ top: field.getBoundingClientRect().top - 120, behavior: 'instant' });
            }
            """);

        await field.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        return page.Locator("[popover]:popover-open");
    }

    // A pixel either way is rounding.
    private static void AssertWithin(LocatorBoundingBoxResult outer, LocatorBoundingBoxResult inner)
    {
        Assert.InRange(inner.Y, outer.Y - 1, outer.Y + outer.Height + 1);
        Assert.InRange(inner.Y + inner.Height, outer.Y - 1, outer.Y + outer.Height + 1);
    }
}
