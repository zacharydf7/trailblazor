using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class RatingDisplayTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The left and right edges of the row of stars, of the part-filled star and of its filled part.
    private const string EdgesScript = """
        display => {
            const fill = display.querySelector('[data-part=fill]');
            return [display.querySelector('[data-part=stars]'), fill.parentElement, fill]
                .flatMap(part => [part.getBoundingClientRect().left, part.getBoundingClientRect().right]);
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PartialStar_ShouldFillItsFractionFromTheStart_WhenTheTextRunsEitherWay(string browser)
    {
        var page = await OpenAsync(browser, "/examples/rating-display/basic");
        var display = page.Tb().RatingDisplay();
        var ltr = await display.Element.EvaluateAsync<double[]>(EdgesScript);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        var rtl = await display.Element.EvaluateAsync<double[]>(EdgesScript);

        // 4.3 fills 0.3 of the 20 units the star draws in, past its 2-unit margin: 8 of its 24 units, a third.
        foreach (var edges in new[] { ltr, rtl })
        {
            Assert.Equal((edges[3] - edges[2]) / 3, edges[5] - edges[4], tolerance: 0.5);
        }

        // The fifth star ends the row and fills from its left in left-to-right text, and both run the other way.
        Assert.Equal(ltr[1], ltr[3], tolerance: 0.5);
        Assert.Equal(ltr[2], ltr[4], tolerance: 0.5);
        Assert.Equal(rtl[0], rtl[2], tolerance: 0.5);
        Assert.Equal(rtl[3], rtl[5], tolerance: 0.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PartialStar_ShouldStillRead_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/rating-display/basic",
            new() { ForcedColors = ForcedColors.Active });
        var highlight = await SystemColorAsync(page, "Highlight");
        var text = await SystemColorAsync(page, "CanvasText");
        var stars = page.Tb().RatingDisplay().Element.Locator("[data-part=star]");
        var partial = stars.Nth(4);

        // The filled part is solid in the highlight, and the whole star keeps its outline in the text color.
        await Expect(stars.Nth(0).Locator("svg")).ToHaveCSSAsync("fill", highlight);
        await Expect(partial.Locator("[data-part=fill] svg")).ToHaveCSSAsync("fill", highlight);
        await Expect(partial.Locator(":scope > svg")).ToHaveCSSAsync("fill", "none");
        await Expect(partial.Locator(":scope > svg")).ToHaveCSSAsync("stroke", text);
        await Expect(partial.Locator("[data-part=fill]")).ToBeVisibleAsync();
    }
}
