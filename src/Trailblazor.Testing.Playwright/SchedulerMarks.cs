using System.Globalization;

namespace Trailblazor.Testing.Playwright;

// What the scheduler's markup says, read the same way by both testing packages.
internal static class SchedulerMarks
{
    // Each event's first piece: one that runs past midnight, or in the month view into the next week, shows again
    // there as continuing, and a month day's "+N more" list, or the agenda's later days, repeat events as copies.
    public const string Starts = "[data-part=event]:not(.tb-scheduler__event--continues):not([data-copy])";

    // The dates shown: the day columns' headers, a date for each resource's column with resource columns, or the
    // month's days. The timeline writes its period on the grid, since it draws only the days in view.
    public const string Days = "[role=columnheader][data-date], [data-part=day]";

    // The resources' headers: the timeline's rows, or with resource columns each day's columns.
    public const string Resources = "[data-part=resource]";

    // The dates of the period itself, without the shaded days of the months either side of the month view's.
    public const string Period = "[role=columnheader][data-date], [data-part=day]:not(.tb-scheduler__cell--outside)";

    public const string NoTimesInMonth = "The month view selects whole days; use SelectAllDayAsync.";

    public const string NothingInAgenda = "The agenda view selects nothing; show another view first.";

    public const string NoAllDayInTimeline = "The timeline has no all-day cells; select its slots with SelectAsync.";

    public const string ResourceNeeded = "This view shows resources; name one with SelectAsync(start, end, resource).";

    public const string AllDayResourceNeeded =
        "This view shows resources; name one with SelectAllDayAsync(date, resource).";

    public const string DaysInMonth = "The month view moves events by whole days; pass a DateOnly.";

    public const string AllDayByDays = "An all-day event moves by whole days; pass a DateOnly.";

    public const string NoMovesInAgenda = "The agenda view moves nothing; show another view first.";

    public const string NoResizeInMonth = "Only the day, week, work week and timeline views resize events.";

    public const string NoResources = "Only the timeline, and the day, week and work week views with ResourceColumns, "
        + "show resources.";

    public static string NoResource(string name) => $"No resource drawn is named \"{name}\". The timeline draws only "
        + "the rows near the view; scroll the row into view first.";

    // No event matches. When the match names a start, the message says when the events with its text do start.
    public static string NotFound(SchedulerEventMatch match, IEnumerable<SchedulerEventInfo> sameText) =>
        $"No event shown {match}.{StartTimes(sameText)}";

    // No event matches in the timeline. With a data provider, the helpers searched this many rows from the top, loading
    // their events, fewer than all of them when a load didn't finish.
    public static string NotDrawn(SchedulerEventMatch match, IEnumerable<SchedulerEventInfo> sameText, int rows,
        int? searched) => searched switch
        {
            null => NotFound(match, sameText),
            var count when count >= rows => $"No event {match} in any of the timeline's {rows} rows, with each row's "
                + $"events loaded from its DataProvider.{StartTimes(sameText)}",
            0 => $"No event {match}: the DataProvider didn't load the timeline's first rows within 5 seconds.",
            var count => $"No event {match} in the first {count} of the timeline's {rows} rows; the DataProvider "
                + $"didn't load the next rows within 5 seconds.{StartTimes(sameText)}",
        };

    // The first ten starts, in order.
    private static string StartTimes(IEnumerable<SchedulerEventInfo> events)
    {
        var starts = events.OrderBy(item => item.Start).Select(item => item.AllDay
            ? $"{Iso(DateOnly.FromDateTime(item.Start))} (all day)" : Iso(item.Start)).Distinct().ToList();
        return starts.Count == 0 ? "" : $" Events with that text start {string.Join(", ", starts.Take(10))}"
            + (starts.Count > 10 ? $" and {starts.Count - 10} more." : ".");
    }

    public static string CantMove(string text) =>
        $"\"{text}\" can't move: the scheduler has no OnMove, or its ItemMovable leaves this event out.";

    public static string CantResize(string text) =>
        $"\"{text}\" can't be resized: it lasts all day, or the scheduler's Resizable is off.";

    public static string NeverShown(DateOnly date) => $"{date:yyyy-MM-dd} never shows in this view: the scheduler's "
        + "WorkDays leaves it out of the work week.";

    public static string NotShown(DateOnly date) => $"{date:yyyy-MM-dd} isn't shown. Keys and drags move an event only "
        + "within the days shown; \"Change time…\" in its menu moves it to any date.";

    // The error for slots outside the hours shown, or null when they're shown or the view leaves none out.
    public static string? OutsideHours(int first, int last, string? firstShown, string? lastShown) =>
        firstShown is null || lastShown is null || (first >= int.Parse(firstShown, CultureInfo.InvariantCulture)
            && last <= int.Parse(lastShown, CultureInfo.InvariantCulture)) ? null
            : "That time isn't shown: the scheduler's DayStart and DayEnd leave it out. Keys and drags only start "
                + "an event within the hours shown, and in the timeline only resize it to end within them; \"Change "
                + "time…\" in its menu moves it to any time.";

    public static string Unchanged(string text) => $"\"{text}\" is already there.";

    public static string ScopeNeeded(string text) => $"\"{text}\" repeats, so moving it asks which events "
        + "of the series to change; pass a RecurrenceScope.";

    public static string NotRecurring(string text) => $"\"{text}\" doesn't repeat, so moving it doesn't ask "
        + "which events to change; leave out the RecurrenceScope.";

    public const string NotAsked = "The scheduler didn't ask which events of the series to change.";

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
        "timeline" => SchedulerView.Timeline,
        _ => SchedulerView.Week,
    };

    public static string Mark(SchedulerView view) => view switch
    {
        SchedulerView.Day => "day",
        SchedulerView.WorkWeek => "work-week",
        SchedulerView.Month => "month",
        SchedulerView.Agenda => "agenda",
        SchedulerView.Timeline => "timeline",
        _ => "week",
    };

    public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // With its seconds only when there are any, so a match that misses by seconds shows why.
    public static string Iso(DateTime time) =>
        time.ToString(time.Second == 0 ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    // An event by its text and its data-when: its start and end, as dates alone when it lasts all day.
    public static SchedulerEventInfo Info(string text, string when)
    {
        var times = when.Split('/').Select(time => DateTime.Parse(time, CultureInfo.InvariantCulture)).ToArray();
        return new(text, times[0], times[1], !when.Contains('T'));
    }

    public static DateOnly Date(string? iso) => DateOnly.ParseExact(iso!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static IReadOnlyList<DateOnly> Dates(string? isos) => [.. isos!.Split(' ').Select(Date)];

    // The timeline's days, from the first day and how many it shows, as its grid writes them.
    public static IReadOnlyList<DateOnly> TimelineDays(string? first, string? days) =>
        [.. Enumerable.Range(0, int.Parse(days!, CultureInfo.InvariantCulture)).Select(Date(first).AddDays)];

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

    // The last slot an event covers when its end moves to the slot that holds end: that slot when it ends inside one,
    // or the one before when it ends as a slot starts. An end at midnight covers the last slot of the day before.
    public static int LastSlot(DateTime end, int slots, bool endsInside) =>
        endsInside ? Slot(end, slots) : (Slot(end, slots) + slots - 1) % slots;

    // How many slots an event's end moves to reach the slot that holds end, from the slot that holds its end now, both
    // counted from the start of the day it starts on.
    public static int Grow(DateOnly start, int endSlot, DateTime end, int slots) =>
        (DateOnly.FromDateTime(end).DayNumber - start.DayNumber) * slots + Slot(end, slots) - endSlot;
}
