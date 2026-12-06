using System.Globalization;

namespace Trailblazor;

/// <summary>A weekday in a <see cref="Recurrence"/>'s <c>BYDAY</c>: every one of them, such as <c>MO</c> for every
/// Monday, or one by its place in the month or year, such as <c>1MO</c> for the first Monday or <c>-1FR</c> for the
/// last Friday.</summary>
public readonly record struct RecurrenceDay
{
    internal static readonly string[] Codes = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"];

    /// <summary>Makes a weekday for <c>BYDAY</c>.</summary>
    /// <param name="day">The weekday.</param>
    /// <param name="ordinal">0 for every such weekday, or its place: 1 for the first, 2 for the second, -1 for the
    /// last, from -53 to 53. A monthly rule counts it in the month, and a yearly rule in the year, or in the month when
    /// it has <c>BYMONTH</c>.</param>
    public RecurrenceDay(DayOfWeek day, int ordinal = 0)
    {
        if (!Enum.IsDefined(day))
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "Give a day from Sunday to Saturday.");
        }

        if (ordinal is < -53 or > 53)
        {
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, "A BYDAY ordinal runs from -53 to 53.");
        }

        Day = day;
        Ordinal = ordinal;
    }

    /// <summary>The weekday.</summary>
    public DayOfWeek Day { get; }

    /// <summary>0 for every such weekday, or its place in the month or year: 1 for the first, -1 for the
    /// last.</summary>
    public int Ordinal { get; }

    /// <summary>Writes the weekday as <c>BYDAY</c> does, such as <c>MO</c>, <c>2TU</c> or <c>-1FR</c>.</summary>
    public override string ToString() =>
        (Ordinal == 0 ? "" : Ordinal.ToString(CultureInfo.InvariantCulture)) + Codes[(int)Day];
}
