namespace Trailblazor;

/// <summary>A set of colors for the page, with a light and a dark form. Use a built-in palette, such as
/// <see cref="Cobalt"/>, or name your own by the <c>data-tb-palette</c> value its CSS rule matches.</summary>
public sealed record Palette
{
    /// <summary>A palette named by the <c>data-tb-palette</c> value its CSS rule matches, such as <c>"forest"</c> for
    /// <c>[data-tb-palette="forest"]</c>.</summary>
    /// <exception cref="ArgumentException">The name is empty or white space.</exception>
    public Palette(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>The <c>data-tb-palette</c> value that selects the palette.</summary>
    public string Name { get; }

    /// <summary>The colors to build the palette from. When they're set on a palette in
    /// <see cref="TrailblazorOptions.Theme"/>, <see cref="TbThemeHead"/> writes the palette's CSS, so the app needs
    /// none of its own; <see cref="TbPaletteStyle"/> writes it for any other palette.</summary>
    public PaletteSeeds? Seeds { get; init; }

    /// <summary>Each pair of the palette's colors that's hard to read, in light and dark mode: text under 4.5:1
    /// against its background, and the strong border, the primary, the focus ring or a chart color under 3:1. These are
    /// the pairs <see cref="TbThemeHead"/> warns about. Call it to check a palette the head doesn't write, such as one a
    /// customer chose.</summary>
    /// <exception cref="InvalidOperationException">The palette has no <see cref="Seeds"/>.</exception>
    /// <exception cref="ArgumentException">The seeds give more <see cref="PaletteSeeds.ChartDark"/> colors than
    /// <see cref="PaletteSeeds.Chart"/> ones.</exception>
    public IReadOnlyList<ContrastProblem> CheckContrast() => Seeds is null
        ? throw new InvalidOperationException($"Palette {Name} has no seeds to check.")
        : [.. SeededPalette.Build(this).ContrastProblems()];

    /// <summary>The palette's CSS: a rule for its <c>data-tb-palette</c> name, with each color's light and dark value,
    /// in Trailblazor's palette layer. It's the CSS <see cref="TbThemeHead"/> and <see cref="TbPaletteStyle"/> write.
    /// Save it to a stylesheet of your own, such as a standalone WebAssembly app's, to color the page from its first
    /// paint.</summary>
    /// <exception cref="InvalidOperationException">The palette has no <see cref="Seeds"/>.</exception>
    /// <exception cref="ArgumentException">The seeds give more <see cref="PaletteSeeds.ChartDark"/> colors than
    /// <see cref="PaletteSeeds.Chart"/> ones.</exception>
    public string ToCss() => Seeds is null
        ? throw new InvalidOperationException($"Palette {Name} has no seeds to write CSS from.")
        : SeededPalette.Build(this).ToCss();

    /// <summary>Near-monochrome grays with ink-colored primary actions and a blue secondary. The default.</summary>
    public static Palette Graphite { get; } = new("graphite");

    /// <summary>Cool grays with blue primary actions and a rose secondary.</summary>
    public static Palette Cobalt { get; } = new("cobalt");

    /// <summary>Blue-tinted grays with slate ink for primary actions and a teal secondary.</summary>
    public static Palette Slate { get; } = new("slate");

    /// <summary>Warm, earthy grays on a warm off-white, with brown-black ink for primary actions and a moss green
    /// secondary.</summary>
    public static Palette Sand { get; } = new("sand");

    /// <summary>Cool grays with deep indigo and a fuchsia secondary.</summary>
    public static Palette Indigo { get; } = new("indigo");

    /// <summary>Lilac-tinted grays with violet and a moss green secondary.</summary>
    public static Palette Violet { get; } = new("violet");

    /// <summary>Lilac-tinted grays with a dusky, muted purple and a teal secondary.</summary>
    public static Palette Plum { get; } = new("plum");

    /// <summary>Lilac-tinted grays with a vivid, saturated fuchsia and a violet secondary.</summary>
    public static Palette Fuchsia { get; } = new("fuchsia");

    /// <summary>Warm grays with rose pink and a plum secondary.</summary>
    public static Palette Rose { get; } = new("rose");

    /// <summary>Warm, earthy grays on a warm off-white, with a muted terracotta and an indigo secondary.</summary>
    public static Palette Clay { get; } = new("clay");

    /// <summary>Green-tinted grays with an earthy olive green and a terracotta secondary.</summary>
    public static Palette Moss { get; } = new("moss");

    /// <summary>Green-tinted grays with teal and an indigo secondary.</summary>
    public static Palette Teal { get; } = new("teal");

    /// <summary>Every built-in palette, starting with the default.</summary>
    public static IReadOnlyList<Palette> BuiltIn { get; } =
        [Graphite, Cobalt, Slate, Sand, Indigo, Violet, Plum, Fuchsia, Rose, Clay, Moss, Teal];

    /// <summary>The palette's <see cref="Name"/>.</summary>
    public override string ToString() => Name;
}
