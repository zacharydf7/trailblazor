namespace Trailblazor.BrowserTests;

// The colors themselves are measured in TokensTests, in every palette and theme.
public class MoreContrastTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Parts filled with a tint, each the last element of its markup.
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

    // What marks a chosen, open or matching part, or today, besides any tint, in colors TokensTests measures.
    private static readonly (string Part, string? Pseudo, string Property, string Color)[] Marks =
    [
        ("<ul class='tb-tree'><li><div class='tb-tree__item tb-tree__item--selected'></div></li></ul>",
            "::before", "background-color", "--tb-color-primary-text"),
        ("<div class='tb-list'><div class='tb-list__item tb-list__item--selected'></div></div>",
            "::before", "background-color", "--tb-color-primary-text"),
        ("<div class='tb-listbox'><div class='tb-select__option' aria-selected='true'></div></div>",
            "::before", "background-color", "--tb-color-primary-text"),
        ("<div class='tb-cascader__list'><div class='tb-select__option' data-open></div></div>",
            "::before", "background-color", "--tb-color-text"),
        ("<button class='tb-dock__strip-button' aria-expanded='true'></button>",
            "::before", "background-color", "--tb-color-primary"),
        ("<div class='tb-menu'><button class='tb-menu__item' aria-expanded='true'></button></div>",
            "::before", "background-color", "--tb-color-text"),
        ("<button class='tb-button tb-button--soft tb-button--primary tb-pagination__page' aria-current='page'>"
            + "</button>", null, "border-top-color", "--tb-color-primary-text"),
        ("<button class='tb-calendar__cell tb-calendar__cell--in-range'></button>",
            null, "border-top-color", "--tb-color-primary-text"),
        ("<button class='tb-date-range__day tb-date-range__day--selected'></button>",
            null, "border-top-color", "--tb-color-primary-text"),
        ("<button class='tb-calendar__cell tb-calendar__cell--in-range tb-calendar__cell--today'></button>",
            null, "text-decoration", "--tb-color-primary-text"),
        ("<button class='tb-calendar__cell tb-calendar__cell--selected tb-calendar__cell--today'></button>",
            null, "text-decoration", "--tb-color-on-primary"),
        ("<button class='tb-date-range__day tb-date-range__day--selected tb-date-range__day--today'></button>",
            null, "text-decoration", "--tb-color-primary-text"),
        ("<button class='tb-date-range__day tb-date-range__day--selected tb-date-range__day--start "
            + "tb-date-range__day--today'></button>", null, "text-decoration", "--tb-color-on-primary"),
        ("<div class='tb-data-grid__cell--changed'></div>", null, "box-shadow", "--_tb-color-warning-mark"),
        ("<div class='tb-tabs tb-tabs--soft'><div class='tb-tabs__list'><button class='tb-tabs__tab' "
            + "aria-selected='true'></button></div></div>", null, "box-shadow", "--tb-color-primary-text"),
        ("<div class='tb-scheduler__all-day' aria-selected='true'></div>",
            null, "box-shadow", "--tb-color-primary-text"),
        ("<div class='tb-scheduler__cell' aria-selected='true'></div>",
            null, "box-shadow", "--tb-color-primary-text"),
        ("<div class='tb-scheduler__slot' aria-selected='true'></div>",
            null, "box-shadow", "--tb-color-primary-text"),
        ("<mark class='tb-highlight__match'></mark>", null, "box-shadow", "--_tb-color-warning-mark"),
        ("<div class='tb-scheduler__day--today'><span class='tb-scheduler__date'></span></div>",
            null, "outline", "--tb-color-primary-text"),
        ("<div class='tb-scheduler__cell' aria-current='date'><span class='tb-scheduler__cell-date'></span></div>",
            null, "outline", "--tb-color-primary-text"),
        ("<div class='tb-scheduler__timeline-day' aria-current='date'><span class='tb-scheduler__timeline-date'>"
            + "</span></div>", null, "outline", "--tb-color-primary-text"),
        ("<h3 class='tb-scheduler__agenda-date' aria-current='date'></h3>",
            null, "outline", "--tb-color-primary-text"),
    ];

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChosenPart_ShouldHaveAMarkBesideItsTint_WhenNoContrastPreferenceIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/tokens", new() { Contrast = Contrast.NoPreference });
        // A component links its own stylesheet as it renders; markup written here needs the whole bundle.
        await page.AddStyleTagAsync(new() { Url = "/_content/Trailblazor/trailblazor.bundle.css" });

        foreach (var (part, pseudo, property, color) in Marks)
        {
            var mark = await page.EvaluateAsync<string>("""
                ([html, pseudo, property]) => {
                    const host = document.querySelector('main').appendChild(document.createElement('div'));
                    host.innerHTML = html;
                    const part = [...host.querySelectorAll('*')].at(-1);
                    part.textContent = 'Pine';
                    const style = getComputedStyle(part, pseudo);
                    // A bar that isn't drawn still has a color.
                    const drawn = !pseudo || (style.content !== 'none' && parseFloat(style.width) > 0
                        && parseFloat(style.height) > 0);
                    const mark = !drawn ? 'none'
                        : property === 'outline' ? `${style.outlineStyle} ${style.outlineColor}`
                        : property === 'text-decoration' ? `${style.textDecorationLine} ${style.textDecorationColor}`
                        : style.getPropertyValue(property);
                    host.remove();
                    return mark;
                }
                """, new[] { part, pseudo, property });

            Assert.Contains(await SystemColorAsync(page, $"var({color})"), $"{mark} {part}", StringComparison.Ordinal);
            Assert.False(mark.StartsWith("none", StringComparison.Ordinal), part);
        }
    }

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
