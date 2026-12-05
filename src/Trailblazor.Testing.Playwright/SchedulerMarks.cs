using System.Globalization;

namespace Trailblazor.Testing.Playwright;

// What the scheduler's markup says, read the same way by both testing packages.
internal static class SchedulerMarks
{
    // Each event's first piece: one that runs past midnight, or in the month view into the next week, shows again
    // there as continuing, and a month day's "+N more" list repeats the day's events as copies.
    public const string Starts = "[data-part=event]:not(.tb-scheduler__event--continues):not([data-copy])";

    // The dates shown: the day columns' headers, or the month's days.
    public const string Days = "[role=columnheader][data-date], [data-part=day]";

    // The dates of the period itself, without the shaded days of the months either side of the month view's.
    public const string Period = "[role=columnheader][data-date], [data-part=day]:not(.tb-scheduler__cell--outside)";

    public const string NoTimesInMonth = "The month view selects whole days; use SelectAllDayAsync.";

    public static SchedulerView Parse(string? mark) => mark switch
    {
        "day" => SchedulerView.Day,
        "work-week" => SchedulerView.WorkWeek,
        "month" => SchedulerView.Month,
        _ => SchedulerView.Week,
    };

    public static string Mark(SchedulerView view) => view switch
    {
        SchedulerView.Day => "day",
        SchedulerView.WorkWeek => "work-week",
        SchedulerView.Month => "month",
        _ => "week",
    };

    public static DateOnly Date(string? iso) => DateOnly.ParseExact(iso!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The first and last slot a time covers, in a day of this many slots.
    public static (int First, int Last) Slots(DateTime start, DateTime end, int slots)
    {
        var minutes = 24 * 60 / slots;
        var (from, to) = ((start - start.Date).TotalMinutes, (end - start.Date).TotalMinutes);
        if (to <= from || to > 24 * 60 || from % minutes != 0 || to % minutes != 0)
        {
            throw new ArgumentException($"A selection runs forward within one day on {minutes}-minute slot "
                + $"boundaries; {start:yyyy-MM-dd HH:mm} to {end:yyyy-MM-dd HH:mm} doesn't.");
        }

        return ((int)(from / minutes), (int)(to / minutes) - 1);
    }
}
