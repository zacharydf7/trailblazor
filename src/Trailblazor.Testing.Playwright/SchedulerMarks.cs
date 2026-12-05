using System.Globalization;

namespace Trailblazor.Testing.Playwright;

// What the scheduler's markup says, read the same way by both testing packages.
internal static class SchedulerMarks
{
    // Each event's first piece: one that runs past midnight, or in the month view into the next week, shows again
    // there as continuing, and a month day's "+N more" list, or the agenda's later days, repeat events as copies.
    public const string Starts = "[data-part=event]:not(.tb-scheduler__event--continues):not([data-copy])";

    // The dates shown: the day columns' headers, or the month's days.
    public const string Days = "[role=columnheader][data-date], [data-part=day]";

    // The dates of the period itself, without the shaded days of the months either side of the month view's.
    public const string Period = "[role=columnheader][data-date], [data-part=day]:not(.tb-scheduler__cell--outside)";

    public const string NoTimesInMonth = "The month view selects whole days; use SelectAllDayAsync.";

    public const string NothingInAgenda = "The agenda view selects nothing; show another view first.";

    public const string DaysInMonth = "The month view moves events by whole days; pass a DateOnly.";

    public const string AllDayByDays = "An all-day event moves by whole days; pass a DateOnly.";

    public const string NoMovesInAgenda = "The agenda view moves nothing; show another view first.";

    public const string NoResizeInMonth = "Only the day, week and work week views resize events.";

    public static string CantMove(string text) =>
        $"\"{text}\" can't move: the scheduler has no OnMove, or its ItemMovable leaves this event out.";

    public static string CantResize(string text) =>
        $"\"{text}\" can't be resized: it lasts all day, or the scheduler's Resizable is off.";

    public static string NotShown(DateOnly date) => $"{date:yyyy-MM-dd} isn't shown. Keys and drags move an event only "
        + "within the days shown; \"Change time…\" in its menu moves it to any date.";

    public static string Unchanged(string text) => $"\"{text}\" is already there.";

    public static string StartsBefore(string text) => $"\"{text}\" starts before the days shown, so keys and drags "
        + "can't place it on a date. Use \"Change time…\" in its menu.";

    // The agenda, whose data-dates lists all seven days, since only the days with events show.
    public const string Agenda = "[data-part=agenda]";

    public static SchedulerView Parse(string? mark) => mark switch
    {
        "day" => SchedulerView.Day,
        "work-week" => SchedulerView.WorkWeek,
        "month" => SchedulerView.Month,
        "agenda" => SchedulerView.Agenda,
        _ => SchedulerView.Week,
    };

    public static string Mark(SchedulerView view) => view switch
    {
        SchedulerView.Day => "day",
        SchedulerView.WorkWeek => "work-week",
        SchedulerView.Month => "month",
        SchedulerView.Agenda => "agenda",
        _ => "week",
    };

    public static DateOnly Date(string? iso) => DateOnly.ParseExact(iso!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static IReadOnlyList<DateOnly> Dates(string? isos) => [.. isos!.Split(' ').Select(Date)];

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

    // The slot that holds a wall time, in a day of this many slots.
    public static int Slot(DateTime time, int slots) =>
        (int)((time - time.Date).Ticks / (TimeSpan.TicksPerDay / slots));

    // How many slots an event's end moves to reach the slot that holds end, from the slot that holds its end now, both
    // counted from the start of the day it starts on.
    public static int Grow(DateOnly start, int endSlot, DateTime end, int slots) =>
        (DateOnly.FromDateTime(end).DayNumber - start.DayNumber) * slots + Slot(end, slots) - endSlot;
}
