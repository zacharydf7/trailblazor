using System.Text.RegularExpressions;
using System.Web;

namespace Trailblazor.Docs.Shared;

/// <summary>A seed color the theme studio sets: its key in the studio's link, its field's label and the
/// <see cref="PaletteSeeds"/> property it sets.</summary>
public sealed record StudioSeed(string Key, string Label, string Property);

/// <summary>A choice of corners or font in the theme studio: its key in the link, its name and the tokens it sets, none
/// for the stylesheet's own.</summary>
public sealed record StudioChoice(string Key, string Name, IReadOnlyList<string> Tokens);

/// <summary>What the theme studio has chosen: read from its link, written back to it, and exported as C# and
/// CSS.</summary>
public sealed partial class StudioTheme
{
    public const string DefaultPrimary = "#1f5fad";
    public const string DefaultCorners = "default";
    public const string DefaultFont = "system";

    private const string CornersKey = "ra";
    private const string FontKey = "fo";
    private const string DensityKey = "de";

    private readonly Dictionary<string, string> _colors = new() { [Primary.Key] = DefaultPrimary };

    public static StudioSeed Primary { get; } = new("pr", "Primary", nameof(PaletteSeeds.Primary));
    public static StudioSeed PrimaryDark { get; } = new("prd", "Dark primary", nameof(PaletteSeeds.PrimaryDark));
    public static StudioSeed Secondary { get; } = new("se", "Secondary", nameof(PaletteSeeds.Secondary));
    public static StudioSeed SecondaryDark { get; } =
        new("sed", "Dark secondary", nameof(PaletteSeeds.SecondaryDark));
    public static StudioSeed Neutral { get; } = new("ne", "Neutral", nameof(PaletteSeeds.Neutral));
    public static StudioSeed Success { get; } = new("su", "Success", nameof(PaletteSeeds.Success));
    public static StudioSeed SuccessDark { get; } = new("sud", "Dark success", nameof(PaletteSeeds.SuccessDark));
    public static StudioSeed Warning { get; } = new("wa", "Warning", nameof(PaletteSeeds.Warning));
    public static StudioSeed WarningDark { get; } = new("wad", "Dark warning", nameof(PaletteSeeds.WarningDark));
    public static StudioSeed Danger { get; } = new("da", "Danger", nameof(PaletteSeeds.Danger));
    public static StudioSeed DangerDark { get; } = new("dad", "Dark danger", nameof(PaletteSeeds.DangerDark));
    public static StudioSeed Info { get; } = new("in", "Info", nameof(PaletteSeeds.Info));
    public static StudioSeed InfoDark { get; } = new("ind", "Dark info", nameof(PaletteSeeds.InfoDark));

    /// <summary>The seeds a row at a time: each role's light color, then its dark one.</summary>
    public static IReadOnlyList<IReadOnlyList<StudioSeed>> SeedRows { get; } =
    [
        [Primary, PrimaryDark], [Secondary, SecondaryDark], [Neutral], [Success, SuccessDark],
        [Warning, WarningDark], [Danger, DangerDark], [Info, InfoDark],
    ];

    public static IReadOnlyList<StudioChoice> CornerChoices { get; } =
    [
        new("square", "Square", Radii("0px", "0px", "0px", "0px")),
        new("small", "Small", Radii("2px", "3px", "4px", "6px")),
        new(DefaultCorners, "Default", []),
        new("large", "Large", Radii("8px", "12px", "16px", "24px")),
    ];

    public static IReadOnlyList<StudioChoice> FontChoices { get; } =
    [
        new(DefaultFont, "System", []),
        new("humanist", "Humanist",
            Font("Seravek, \"Gill Sans Nova\", Ubuntu, Calibri, \"DejaVu Sans\", source-sans-pro, sans-serif")),
        new("serif", "Serif", Font("Charter, \"Bitstream Charter\", \"Sitka Text\", Cambria, serif")),
        new("rounded", "Rounded", Font("ui-rounded, \"Hiragino Maru Gothic ProN\", Quicksand, Comfortaa, Manjari, "
            + "\"Arial Rounded MT\", \"Arial Rounded MT Bold\", Calibri, source-sans-pro, sans-serif")),
        new("mono", "Monospace", Font("ui-monospace, \"Cascadia Code\", \"Source Code Pro\", Menlo, Consolas, "
            + "\"DejaVu Sans Mono\", monospace")),
    ];

    public string Corners { get; set; } = DefaultCorners;

    public string FontFamily { get; set; } = DefaultFont;

