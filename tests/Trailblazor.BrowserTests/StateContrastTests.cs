using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

/// <summary>Text on the fills that come with a state: chosen, hovered or pressed, in every palette and theme.</summary>
public class StateContrastTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Measures each [data-text] in the markup in every palette and theme, and returns those under the ratio. The sheet's
    // :hover and :active are turned into classes, so that every state can be drawn at once.
    private const string FindFaintText = """
        async ([markup, least, palettes]) => {
            const css = await (await fetch('/_content/Trailblazor/trailblazor.bundle.css')).text();
            const sheet = new CSSStyleSheet();
            sheet.replaceSync(css.replace(/:hover\b/g, '.is-hovered').replace(/:active\b/g, '.is-pressed')
                + '* { transition: none !important; }');
            document.adoptedStyleSheets = [sheet];
            const main = document.body.appendChild(document.createElement('main'));
            main.innerHTML = markup;
            const probe = main.appendChild(document.createElement('i'));
            probe.style.color = 'var(--tb-color-surface)';
            const canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
            // The sRGB channels of the colors painted over each other.
            const paint = colors => {
                for (const color of colors) {
                    // A color the canvas can't parse leaves its last fill.
                    canvas.fillStyle = '#010203';
                    canvas.fillStyle = color;
                    if (canvas.fillStyle === '#010203') {
                        throw new Error(`The canvas can't paint "${color}".`);
                    }
                    canvas.fillRect(0, 0, 1, 1);
                }
                return [...canvas.getImageData(0, 0, 1, 1).data].slice(0, 3);
            };
            const luminance = color => {
                const [red, green, blue] = color.map(channel => channel / 255)
                    .map(value => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4);
                return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
            };
            const faint = [];
            for (const palette of palettes) {
                for (const theme of ['light', 'dark']) {
                    document.documentElement.dataset.tbPalette = palette;
                    document.documentElement.dataset.tbTheme = theme;
                    for (const text of main.querySelectorAll('[data-text]')) {
                        const fills = [];
                        for (let box = text; box !== main; box = box.parentElement) {
                            fills.unshift(getComputedStyle(box).backgroundColor);
                        }
                        fills.unshift(getComputedStyle(probe).color);
                        const fill = luminance(paint(fills));
                        const ink = luminance(paint([...fills, getComputedStyle(text).color]));
                        const ratio = (Math.max(fill, ink) + 0.05) / (Math.min(fill, ink) + 0.05);
                        if (ratio < least) {
                            faint.push(`${palette} ${theme}, ${text.dataset.text}: ${ratio.toFixed(2)}`);
                        }
                    }
                }
            }
            return faint;
        }
        """;

    private static readonly string[] Tones =
        ["primary", "secondary", "neutral", "success", "warning", "danger", "info"];

    private async Task ShouldReadAsync(string browser, double least, params IEnumerable<string> markup)
    {
        var page = await OpenAsync(browser, "/tokens");
        var palettes = PaletteCatalog.All.Select(palette => palette.Name).ToArray();

        var faint = await page.EvaluateAsync<string[]>(FindFaintText,
            new object[] { string.Concat(markup), least, palettes });
        Assert.True(faint.Length == 0, string.Join('\n', faint));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldMeetContrastMinimum_WhenItsRowCardOrOptionIsChosen(string browser)
    {
        string[] inks = ["muted", .. Tones];
        (string Name, string Start)[] chosen =
        [
            ("row", "<div class='tb-data-grid__row--selected'>"),
            ("cell", "<div class='tb-data-grid__cell--in-range'>"),
            ("list item", "<div class='tb-list'><div class='tb-list__item tb-list__item--selected'>"),
            ("tree item", "<div class='tb-tree__item tb-tree__item--selected'>"),
            ("option", "<div class='tb-listbox'><div class='tb-select__option' aria-selected='true'>"),
            ("card", "<div class='tb-kanban__cards'><div class='tb-sortable__item'><input type='checkbox' "
                + "data-part='select' checked>"),
            ("drop zone", "<div class='tb-drop-zone' data-drop>"),
            ("scheduler day", "<div class='tb-scheduler__cell' aria-selected='true'>"),
            ("nav link", "<div class='tb-nav-menu__link tb-nav-menu__link--current'>"),
        ];

        await ShouldReadAsync(browser, 4.5, from place in chosen
            from ink in inks
            select $"{place.Start}<b><i class='tb-text--{ink}' data-text='{ink} in a {place.Name}'>Text</i></b>"
                + "</div></div>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldMeetContrastMinimum_WhenItsChipOrButtonIsHoveredOrPressed(string browser)
    {
        var chips = from tone in Tones
            from look in new[] { "filled", "soft", "text", "outlined", "soft tb-chip--selected" }
            select $"""
                <span class="tb-chip tb-chip--{tone} tb-chip--{look}">
                    <button class="tb-chip__action is-hovered" data-text="{tone} {look} chip">Text</button>
                </span>
                """;
        var buttons = from tone in Tones
            from look in new[] { "filled", "soft", "text", "outlined" }
            from state in new[] { "is-hovered", "is-pressed" }
            from toggle in new[] { "false", "mixed" }
            select $"""
                <button class="tb-button tb-button--{tone} tb-button--{look} {state}" aria-pressed="{toggle}"
                        data-text="{tone} {look} button {state}, pressed {toggle}">Text</button>
                """;

        await ShouldReadAsync(browser, 4.5, chips.Concat(buttons));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldMeetContrastMinimum_WhenItsLinkOrButtonIsInAFilledAlertOrToast(string browser) =>
        await ShouldReadAsync(browser, 4.5, from message in new[] { "alert", "toast" }
            from tone in Tones
            from control in from look in new[] { "filled", "soft", "text", "outlined" }
                from state in new[] { "", "is-hovered", "is-pressed" }
                // A filled button in a toast keeps its own fill.
                where message == "alert" || look != "filled"
                select $"tb-button tb-button--neutral tb-button--{look} {state}"
            select $"""
                <div class="tb-{message} tb-{message}--{tone} tb-{message}--filled"><p>
                    <a href="#" class="tb-link" data-text="link in a {tone} {message}">Text</a>
                    <button class="{control}" data-text="{control} in a {tone} {message}">Text</button>
                </p></div>
                """);

    // Unavailable days needn't meet 4.5:1, but the number still has to be read.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Day_ShouldStayReadable_WhenItCannotBeChosenAndIsInsideARange(string browser) =>
        await ShouldReadAsync(browser, 3, from day in new[]
            {
                "tb-date-range__day tb-date-range__day--selected", "tb-calendar__cell tb-calendar__cell--in-range",
            }
            select $"<button class='{day}' aria-disabled='true' data-text='{day}'>12</button>");
}
