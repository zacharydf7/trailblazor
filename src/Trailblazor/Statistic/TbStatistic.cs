using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A headline number for a dashboard: a label, a value, and an optional change against an earlier period
/// with an arrow, which screen readers hear in words, as in "up 12% from last month". It renders a description list
/// with no script.</summary>
public partial class TbStatistic
{
    // Group separators and up to two decimals, as in 12,450.5, in the value's culture.
    private const string ValueFormat = "#,0.##";

    // A fraction shown as a percent with up to one decimal, as in 0.125 shown as 12.5%.
    private const string ChangeFormat = "0.#%";

    /// <summary>What the value is, such as "Revenue". Shown above the value, it names it for screen readers.
    /// Required.</summary>
    [Parameter, EditorRequired]
    public string? Label { get; set; }

    /// <summary>The number shown. Null, or a value that isn't finite, shows a dash, as before the first data
    /// arrives.</summary>
    [Parameter]
    public double? Value { get; set; }

    /// <summary>A .NET number format for <see cref="Value"/>, such as <c>"C0"</c> for whole dollars or <c>"N1"</c>,
    /// applied in <see cref="Culture"/>. Without it the value shows with group separators and up to two decimals, as
    /// in 12,450.5.</summary>
    [Parameter]
    public string? Format { get; set; }

    /// <summary>The value's text, shown in place of <see cref="Value"/> for a value that a number format can't
    /// write, such as "3 min 12 s".</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The culture that <see cref="Format"/> and <see cref="DeltaFormat"/> write numbers in, such as one
    /// whose currency is the store's. Defaults to the current culture.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>Content before the value, such as an icon or a sign that the value's format doesn't give.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the value, such as a unit: "ms" or "/ 5".</summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>The change against an earlier period, shown under the value with an arrow up or down and written
    /// with <see cref="DeltaFormat"/>. That defaults to a percent (<c>"0.#%"</c>), so pass a fraction such as 0.12 for
    /// 12%, or set a format such as <c>"N0"</c> for a change in the value's own units. A negative change shows
    /// without its sign, since the arrow points down. Null, or a value that isn't finite, shows no change line.
    /// </summary>
    [Parameter]
    public double? Delta { get; set; }

    /// <summary>The .NET number format <see cref="Delta"/> is written with, applied in <see cref="Culture"/>.
    /// Defaults to <c>"0.#%"</c>, a percent with up to one decimal, so a <see cref="Delta"/> of 0.125 shows as 12.5%.
    /// Set one such as <c>"N0"</c> for a change in the value's own units, so a change of 12 shows as 12, not 1200%. A
    /// change that this format writes as zero shows as no change. Plus signs in the format, outside quoted text, are
    /// left out, since the arrow shows the direction; an exponent's sign, as in <c>"0.0E+0"</c>, stays.</summary>
    [Parameter]
    public string? DeltaFormat { get; set; }

    /// <summary>What the change is measured against, such as "from last month", shown after it and read where the
    /// words for the change place it.</summary>
    [Parameter]
    public string? DeltaLabel { get; set; }

    /// <summary>Whether a rise is good news, which colors it in the success tone and a fall in the danger tone. Turn
    /// it off for a value people want lower, such as costs or errors, to swap them. Defaults to true.</summary>
    [Parameter]
    public bool HigherIsBetter { get; set; } = true;

    /// <summary>A tone for the change in place of the one <see cref="HigherIsBetter"/> gives, such as
    /// <see cref="Trailblazor.Tone.Neutral"/> for a change that is neither good nor bad. No change is neutral unless
    /// this is set.</summary>
    [Parameter]
    public Tone? DeltaTone { get; set; }

    /// <summary>A picture of how the value got here, under the change, such as a <see cref="TbSparkline{TValue}"/>.
    /// </summary>
    [Parameter]
    public RenderFragment? Trend { get; set; }

    /// <summary>Shows skeletons in place of the value, the change and <see cref="Trend"/> while the data loads,
    /// keeping the statistic's height. The label stays, and the statistic is marked busy.</summary>
    [Parameter]
    public bool Loading { get; set; }

    /// <summary>The words the statistic says to screen readers.</summary>
    [Parameter]
    public StatisticLabels Labels { get; set; } = new();

    /// <summary>A label this statistic's use is counted under, such as <c>"monthly-revenue"</c>, so the app can count
    /// how often people see it through the <c>Trailblazor</c> meter. Controls that share a label count together; a
    /// control without one isn't counted. It names what the control shows, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    private CultureInfo ShownCulture => Culture ?? CultureInfo.CurrentCulture;

    private string? ShownValue => !string.IsNullOrWhiteSpace(Text) ? Text
        : Value is { } value && double.IsFinite(value) ? value.ToString(Format ?? ValueFormat, ShownCulture) : null;

    // A change to show, or, while loading, a line kept for one.
    private bool HasDelta => Delta is { } delta && double.IsFinite(delta);

    // The change as it shows: which way it went, its tone, its text without a sign, and what screen readers hear.
    private sealed record Change(string Direction, Tone Tone, Icon? Arrow, string Text, string Spoken);

    private Change? ShownChange()
    {
        if (!HasDelta)
        {
            return null;
        }

        var delta = Delta.GetValueOrDefault();
        var format = Unsigned(DeltaFormat ?? ChangeFormat);
        var text = Math.Abs(delta).ToString(format, ShownCulture);
        // A change too small for its format, such as 0.0004 as a percent, would show as an arrow beside 0%.
        var direction = text == 0d.ToString(format, ShownCulture) ? 0 : Math.Sign(delta);
        var words = direction switch
        {
            > 0 => Labels.Up ?? Localizer[TbStrings.StatisticUp],
            < 0 => Labels.Down ?? Localizer[TbStrings.StatisticDown],
            _ => Labels.NoChange ?? Localizer[TbStrings.StatisticNoChange],
        };
        var tone = DeltaTone ?? (direction == 0 ? Tone.Neutral
            : direction > 0 == HigherIsBetter ? Tone.Success : Tone.Danger);
        return new(direction switch { > 0 => "up", < 0 => "down", _ => "none" }, tone,
            direction switch { > 0 => BuiltInIcons.ArrowUp, < 0 => BuiltInIcons.ArrowDown, _ => null }, text,
            string.Format(CultureInfo.CurrentCulture, words, text, DeltaLabel ?? "").Trim());
    }

    // The format without the plus signs it writes, keeping quoted text and an exponent's sign, as in "0.0E+0".
    private static string Unsigned(string format)
    {
        var unsigned = new StringBuilder(format.Length);
        char? quote = null;
        for (var index = 0; index < format.Length; index++)
        {
            var next = format[index];
            if (quote is not null)
            {
                quote = next == quote ? null : quote;
                unsigned.Append(next);
            }
            else if (next is '\'' or '"')
            {
                quote = next;
                unsigned.Append(next);
            }
            else if (next == '\\' && index + 1 < format.Length)
            {
                if (format[++index] != '+')
                {
                    unsigned.Append(next).Append(format[index]);
                }
            }
            else if (next != '+' || index > 0 && format[index - 1] is 'E' or 'e')
            {
                unsigned.Append(next);
            }
        }

        return unsigned.ToString();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException($"{nameof(TbStatistic)} needs a {nameof(Label)}.");
        }
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender) => Telemetry.Rendered(TelemetryName);
}
