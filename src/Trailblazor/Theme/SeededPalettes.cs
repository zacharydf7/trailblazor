using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Trailblazor;

// Writes the CSS of the app's seeded palettes once, and warns once about any pair of their colors that's hard to read.
internal sealed class SeededPalettes(IOptions<TrailblazorOptions> options, ILogger<SeededPalettes>? logger = null)
{
    private readonly Lazy<string?> _css = new(() => Build(options.Value, logger));

    // The CSS for the palettes in the options, or null when none has seeds.
    public string? Css => _css.Value;

    private static string? Build(TrailblazorOptions options, ILogger? logger)
    {
        var seeded = options.Theme.Palettes.Prepend(options.Theme.Palette).Where(palette => palette.Seeds is not null)
            .Distinct().Select(SeededPalette.Build).ToList();
        if (seeded.Count == 0)
        {
            return null;
        }

        foreach (var problem in options.WarnAboutContrast ? seeded.SelectMany(palette => palette.ContrastProblems())
            : [])
        {
            logger?.LogWarning("Palette {Palette} in {Mode} mode: {Foreground} on {Background} has a contrast of "
                + "{Ratio}:1, under the {Minimum}:1 minimum.", problem.Palette,
                problem.Mode.ToString().ToLowerInvariant(), problem.Foreground, problem.Background, problem.Ratio,
                problem.Minimum);
        }

        return string.Concat(seeded.Select(palette => palette.ToCss()));
    }
}
