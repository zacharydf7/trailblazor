namespace Trailblazor;

/// <summary>The few colors a palette is built from, so an app needs no palette CSS of its own. Each is a hex color,
/// such as <c>"#1F5FAD"</c>, or an <c>oklch()</c> color. Set them on a <see cref="Palette"/>'s
/// <see cref="Palette.Seeds"/>, and <see cref="TbThemeHead"/> writes the palette's CSS.</summary>
public sealed record PaletteSeeds
{
    private readonly string _primary = "";
    private readonly string? _primaryDark;
    private readonly string? _secondary;
    private readonly string? _secondaryDark;
    private readonly string? _neutral;
    private readonly string? _success;
    private readonly string? _successDark;
    private readonly string? _warning;
    private readonly string? _warningDark;
    private readonly string? _danger;
    private readonly string? _dangerDark;
    private readonly string? _info;
    private readonly string? _infoDark;
    private readonly IReadOnlyList<string>? _chart;
    private readonly IReadOnlyList<string>? _chartDark;

    /// <summary>The primary color in light mode, for main actions, selection and focus. Required.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public required string Primary { get => _primary; init => _primary = Checked(value)!; }

    /// <summary>The primary color in dark mode. Defaults to a lighter form of <see cref="Primary"/>.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? PrimaryDark { get => _primaryDark; init => _primaryDark = Checked(value); }

    /// <summary>The secondary color in light mode, for <see cref="Tone.Secondary"/>. Defaults to the stylesheet's
    /// secondary.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? Secondary { get => _secondary; init => _secondary = Checked(value); }

    /// <summary>The secondary color in dark mode. Defaults to a lighter form of <see cref="Secondary"/>, or the
    /// stylesheet's dark secondary when <see cref="Secondary"/> isn't set.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? SecondaryDark { get => _secondaryDark; init => _secondaryDark = Checked(value); }

    /// <summary>The color the grays are tinted from: their hue, and how strongly they lean toward it. The backgrounds,
    /// text, borders and neutral tone follow from it in both modes. Defaults to the stylesheet's cool gray.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? Neutral { get => _neutral; init => _neutral = Checked(value); }

    /// <summary>The color of success in light mode, such as a step done or a check passed, for
    /// <see cref="Tone.Success"/>. Defaults to the stylesheet's green.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? Success { get => _success; init => _success = Checked(value); }

    /// <summary>The success color in dark mode. Defaults to a lighter form of <see cref="Success"/>, or the
    /// stylesheet's dark success color when <see cref="Success"/> isn't set.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? SuccessDark { get => _successDark; init => _successDark = Checked(value); }

    /// <summary>The color of a warning in light mode, such as something due soon, for <see cref="Tone.Warning"/>.
    /// Defaults to the stylesheet's amber. Choose a light color that takes dark text, as amber does.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? Warning { get => _warning; init => _warning = Checked(value); }

    /// <summary>The warning color in dark mode. Defaults to <see cref="Warning"/>, which takes dark text in both
    /// modes, or the stylesheet's amber when <see cref="Warning"/> isn't set.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? WarningDark { get => _warningDark; init => _warningDark = Checked(value); }

    /// <summary>The color of danger in light mode, such as an error or an action that deletes, for
    /// <see cref="Tone.Danger"/>. Defaults to the stylesheet's red.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? Danger { get => _danger; init => _danger = Checked(value); }

    /// <summary>The danger color in dark mode. Defaults to a lighter form of <see cref="Danger"/>, or the
    /// stylesheet's dark danger color when <see cref="Danger"/> isn't set.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? DangerDark { get => _dangerDark; init => _dangerDark = Checked(value); }

    /// <summary>The color of information in light mode, such as a tip or a notice, for <see cref="Tone.Info"/>.
    /// Defaults to the stylesheet's sky blue.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? Info { get => _info; init => _info = Checked(value); }

    /// <summary>The info color in dark mode. Defaults to a lighter form of <see cref="Info"/>, or the stylesheet's
    /// dark info color when <see cref="Info"/> isn't set.</summary>
    /// <exception cref="ArgumentException">The value isn't a hex or <c>oklch()</c> color.</exception>
    public string? InfoDark { get => _infoDark; init => _infoDark = Checked(value); }

    /// <summary>The light-mode colors of a chart's series, in order: up to eight, for
    /// <c>--tb-chart-series-1</c> to <c>--tb-chart-series-8</c>. A series past the list keeps the stylesheet's color.
    /// Give each 3:1 contrast against the background and the surface. Defaults to the stylesheet's eight.</summary>
    /// <exception cref="ArgumentException">There are more than eight, or one isn't a hex or <c>oklch()</c>
    /// color.</exception>
    public IReadOnlyList<string>? Chart { get => _chart; init => _chart = CheckedList(value); }

    /// <summary>The chart's series colors in dark mode, in the same order as <see cref="Chart"/>. A color left out is
    /// a lighter form of the light one. Giving more colors than <see cref="Chart"/> throws an
    /// <see cref="ArgumentException"/> when <see cref="TbThemeHead"/> builds the palette.</summary>
    /// <exception cref="ArgumentException">There are more than eight, or one isn't a hex or <c>oklch()</c>
    /// color.</exception>
    public IReadOnlyList<string>? ChartDark { get => _chartDark; init => _chartDark = CheckedList(value); }

    /// <summary>Whether the other seeds have the same colors, with the chart colors in the same order.</summary>
    public bool Equals(PaletteSeeds? other) => other is not null && _primary == other._primary
        && _primaryDark == other._primaryDark && _secondary == other._secondary
        && _secondaryDark == other._secondaryDark && _neutral == other._neutral && _success == other._success
        && _successDark == other._successDark && _warning == other._warning && _warningDark == other._warningDark
        && _danger == other._danger && _dangerDark == other._dangerDark && _info == other._info
        && _infoDark == other._infoDark && Same(_chart, other._chart) && Same(_chartDark, other._chartDark);

    /// <summary>A hash code that equal seeds share.</summary>
    public override int GetHashCode() => HashCode.Combine(_primary, _primaryDark, _secondary, _neutral, _success,
        _danger, _info, HashCode.Combine(_warning, _chart?.Count, _chartDark?.Count));

    private static bool Same(IReadOnlyList<string>? one, IReadOnlyList<string>? other) =>
        one is null ? other is null : other is not null && one.SequenceEqual(other);

    private static IReadOnlyList<string>? CheckedList(IReadOnlyList<string>? values,
        [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        if (values?.Count > 8)
        {
            throw new ArgumentException($"{name} takes up to eight colors, one for each series color, not "
                + $"{values.Count}.", name);
        }

        foreach (var value in values ?? [])
        {
            Checked(value ?? "", name);
        }

        return values is null ? null : [.. values];
    }

    private static string? Checked(string? value, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        if (value is not null && !OklchColor.TryParse(value, out _))
        {
            throw new ArgumentException($"{name} must be a hex color, such as \"#1F5FAD\", or an oklch() color, "
                + $"such as \"oklch(0.52 0.17 260)\", not \"{value}\".", name);
        }

        return value;
    }
}
