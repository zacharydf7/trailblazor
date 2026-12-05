using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

// Black shadows barely show on a dark page, so a raised surface or card must stand apart by its color or its edge, and
// so must a low card on a raised surface in light mode, where both are white.
public class DarkSurfaceTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // In OKLCH lightness. The low card that was nearly invisible in the dark theme (#688) stood 0.04 above the page.
    private const double MinimumStep = 0.06;

    public static TheoryData<string> Palettes => new(PaletteCatalog.All.Select(palette => palette.Name));

    // Colors don't differ between engines, so this runs in chromium alone, as the palette axe checks do.
    [Theory, MemberData(nameof(Palettes))]
    public async Task Surface_ShouldStandApartFromThePage_WhenThePageIsDark(string palette)
    {
        var page = await OpenAsync("chromium", "/surfaces");
        await page.EvaluateAsync("palette => document.documentElement.dataset.tbPalette = palette", palette);
        await SetThemeAsync(page, "dark");

        var steps = await page.EvaluateAsync<Dictionary<string, double>>(Steps);

        Assert.Equal(6, steps.Count);
        Assert.All(steps, step => Assert.True(step.Value >= MinimumStep,
            $"{step.Key} is {step.Value:F3} from the page in OKLCH lightness, under the {MinimumStep} minimum."));
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task Card_ShouldStandApartFromTheRaisedSurfaceUnderIt_WhenItIsLow(string theme)
    {
        var page = await OpenAsync("chromium", "/surfaces-raised");
        await SetThemeAsync(page, theme);

        var steps = await page.EvaluateAsync<Dictionary<string, double>>(Steps);

        Assert.Equal(5, steps.Count);
        Assert.All(steps, step => Assert.True(step.Value >= MinimumStep,
            $"{step.Key} is {step.Value:F3} from the surface under it in OKLCH lightness, under the {MinimumStep} "
            + "minimum."));
    }

    // For each surface, how far its background or its edge (a border, or a ring drawn by an unblurred box-shadow) is
    // from the background under it in OKLCH lightness, whichever is farther. The background under it is the nearest
    // ancestor's that has a color, or else the page's. Each color is drawn on a canvas over that background, so a
    // translucent one is measured as it appears.
    private const string Steps = """
        () => {
            const canvas = document.createElement('canvas');
            canvas.width = canvas.height = 1;
            const context = canvas.getContext('2d', { willReadFrequently: true });
            const pageColor = getComputedStyle(document.documentElement).backgroundColor;
            const under = surface => {
                for (let holder = surface.parentElement; holder; holder = holder.parentElement) {
                    const color = getComputedStyle(holder).backgroundColor;
                    if (color !== 'rgba(0, 0, 0, 0)' && color !== 'transparent') {
                        return color;
                    }
                }

                return pageColor;
            };
            const lightness = (color, background) => {
                context.fillStyle = background;
                context.fillRect(0, 0, 1, 1);
                context.fillStyle = color;
                context.fillRect(0, 0, 1, 1);
                const [r, g, b] = [...context.getImageData(0, 0, 1, 1).data].slice(0, 3).map(value => {
                    const c = value / 255;
                    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
                });
                const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
                const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
                const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
                return 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s;
            };
            // A shadow's color comes before or after its lengths, and holds commas of its own.
            const rings = shadow => shadow === 'none' ? [] : shadow.split(/,(?![^(]*\))/).map(part => {
                const lengths = part.match(/-?[\d.]+px/g) ?? [];
                const color = part.replace(/-?[\d.]+px|inset/g, '').trim();
                const [x, y, blur, spread] = lengths.map(parseFloat);
                return x === 0 && y === 0 && (blur ?? 0) === 0 && (spread ?? 0) >= 1 ? color : null;
            }).filter(color => color !== null);
            return Object.fromEntries([...document.querySelectorAll('[data-testid]')].map(surface => {
                const background = under(surface);
                const style = getComputedStyle(surface);
                const edges = [...rings(style.boxShadow)];
                if (style.borderTopStyle !== 'none' && parseFloat(style.borderTopWidth) >= 1) {
                    edges.push(style.borderTopColor);
                }

                const steps = [style.backgroundColor, ...edges]
                    .map(color => Math.abs(lightness(color, background) - lightness(background, background)));
                return [surface.dataset.testid, Math.max(...steps)];
            }));
        }
        """;
}
