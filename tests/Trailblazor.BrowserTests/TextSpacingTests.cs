using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

// WCAG 1.4.12: text with more space between lines, letters, words and paragraphs must still show in full.
public class TextSpacingTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The criterion's overrides, as a reader's own stylesheet or a browser extension applies them.
    private const string Spacing = """
        * { line-height: 1.5 !important; letter-spacing: 0.12em !important; word-spacing: 0.16em !important; }
        p { margin-block-end: 2em !important; }
        """;

    public static TheoryData<string> Examples => new(ExampleCatalog.All.Select(example => example.Name));

    // Layout doesn't differ enough between engines to run every example in each. Text that is cut off on purpose,
    // such as a truncated line with its full text kept for screen readers, is cut off before the spacing too, so only
    // what the spacing cuts off counts.
    [Theory, MemberData(nameof(Examples))]
    public async Task Example_ShouldShowAllItsText_WhenTheTextIsSpacedOut(string example)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync("chromium", $"/examples/{example}");
        await page.EvaluateAsync("() => document.fonts.ready");

        var clipped = await page.EvaluateAsync<string[]>(ClippedBySpacing, Spacing);

        Assert.Empty(clipped);
    }

    // Elements that hide what overflows them and have more text than fits. A box a pixel or two across is a visually
    // hidden label, which is meant to clip, and a TbText with MaxLines is shortened at the app's choice, with
    // ShowFullText to offer the rest. A scheduler event's title and time are cut off at the edge of a box sized by its
    // times, and a tooltip shows both whole.
    private const string ClippedBySpacing = """
        async spacing => {
            const clipped = () => new Set([...document.querySelectorAll('main *')]
                .filter(element => element.checkVisibility() && element.clientWidth > 2 && element.clientHeight > 2)
                .filter(element => {
                    const style = getComputedStyle(element);
                    const hides = value => value === 'hidden' || value === 'clip';
                    if (element.matches('.tb-text--truncate, .tb-text--clamp')) return false;
                    if (element.matches('.tb-scheduler__event-text, .tb-scheduler__event-time')) return false;
                    return hides(style.overflowY) && element.scrollHeight > element.clientHeight + 1
                        || hides(style.overflowX) && element.scrollWidth > element.clientWidth + 1;
                })
                .filter(element => element.textContent.trim() !== ''));
            const before = clipped();
            const style = document.createElement('style');
            style.textContent = spacing;
            document.head.append(style);
            await new Promise(requestAnimationFrame);
            return [...clipped()].filter(element => !before.has(element))
                .map(element => `${element.localName}.${[...element.classList].join('.')}`);
        }
        """;
}
