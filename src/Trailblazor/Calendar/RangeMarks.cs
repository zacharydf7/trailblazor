using System.Globalization;

namespace Trailblazor;

// How a calendar marks and picks a range, shared by the date range picker's calendar and the range calendar. While only
// the start is picked (the anchor), it alone is marked, and the next pick ends the range, unless it comes before the
// start, which starts the range again there.
internal readonly record struct RangeMarks(DateOnly? Anchor, DateOnly? Start, DateOnly? End, int? MinDays, int? MaxDays)
{
    public static void ThrowUnlessLengthsFit(string component, int? minDays, int? maxDays)
    {
        if (minDays < 1 || maxDays < 1 || minDays > maxDays)
        {
            const string min = nameof(TbRangeCalendar<DateOnly>.MinDays);
            const string max = nameof(TbRangeCalendar<DateOnly>.MaxDays);
            throw new InvalidOperationException(
                $"{component}'s {min} and {max} must be at least 1, with {min} no more than {max}.");
        }
    }

    public bool IsSelected(DateOnly date) => Spans(date, day => day);

    // Whether the range, or the start alone while the end waits, covers the cell; unit gives the cell a date falls in.
    public bool Spans(DateOnly cell, Func<DateOnly, DateOnly> unit)
    {
        var (from, to) = Anchor is not null ? (Anchor, Anchor) : (Start ?? End, End ?? Start);
        return from is { } first && to is { } last && unit(first) <= cell && cell <= unit(last);
    }

    public bool IsStart(DateOnly date) => date == (Anchor ?? Start);

    public bool IsEnd(DateOnly date) => Anchor is null && date == End;

    public bool IsBetween(DateOnly date) => IsSelected(date) && !IsStart(date) && !IsEnd(date);

    // The start itself isn't marked unavailable, so it keeps its start name; Refuses still ignores picking it again.
    public bool OutsideLength(DateOnly date) => Anchor is { } start && date > start && !Fits(start, date);

    // A pick that would end the range at a length the limits rule out.
    public bool Refuses(DateOnly day) => Anchor is { } start && day >= start && !Fits(start, day);

    public bool Starts(DateOnly day) => Anchor is not { } start || day < start;

    public bool Fits(DateOnly start, DateOnly end) =>
        Days(start, end) >= (MinDays ?? 1) && Days(start, end) <= (MaxDays ?? int.MaxValue);

    // What's wrong with the range between two dates that can each be chosen, in the field's words.
    public string? Error(DateOnly? start, DateOnly? end, string endBeforeStart, string tooShort, string tooLong)
    {
        if (start is not { } from || end is not { } to)
        {
            return null;
        }

        return from > to ? endBeforeStart : Fits(from, to) ? null : Days(from, to) < MinDays ? tooShort : tooLong;
    }

    public static int Days(DateOnly start, DateOnly end) => end.DayNumber - start.DayNumber + 1;

    // The ends name which end they are, and the days between say they're in it, since focus is on the button and
    // aria-selected on its cell.
    public string DayName(DateOnly date, CultureInfo culture, string startLabel, string endLabel, string inRangeLabel)
    {
        var name = CalendarDates.DayName(date, culture);
        name = IsStart(date) ? $"{name}, {startLabel}" : name;
        name = IsEnd(date) ? $"{name}, {endLabel}" : name;
        return IsBetween(date) ? $"{name}, {inRangeLabel}" : name;
    }

    // What is said once the start is picked: to choose the end, and the limits on the length.
    public string StartedText(string chooseEnd, string tooShort, string tooLong) => string.Join(" ",
        new[] { chooseEnd, MinDays is null ? null : tooShort, MaxDays is null ? null : tooLong }.OfType<string>());

    public static string ChosenText(CultureInfo culture, string chosen, DateOnly start, DateOnly end) =>
        string.Format(culture, chosen, start.ToString("D", culture), end.ToString("D", culture));
}
