using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

/// <summary>Builds the rule a recurring event repeats by, as calendars' "Custom recurrence" forms do: daily, weekly on
/// chosen weekdays, monthly on a day or a weekday of the month (such as the third Tuesday) or yearly, every so many
/// days, weeks, months or years, ending never, after a number of times or on a date. Bind it with <c>@bind-Value</c>
/// to an RRULE string, such as <c>FREQ=WEEKLY;BYDAY=MO,WE</c>, which <see cref="Recurrence.Parse"/> reads; null is an
/// event that doesn't repeat.</summary>
public partial class TbRecurrenceEditor
{
    private const int MaxInterval = 999;
    private static readonly int[] Frequencies = [-1, 0, 1, 2, 3];
    private static readonly int[] Weeks = [1, 2, 3, 4, -1];
    private static readonly int[] MonthDays = [.. Enumerable.Range(1, 31), -1];

    private TbSelect<int>? _frequencyField;
    // The value last read or written, so a render that passes it back keeps the form's own state.
    private string? _written;
    private bool _read;
    private int _frequency = -1;
    private int _interval = 1;
    private IReadOnlyList<DayOfWeek> _weekdays = [];
    private MonthlyBy _monthlyBy;
    private int _monthDay = 1;
    private int _week = 1;
    private DayOfWeek _weekday;
    private RecurrenceEnd _end;
    private int _count = 10;
    private DateOnly? _until;
    // The end to write instead of the date shown, which may be empty or miss the exact time: the one read from the rule
    // until the user changes it, or the last one while the date is empty, so the series doesn't repeat forever.
    private DateTime? _keptUntil;
    private DayOfWeek _weekStart = DayOfWeek.Monday;
    private bool _unsupported;

    /// <summary>The date the series starts on; today when not set. It sets the choices a new rule starts with: its
    /// weekday for a weekly rule, its day of the month for a monthly one, and an end date three months later. When
    /// set, it's also the earliest end date allowed, and a form doesn't submit a rule that ends before it.</summary>
    [Parameter]
    public DateOnly? StartDate { get; set; }

    /// <summary>The series' zone. With it, the end date is written as the last moment of that day in the zone, in UTC,
    /// as RFC 5545 asks of a series in a time zone; without it, as a floating time.</summary>
    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    /// <summary>The culture that names the weekdays and writes the end date. Defaults to the current culture.
    /// </summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The day the weekday buttons start on, in place of the culture's.</summary>
    [Parameter]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>The words it shows and says. Each one left null uses the app's text.</summary>
    [Parameter]
    public RecurrenceEditorLabels Labels { get; set; } = new();

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    /// <summary>Focuses the choice of how often the event repeats.</summary>
    public override ValueTask FocusAsync(bool preventScroll = false) =>
        _frequencyField?.FocusAsync(preventScroll) ?? ValueTask.CompletedTask;

    private enum MonthlyBy
    {
        DayOfMonth,
        WeekdayOfMonth,
    }

    private enum RecurrenceEnd
    {
        Never,
        Count,
        Until,
    }

    // The group has no one control, so a link to it points at the group, which keeps an id it was given.
    private string GroupId => GivenId ?? FieldId;

    private protected override string ControlId => GroupId;

    private CultureInfo DateCulture => CalendarDates.Gregorian(Culture ?? CultureInfo.CurrentCulture, FirstDayOfWeek);

    private DateTimeFormatInfo Names => DateCulture.DateTimeFormat;

    private IEnumerable<DayOfWeek> WeekDays => CalendarDates.WeekDays(DateCulture).Select(day => (DayOfWeek)day);

    // The longest short day name, which sets how narrow the weekday buttons may get before they wrap; a CJK, kana or
    // Hangul character is about two characters wide.
    private string WeekdayStyle =>
        $"--_tb-weekday-chars: {Names.AbbreviatedDayNames.Max(name => name.Sum(c => c >= '\u2E80' ? 2 : 1))}";

