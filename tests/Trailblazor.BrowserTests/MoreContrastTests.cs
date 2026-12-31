namespace Trailblazor.BrowserTests;

// The colors themselves are measured in TokensTests, in every palette and theme.
public class MoreContrastTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Parts marked only by a tint, each the last element of its markup.
    private static readonly string[] TintedParts =
    [
        "<div class='tb-alert'></div>",
        "<span class='tb-avatar'></span>",
        "<div class='tb-calendar__cell tb-calendar__cell--in-range'></div>",
        "<div class='tb-cascader__list'><div class='tb-select__option' data-open></div></div>",
        "<table><tr class='tb-data-grid__row tb-data-grid__row--selected'></tr></table>",
        "<button class='tb-date-range__day tb-date-range__day--selected'></button>",
        "<button class='tb-dock__strip-button' aria-expanded='true'></button>",
        "<mark class='tb-highlight__match'></mark>",
        "<button class='tb-button tb-button--soft'></button>",
        "<span class='tb-chip tb-chip--soft'></span>",
        "<div class='tb-list'><div class='tb-list__item tb-list__item--selected'></div></div>",
        "<div class='tb-listbox'><div class='tb-select__option' aria-selected='true'></div></div>",
        "<a class='tb-nav-menu__link tb-nav-menu__link--current'></a>",
        "<button class='tb-nav-menu__link tb-nav-menu__toggle' data-current></button>",
        "<div class='tb-scheduler__all-day' aria-selected='true'></div>",
        "<div class='tb-scheduler__cell' aria-selected='true'></div>",
        "<div class='tb-scheduler__slot' aria-selected='true'></div>",
        "<div class='tb-tabs tb-tabs--soft'><div class='tb-tabs__list'><button class='tb-tabs__tab' "
            + "aria-selected='true'></button></div></div>",
        "<ul class='tb-tree'><li><div class='tb-tree__item tb-tree__item--selected'></div></li></ul>",
    ];

    // Days a range would take.
    private static readonly string[] PreviewedDays =
    [
        "<div class='tb-calendar__cell' data-preview></div>",
        "<button class='tb-date-range__day' data-preview></button>",
    ];

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TintedPart_ShouldGetAnEdge_WhenMoreContrastIsPreferred(string browser)
    {
        var page = await OpenAsync(browser, "/tokens", new() { Contrast = Contrast.More });

        foreach (var part in TintedParts)
        {
            Assert.Equal((part, "solid 1px"), (part, await OutlineAsync(page, part)));
        }

        foreach (var day in PreviewedDays)
        {
            Assert.Equal((day, "dashed 1px"), (day, await OutlineAsync(page, day)));
        }

        // A mixed toggle has its own dashed edge, which an outline would cover.
        Assert.StartsWith("none", await OutlineAsync(page,
            "<button class='tb-button tb-button--soft' aria-pressed='mixed'></button>"), StringComparison.Ordinal);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Look_ShouldStayAsItIs_WhenNoContrastPreferenceIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/tokens", new() { Contrast = Contrast.NoPreference });

        foreach (var part in TintedParts.Concat(PreviewedDays))
        {
            Assert.StartsWith("none", await OutlineAsync(page, part), StringComparison.Ordinal);
        }

        Assert.Equal("2px", await TokenAsync(page, "--tb-focus-ring-width"));
        Assert.DoesNotContain("0 0 0 1px", await TokenAsync(page, "--tb-shadow-md"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FocusRing_ShouldReplaceThePartsEdge_WhenMoreContrastIsPreferred(string browser)
    {
        var page = await OpenAsync(browser, "/examples/button", new() { Contrast = Contrast.More });
        var soft = page.Locator(".tb-button--soft:not([disabled], [aria-disabled])").First;
        await Expect(soft).ToHaveCSSAsync("outline-width", "1px");

        // A key press first, so the browser shows focus as it does for the keyboard.
        await page.Keyboard.PressAsync("Tab");
        await soft.FocusAsync();

        await Expect(soft).ToHaveCSSAsync("outline-width", "3px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tokens_ShouldKeepTheAppsValue_WhenMoreContrastIsPreferred(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/tokens", new() { Contrast = Contrast.More });
        Assert.Equal("3px", await TokenAsync(page, "--tb-focus-ring-width"));

        await page.AddStyleTagAsync(new() { Content = "html { --tb-focus-ring-width: 5px; }" });

        Assert.Equal("5px", await TokenAsync(page, "--tb-focus-ring-width"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SeededPalette_ShouldGetTheStrongerColors_WhenMoreContrastIsPreferred(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/seeded-palette", new() { Contrast = Contrast.More });

        await page.EvaluateAsync("() => document.documentElement.dataset.tbPalette = 'brand'");

        Assert.Contains("85%", await TokenAsync(page, "--tb-color-text-muted"));
        Assert.Contains("70%", await TokenAsync(page, "--tb-border-strong"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EmptyPalette_ShouldKeepTheColorsAroundIt_WhenMoreContrastIsPreferred(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/tokens", new() { Contrast = Contrast.More });
        await page.AddStyleTagAsync(new() { Content = "html { --tb-color-text-muted: rgb(1, 2, 3); }" });

        await page.EvaluateAsync("() => document.querySelector('main').dataset.tbPalette = ''");

        Assert.Equal("rgb(1, 2, 3)", await TokenAsync(page, "--tb-color-text-muted", "main"));
        Assert.Contains("85%", await TokenAsync(page, "--tb-color-neutral-text", "main"));
    }

    private static async Task<string> TokenAsync(IPage page, string token, string element = "html") =>
        (await page.EvaluateAsync<string>("([token, element]) => "
            + "getComputedStyle(document.querySelector(element)).getPropertyValue(token)", new[] { token, element }))
            .Trim();

    private static Task<string> OutlineAsync(IPage page, string html) => page.EvaluateAsync<string>("""
        html => {
            const host = document.querySelector('main').appendChild(document.createElement('div'));
            host.innerHTML = html;
            const style = getComputedStyle([...host.querySelectorAll('*')].at(-1));
            const outline = `${style.outlineStyle} ${style.outlineWidth}`;
            host.remove();
            return outline;
        }
        """, html);
}
