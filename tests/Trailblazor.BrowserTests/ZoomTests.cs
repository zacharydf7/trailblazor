using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

// WCAG 1.4.10: at 400% zoom a 1280 by 1024 screen is 320 by 256 CSS pixels, and the page must still work there.
public class ZoomTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const int Width = 320;
    private const int Height = 256;

    // The select's listbox runs past the bottom of the viewport (#897).
    private static readonly string[] Known = ["select"];

    public static TheoryData<string> Examples => new(ExampleCatalog.All.Select(example => example.Name));

    // Layout doesn't differ enough between engines to run every example in each.
    [Theory, MemberData(nameof(Examples))]
    public async Task Example_ShouldFitTheWidthAndReachItsPopupsButtons_WhenZoomedTo400Percent(string example)
    {
        var page = await OpenAsync("chromium", $"/examples/{example}",
            new() { ViewportSize = new() { Width = Width, Height = Height } });
        await page.EvaluateAsync("() => document.fonts.ready");

        Assert.Empty(await page.EvaluateAsync<string[]>(TooWide));
        // Text can stick out of a box that fits, so the page itself is measured too.
        Assert.True(await page.Locator("html").EvaluateAsync<bool>("html => html.scrollWidth <= html.clientWidth"),
            "The page shouldn't scroll sideways.");
        if (AxeTests.OpeningsOf(ExampleCatalog.Find(example)!).FirstOrDefault() is not { } opening
            || Known.Contains(example))
        {
            return;
        }

        await opening.OpenAsync(page);
        var shown = ExampleTargetTests.Find(page, opening.Shown);
        await Expect(shown).ToBeVisibleAsync();
        // A drawer slides in, so it's measured where it comes to rest.
        await WaitForFadesAsync(page);
        Assert.Empty(await page.EvaluateAsync<string[]>(TooWide));
        var unreachable = new List<string>();
        foreach (var button in await shown.Locator("button, [role=button], [role=menuitem], [role=option]").AllAsync())
        {
            if (!await button.IsVisibleAsync())
            {
                continue;
            }

            await button.ScrollIntoViewIfNeededAsync();
            var box = (await button.BoundingBoxAsync())!;
            // A pixel either way is rounding.
            if (box.Y < -1 || box.X < -1 || box.Y + box.Height > Height + 1 || box.X + box.Width > Width + 1)
            {
                unreachable.Add(await button.GetAttributeAsync("aria-label") ?? (await button.InnerTextAsync()).Trim());
            }
        }

        Assert.Empty(unreachable);
    }

    // The outermost elements that reach past the page's right edge outside any box that scrolls or clips them, so the
    // page scrolls sideways. A popup in the top layer doesn't widen the page, so only this finds one too wide.
    private const string TooWide = """
        () => {
            const width = document.documentElement.clientWidth;
            const past = element => element.getBoundingClientRect().right > width + 1;
            const inABox = element => {
                for (let box = element.parentElement; box && box !== document.body; box = box.parentElement) {
                    if (getComputedStyle(box).overflowX !== 'visible') return true;
                }
                return false;
            };
            return [...document.querySelectorAll('body *')]
                .filter(element => element.checkVisibility() && past(element) && !inABox(element))
                .filter(element => element.parentElement === document.body || !past(element.parentElement))
                .map(element => `${element.localName}.${[...element.classList].join('.')}`);
        }
        """;
}