    private DateOnly Start => StartDate ?? DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(Clock.GetUtcNow(), TimeZone ?? Clock.LocalTimeZone).DateTime);

    private TimeProvider Clock => Services.GetService<TimeProvider>() ?? TimeProvider.System;

    private string OnLabel => Word(Labels.On, TbStrings.RecurrenceEditorOn);

    // A weekday's RRULE code, such as MO, which the testing helpers find its button by.
    private static string DayCode(DayOfWeek day) => RecurrenceDay.Codes[(int)day];

    private string Word(string? label, string key) => label ?? Localizer[key];

    private string FrequencyText(int frequency) => frequency switch
    {
        0 => Word(Labels.Daily, TbStrings.RecurrenceEditorDaily),
        1 => Word(Labels.Weekly, TbStrings.RecurrenceEditorWeekly),
        2 => Word(Labels.Monthly, TbStrings.RecurrenceEditorMonthly),
        3 => Word(Labels.Yearly, TbStrings.RecurrenceEditorYearly),
        _ => Word(Labels.None, TbStrings.RecurrenceEditorNone),
    };

    // The unit after the interval, in the form its number takes.
    private string UnitText => (RecurrenceFrequency)_frequency switch
    {
        RecurrenceFrequency.Daily => (_interval == 1 ? Labels.DaysOne : Labels.Days)
            ?? Localizer.Plural(TbStrings.RecurrenceEditorDays, _interval),
        RecurrenceFrequency.Weekly => (_interval == 1 ? Labels.WeeksOne : Labels.Weeks)
            ?? Localizer.Plural(TbStrings.RecurrenceEditorWeeks, _interval),
        RecurrenceFrequency.Monthly => (_interval == 1 ? Labels.MonthsOne : Labels.Months)
            ?? Localizer.Plural(TbStrings.RecurrenceEditorMonths, _interval),
        _ => (_interval == 1 ? Labels.YearsOne : Labels.Years)
            ?? Localizer.Plural(TbStrings.RecurrenceEditorYears, _interval),
    };

    private string MonthDayText(int day) => day < 0 ? Word(Labels.LastDay, TbStrings.RecurrenceEditorLastDay)
        : day.ToString(DateCulture);

    private string WeekText(int week) => week switch
    {
        1 => Word(Labels.First, TbStrings.RecurrenceEditorFirst),
        2 => Word(Labels.Second, TbStrings.RecurrenceEditorSecond),
        3 => Word(Labels.Third, TbStrings.RecurrenceEditorThird),
        4 => Word(Labels.Fourth, TbStrings.RecurrenceEditorFourth),
        _ => Word(Labels.Last, TbStrings.RecurrenceEditorLast),
    };

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!_read || Value != _written)
        {
            Read(Value);
            (_read, _written) = (true, Value);
        }
    }

    // An emptied end date leaves the value as it was, so a reset reads the value into the form again.
    private protected override Task OnResetAsync()
    {
        Read(Value);
        _written = Value;
        return Task.CompletedTask;
    }

    private protected override string? ValueError(string? value)
    {
        if (!TryParse(value, out var rule))
        {
            return Word(Labels.Unreadable, TbStrings.RecurrenceEditorUnreadable);
        }

        return StartDate is { } start && rule?.Until is { } until && EndsBefore(start, until)
            ? string.Format(DateCulture, Word(Labels.UntilAtLeast, TbStrings.RecurrenceEditorUntilAtLeast),
                start.ToString("d", DateCulture))
            : null;
    }

    // Without the series' zone, an end in UTC may already be the next day where the series is, so it gets one more day.
    private bool EndsBefore(DateOnly start, DateTime until) => UntilDate(until).DayNumber
        + (until.Kind == DateTimeKind.Utc && TimeZone is null ? 1 : 0) < start.DayNumber;

    private static bool TryParse(string? value, out Recurrence? rule)
    {
        rule = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        try
        {
            rule = Recurrence.Parse(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // Shows a rule in the form, starting from the form's defaults, so nothing of the rule shown before is left. Parts
    // the form has no place for, such as BYMONTH, leave a note that a change drops them.
    private void Read(string? value)
    {
        (_frequency, _interval, _weekdays, _end, _count, _until, _keptUntil, _weekStart, _unsupported) =
            (-1, 1, [], RecurrenceEnd.Never, 10, null, null, DayOfWeek.Monday, false);
        StartMonthly();
        if (!TryParse(value, out var rule) || rule is null)
        {
            return;
        }

        _frequency = (int)rule.Frequency;
        _interval = rule.Interval;
        _weekStart = rule.WeekStart;
        if (rule.Count is { } count)
        {
            (_end, _count) = (RecurrenceEnd.Count, count);
        }
        else if (rule.Until is { } until)
        {
            (_end, _until, _keptUntil) = (RecurrenceEnd.Until, UntilDate(until), until);
        }

        var weekly = rule.Frequency == RecurrenceFrequency.Weekly;
        var monthly = rule.Frequency == RecurrenceFrequency.Monthly;
        _weekdays = weekly ? [.. rule.ByDay.Select(day => day.Day)] : [];
        if (monthly && rule is { ByMonthDay: [var day and (>= 1 or -1)], ByDay.Count: 0 })
        {
            (_monthlyBy, _monthDay) = (MonthlyBy.DayOfMonth, day);
        }
        else if (monthly && rule is { ByDay: [{ Ordinal: >= 1 and <= 4 or -1 } weekday], ByMonthDay.Count: 0 })
        {
            (_monthlyBy, _week, _weekday) = (MonthlyBy.WeekdayOfMonth, weekday.Ordinal, weekday.Day);
        }
        else
        {
            _unsupported = rule.ByMonthDay.Count > 0 || (!weekly && rule.ByDay.Count > 0);
        }

        _unsupported |= rule.ByMonth.Count > 0 || rule.BySetPosition.Count > 0;
    }

    // A monthly rule starts on the start date's day, and its weekday choice on the start date's place in its month.
    private void StartMonthly()
    {
        var start = Start;
        (_monthlyBy, _monthDay, _weekday) = (MonthlyBy.DayOfMonth, start.Day, start.DayOfWeek);
        _week = start.Day > 28 ? -1 : (start.Day - 1) / 7 + 1;
    }

    // An end written as an instant is shown as its date in the series' zone.
    private DateOnly UntilDate(DateTime until) => DateOnly.FromDateTime(until.Kind == DateTimeKind.Utc
        ? TimeZoneInfo.ConvertTimeFromUtc(until, TimeZone ?? TimeZoneInfo.Utc) : until);

    // The end date's last moment, so an occurrence later that day still falls before it.
    private DateTime UntilOf(DateOnly date)
    {
        var last = date.ToDateTime(new TimeOnly(23, 59, 59));
        return TimeZone is null ? last : WallTime.ToInstant(last, TimeZone).UtcDateTime;
    }

    private string? Write()
    {
        if (_frequency < 0)
        {
            return null;
        }

        var frequency = (RecurrenceFrequency)_frequency;
        var monthly = frequency == RecurrenceFrequency.Monthly;
        IEnumerable<RecurrenceDay>? byDay = frequency == RecurrenceFrequency.Weekly
            ? _weekdays.OrderBy(day => ((int)day + 6) % 7).Select(day => new RecurrenceDay(day))
            : monthly && _monthlyBy == MonthlyBy.WeekdayOfMonth ? [new RecurrenceDay(_weekday, _week)] : null;
        int[]? byMonthDay = monthly && _monthlyBy == MonthlyBy.DayOfMonth ? [_monthDay] : null;
        var count = _end == RecurrenceEnd.Count ? Math.Max(1, _count) : (int?)null;
        var until = _end != RecurrenceEnd.Until ? null
            : _keptUntil ?? (_until is { } date ? UntilOf(date) : (DateTime?)null);
        return new Recurrence(frequency, Math.Clamp(_interval, 1, MaxInterval), count, until, byDay, byMonthDay,
            weekStart: _weekStart).ToString();
    }

    // Writes the form's rule, as the user changed it. A read-only editor keeps its value.
    private async Task ChangeAsync(Action change)
    {
        if (ReadOnly || Disabled)
        {
            return;
        }

        change();
        _unsupported = false;
        _written = Write();
        await SetValueAsync(_written);
    }

    private Task SetFrequencyAsync(int frequency) => ChangeAsync(() =>
    {
        _frequency = frequency;
        if (frequency == (int)RecurrenceFrequency.Weekly && _weekdays.Count == 0)
        {
            _weekdays = [Start.DayOfWeek];
        }
        else if (frequency == (int)RecurrenceFrequency.Monthly)
        {
            StartMonthly();
        }
        else if (frequency < 0 && _keptUntil is { } kept)
        {
            // An end date left empty would come back without its message.
            _until = UntilDate(kept);
        }
    });

    private Task SetIntervalAsync(int interval) => ChangeAsync(() => _interval = interval);

    private Task SetWeekdaysAsync(IReadOnlyList<DayOfWeek> weekdays) => ChangeAsync(() => _weekdays = weekdays);

    private Task SetMonthlyByAsync(MonthlyBy by) => ChangeAsync(() => _monthlyBy = by);

    private Task SetMonthDayAsync(int day) => ChangeAsync(() => _monthDay = day);

    private Task SetWeekAsync(int week) => ChangeAsync(() => _week = week);

    private Task SetWeekdayAsync(DayOfWeek weekday) => ChangeAsync(() => _weekday = weekday);

    private Task SetCountAsync(int count) => ChangeAsync(() => _count = count);

    private Task SetUntilAsync(DateOnly? until) => ChangeAsync(() =>
    {
        if (until is not null)
        {
            _keptUntil = null;
        }
        else if (_until is { } last)
        {
            _keptUntil ??= UntilOf(last);
        }

        _until = until;
    });

    private Task SetEndAsync(RecurrenceEnd end) => ChangeAsync(() =>
    {
        (_end, _keptUntil) = (end, null);
        _until ??= Start.AddMonths(3);
    });
}
