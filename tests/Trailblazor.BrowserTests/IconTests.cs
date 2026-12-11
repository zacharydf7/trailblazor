namespace Trailblazor.BrowserTests;

public class IconTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Icon_ShouldTakeItsTonesTextColor_WhenGivenATone(string browser)
    {
        var page = await OpenAsync(browser, "/examples/icon");

        var colors = await page.EvaluateAsync<string[]>("""
            () => {
                const probe = document.createElement('span');
                probe.style.color = 'var(--tb-color-danger-text)';
                document.body.append(probe);
                const icon = document.querySelector('[aria-label="Failed"]');
                return [getComputedStyle(icon).color, getComputedStyle(probe).color,
                    getComputedStyle(icon.parentElement).color];
            }
            """);

        Assert.Equal(colors[1], colors[0]);
        Assert.NotEqual(colors[2], colors[0]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Icon_ShouldTurnAroundOnlyRightToLeft_WhenItMirrorsInRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/examples/icon");

        var transforms = await page.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('.tb-icon--mirrored')].map(icon => getComputedStyle(icon).transform)");

        Assert.Equal(["none", "matrix(-1, 0, 0, 1, 0, 0)"], transforms);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FontIcon_ShouldFillItsBoxAtEachSize_WhenItsFontSetsASizeOfItsOwn(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/font-icons");

        var boxes = await page.EvaluateAsync<double[][]>("""
            () => [...document.querySelectorAll('#sizes .tb-icon')].map(icon => {
                const box = icon.getBoundingClientRect();
                const glyph = icon.firstElementChild.getBoundingClientRect();
                return [box.width, box.height, glyph.width, glyph.height, glyph.left - box.left, glyph.top - box.top];
            })
            """);

        Assert.Equal([16d, 20, 24, 48], boxes.Select(box => box[0]));
        Assert.All(boxes, box =>
            Assert.Equal([box[0], box[0], box[0], 0, 0], box[1..].Select(length => Math.Round(length))));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FontIcon_ShouldDrawTheLigatureAtItsBoxsSize_WhenItsFontSetsASizeOfItsOwn(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/font-icons");

        var drawn = await page.EvaluateAsync<string[]>("""
            () => {
                const glyph = document.querySelector('#ligature [data-part=glyph]');
                return [getComputedStyle(glyph).fontSize, getComputedStyle(glyph).lineHeight,
                    getComputedStyle(glyph, '::after').content];
            }
            """);

        Assert.Equal(["20px", "20px", "\"home\""], drawn);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FontIcon_ShouldTurnAround_WhenItMirrorsOnARightToLeftPage(string browser)
    {
        var page = await OpenAsync(browser, "/font-icons");

        var transform = await page.GetByRole(AriaRole.Img, new() { Name = "Forward" })
            .EvaluateAsync<string>("icon => getComputedStyle(icon).transform");

        Assert.Equal("matrix(-1, 0, 0, 1, 0, 0)", transform);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MaterialSymbol_ShouldDrawItsShape_WhenGivenToTbIcon(string browser)
    {
        var page = await OpenAsync(browser, "/examples/icon");
        var hiking = page.GetByRole(AriaRole.Img, new() { Name = "Hiking" });

        var path = (await hiking.Locator("path").BoundingBoxAsync())!;
        var icon = (await hiking.BoundingBoxAsync())!;

        Assert.True(path.Width > icon.Width / 2 && path.Height > icon.Height / 2,
            $"The path is {path.Width}x{path.Height} in a {icon.Width}x{icon.Height} icon.");
        Assert.True(path.X >= icon.X - 1 && path.Y >= icon.Y - 1 && path.X + path.Width <= icon.X + icon.Width + 1
            && path.Y + path.Height <= icon.Y + icon.Height + 1, "The path is drawn outside the icon.");
    }
}
