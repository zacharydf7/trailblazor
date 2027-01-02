namespace Trailblazor.BrowserTests;

// The ring takes the text color, whose contrast on each tone's fill TokensTests measures in every palette and theme.
public class FocusRingTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Parts that take focus on a solid fill, each the only button of its markup, with the text color on that fill.
    private static readonly (string Part, string Text)[] FilledParts =
    [
        .. from day in new[] { "tb-calendar__cell tb-calendar__cell--selected",
                "tb-date-range__day tb-date-range__day--selected tb-date-range__day--start",
                "tb-date-range__day tb-date-range__day--selected tb-date-range__day--end" }
           from unavailable in new[] { "", " aria-disabled='true'" }
           select ($"<button class='{day}'{unavailable}>24</button>", "--tb-color-on-primary"),
        ("<div class='tb-tabs tb-tabs--filled'><div class='tb-tabs__list'><button class='tb-tabs__tab' "
            + "aria-selected='true'>Terrain</button></div></div>", "--tb-color-on-primary"),
        .. from size in new[] { "small", "medium" }
           from tone in new[] { "primary", "neutral", "success", "warning", "danger", "info", "secondary" }
           from look in new[] { "tb-chip--filled", "tb-chip--soft tb-chip--selected" }
           select ($"<span class='tb-chip tb-chip--{size} tb-chip--{tone} {look}'><span class='tb-chip__label'>Pine"
               + "</span><button class='tb-chip__remove'>x</button></span>", $"--tb-color-on-{tone}"),
    ];

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Ring_ShouldTakeTheTextsColorAndStayOnTheFill_WhenTheFocusedPartHasASolidFill(string browser)
    {
        var page = await OpenFilledPartsAsync(browser);

        foreach (var (part, text) in FilledParts)
        {
            var ring = await FocusAsync(page, part);

            Assert.Equal((part, await SystemColorAsync(page, $"var({text})")), (part, ring.Color));
            // An offset this far in keeps all of the ring inside the part.
            Assert.True(ring.Width >= 2 && ring.Offset <= -ring.Width && ring.Opacity == 1, $"{ring} {part}");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Ring_ShouldTakeTheTextsSystemColor_WhenColorsAreForcedAndAChosenDayHasFocus(string browser)
    {
        var page = await OpenFilledPartsAsync(browser, new() { ForcedColors = ForcedColors.Active });
        var highlightText = await SystemColorAsync(page, "HighlightText");

        foreach (var day in from day in new[] { "tb-calendar__cell tb-calendar__cell--selected",
                "tb-calendar__cell tb-calendar__cell--in-range", "tb-date-range__day tb-date-range__day--selected",
                "tb-date-range__day tb-date-range__day--selected tb-date-range__day--start" }
            from unavailable in new[] { "", " aria-disabled='true'" }
            select $"<button class='{day}'{unavailable}>24</button>")
        {
            Assert.Equal((day, highlightText), (day, (await FocusAsync(page, day)).Color));
        }
    }

    private async Task<IPage> OpenFilledPartsAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/tokens", options);
        // A component links its own stylesheet as it renders; markup written here needs the whole bundle.
        await page.AddStyleTagAsync(new() { Url = "/_content/Trailblazor/trailblazor.bundle.css" });
        return page;
    }

    private sealed record Ring
    {
        public string? Color { get; init; }

        public double Width { get; init; }

        public double Offset { get; init; }

        public double Opacity { get; init; }
    }

    // Writes the markup into the page, reaches its button with Tab, and reads the ring drawn there.
    private static async Task<Ring> FocusAsync(IPage page, string html)
    {
        await page.EvaluateAsync("""
            html => {
                document.getElementById('ring')?.remove();
                const host = document.querySelector('main').appendChild(document.createElement('div'));
                host.id = 'ring';
                host.innerHTML = `<span tabindex="-1">Before</span>${html}`;
                host.firstElementChild.focus();
            }
            """, html);
        await page.Keyboard.PressAsync("Tab");
        var button = page.Locator("#ring button");
        await Expect(button).ToBeFocusedAsync();
        return await button.EvaluateAsync<Ring>("""
            button => {
                const style = getComputedStyle(button);
                return { color: style.outlineColor, width: parseFloat(style.outlineWidth),
                    offset: parseFloat(style.outlineOffset), opacity: parseFloat(style.opacity) };
            }
            """);
    }
}