    public Density Density { get; set; }

    public static IEnumerable<StudioSeed> Seeds => SeedRows.SelectMany(row => row);

    /// <summary>The corner and font tokens, for the preview's <c>style</c> and the exported CSS.</summary>
    public IEnumerable<string> Tokens =>
        Chosen(CornerChoices, Corners).Tokens.Concat(Chosen(FontChoices, FontFamily).Tokens);

    public string? Color(StudioSeed seed) => _colors.GetValueOrDefault(seed.Key);

    /// <summary>Sets a seed, or clears it to the stylesheet's; the primary, which a palette needs, goes back to the
    /// default.</summary>
    public void SetColor(StudioSeed seed, string? color)
    {
        if (color is not null || seed == Primary)
        {
            _colors[seed.Key] = color?.ToLowerInvariant() ?? DefaultPrimary;
        }
        else
        {
            _colors.Remove(seed.Key);
        }
    }

    /// <summary>The choices in a link's query, such as <c>?pr=b91c1c&amp;de=compact</c>. A value that isn't a hex
    /// color or a known choice is left out.</summary>
    public static StudioTheme FromQuery(string query)
    {
        var values = HttpUtility.ParseQueryString(query);
        var theme = new StudioTheme();
        foreach (var seed in Seeds.Where(seed => Hex().IsMatch(values[seed.Key] ?? "")))
        {
            theme.SetColor(seed, $"#{values[seed.Key]}");
        }

        theme.Corners = CornerChoices.FirstOrDefault(choice => choice.Key == values[CornersKey])?.Key ?? DefaultCorners;
        theme.FontFamily = FontChoices.FirstOrDefault(choice => choice.Key == values[FontKey])?.Key ?? DefaultFont;
        theme.Density = values[DensityKey] == "compact" ? Density.Compact : Density.Comfortable;
        return theme;
    }

    /// <summary>Every key of the link with its value, or null for one left at its default, so that
    /// <c>GetUriWithQueryParameters</c> drops it.</summary>
    public IReadOnlyDictionary<string, object?> Query()
    {
        var query = Seeds.ToDictionary(seed => seed.Key, seed => (object?)Color(seed)?.TrimStart('#'));
        query[CornersKey] = Corners == DefaultCorners ? null : Corners;
        query[FontKey] = FontFamily == DefaultFont ? null : FontFamily;
        query[DensityKey] = Density == Density.Compact ? "compact" : null;
        return query;
    }

    public PaletteSeeds ToSeeds() => new()
    {
        Primary = Color(Primary)!, PrimaryDark = Color(PrimaryDark), Secondary = Color(Secondary),
        SecondaryDark = Color(SecondaryDark), Neutral = Color(Neutral), Success = Color(Success),
        SuccessDark = Color(SuccessDark), Warning = Color(Warning), WarningDark = Color(WarningDark),
        Danger = Color(Danger), DangerDark = Color(DangerDark), Info = Color(Info), InfoDark = Color(InfoDark),
    };

    /// <summary>Program.cs code that sets the palette, with its seeds, and the density.</summary>
    public string CSharp(string palette)
    {
        var seeds = string.Concat(Seeds.Where(seed => Color(seed) is not null)
            .Select(seed => $"\n            {seed.Property} = \"{Color(seed)}\","));
        var density = Density == Density.Compact ? "\n    options.Theme.Density = Density.Compact;" : "";
        return $$"""
            builder.Services.AddTrailblazor(options =>
            {
                options.Theme.Palette = new Palette("{{palette}}")
                {
                    Seeds = new()
                    {{{seeds}}
                    },
                };{{density}}
            });
            """;
    }

    /// <summary>A <c>:root</c> rule with the corner and font tokens, or nothing when both are the
    /// stylesheet's.</summary>
    public string RootCss() => Tokens.Any()
        ? $":root {{{string.Concat(Tokens.Select(token => $"\n    {token};"))}\n}}\n" : "";

    private static StudioChoice Chosen(IReadOnlyList<StudioChoice> choices, string key) =>
        choices.Single(choice => choice.Key == key);

    private static string[] Radii(string small, string medium, string large, string extraLarge) =>
        [$"--tb-radius-sm: {small}", $"--tb-radius-md: {medium}", $"--tb-radius-lg: {large}",
            $"--tb-radius-xl: {extraLarge}"];

    private static string[] Font(string family) => [$"--tb-font-family: {family}"];

    [GeneratedRegex("^(?:[0-9a-fA-F]{3}){1,2}$")]
    private static partial Regex Hex();
}
