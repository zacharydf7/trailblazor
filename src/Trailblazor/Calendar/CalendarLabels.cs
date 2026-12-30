namespace Trailblazor;

/// <summary>The words a <see cref="TbCalendar{TDate}"/>, <see cref="TbRangeCalendar{TDate}"/> or
/// <see cref="TbMultiCalendar{TDate}"/> shows and says to screen readers.</summary>
public sealed record CalendarLabels
{
    /// <summary>Names the button that shows the month before. Leave it null for the app's text for
    /// <see cref="TbStrings.CalendarPreviousMonth"/>.</summary>
    public string? PreviousMonth { get; init; }

    /// <summary>Names the button that shows the month after. Leave it null for the app's text for
    /// <see cref="TbStrings.CalendarNextMonth"/>.</summary>
    public string? NextMonth { get; init; }

    /// <summary>Names the button that shows the year before, while months are shown. Leave it null for the app's text
    /// for <see cref="TbStrings.CalendarPreviousYear"/>.</summary>
    public string? PreviousYear { get; init; }

    /// <summary>Names the button that shows the year after, while months are shown. Leave it null for the app's text
    /// for <see cref="TbStrings.CalendarNextYear"/>.</summary>
    public string? NextYear { get; init; }

    /// <summary>Names the button that shows the decade before, while years are shown. Leave it null for the app's text
    /// for <see cref="TbStrings.CalendarPreviousDecade"/>.</summary>
    public string? PreviousDecade { get; init; }

    /// <summary>Names the button that shows the decade after, while years are shown. Leave it null for the app's text
    /// for <see cref="TbStrings.CalendarNextDecade"/>.</summary>
    public string? NextDecade { get; init; }

    /// <summary>Names the title button while days are shown, which shows the year's months, with <c>{0}</c> for the
    /// month and year. Leave it null for the app's text for <see cref="TbStrings.CalendarChooseMonth"/>.</summary>
    public string? ChooseMonth { get; init; }

    /// <summary>Names the title button while months are shown, which shows the decade's years, with <c>{0}</c> for the
    /// year. Leave it null for the app's text for <see cref="TbStrings.CalendarChooseYear"/>.</summary>
    public string? ChooseYear { get; init; }

    /// <summary>Heads the column of week numbers. Leave it null for the app's text for
    /// <see cref="TbStrings.CalendarWeekShort"/>.</summary>
    public string? WeekShort { get; init; }

    /// <summary>The full name of the column of week numbers, which screen readers can say in place of its heading.
    /// Leave it null for the app's text for <see cref="TbStrings.CalendarWeek"/>.</summary>
    public string? Week { get; init; }

    /// <summary>The full name of a week's row, with <c>{0}</c> for its number, which screen readers can say in place of
    /// the number. Leave it null for the app's text for <see cref="TbStrings.CalendarWeekNumber"/>.</summary>
    public string? WeekNumber { get; init; }

    /// <summary>Added to the name of the chosen day, month or year. Leave it null for the app's text for
    /// <see cref="TbStrings.CalendarSelected"/>.</summary>
    public string? Selected { get; init; }

    /// <summary>Added to the name of a range calendar's start day. Leave it null for the app's text for
    /// <see cref="TbStrings.DateRangePickerStart"/>.</summary>
    public string? Start { get; init; }

    /// <summary>Added to the name of a range calendar's end day. Leave it null for the app's text for
    /// <see cref="TbStrings.DateRangePickerEnd"/>.</summary>
    public string? End { get; init; }

    /// <summary>Added to the name of each day between a range calendar's start and end. Leave it null for the app's
    /// text for <see cref="TbStrings.DateRangePickerInRange"/>.</summary>
    public string? InRange { get; init; }

    /// <summary>Said once a range calendar's start is picked. Leave it null for the app's text for
    /// <see cref="TbStrings.DateRangePickerChooseEnd"/>.</summary>
    public string? ChooseEnd { get; init; }

    /// <summary>Said once a range calendar's end is picked, with <c>{0}</c> and <c>{1}</c> for the two dates. Leave it
    /// null for the app's text for <see cref="TbStrings.DateRangePickerChosen"/>.</summary>
    public string? Chosen { get; init; }

    /// <summary>Said once a range calendar's start is picked, and shown for a range that is too short, with <c>{0}</c>
    /// for <c>MinDays</c>. Leave it null for the app's text for <see cref="TbStrings.DateRangePickerTooShort"/>.
    /// </summary>
    public string? TooShort { get; init; }

    /// <summary>Said once a range calendar's start is picked, and shown for a range that is too long, with <c>{0}</c>
    /// for <c>MaxDays</c>. Leave it null for the app's text for <see cref="TbStrings.DateRangePickerTooLong"/>.
    /// </summary>
    public string? TooLong { get; init; }

    /// <summary>Shown when the end of a range calendar's value comes before its start. Leave it null for the app's text
    /// for <see cref="TbStrings.DateRangePickerEndBeforeStart"/>.</summary>
    public string? EndBeforeStart { get; init; }

    /// <summary>Shown when the calendar's value holds a date that can't be chosen, with <c>{0}</c> for the date. Leave
    /// it null for the app's text for <see cref="TbStrings.DatePickerUnavailable"/>.</summary>
    public string? Unavailable { get; init; }

    /// <summary>Said when Escape drops a range calendar's start before its end is picked. Leave it null for the app's
    /// text for <see cref="TbStrings.CalendarRangeCanceled"/>.</summary>
    public string? RangeCanceled { get; init; }

    /// <summary>Said when a day is added to a multiple calendar, with <c>{0}</c> for the date. Leave it null for the
    /// app's text for <see cref="TbStrings.MultiSelectAdded"/>.</summary>
    public string? Added { get; init; }

    /// <summary>Said when a day is taken out of a multiple calendar, with <c>{0}</c> for the date. Leave it null for
    /// the app's text for <see cref="TbStrings.MultiSelectRemoved"/>.</summary>
    public string? Removed { get; init; }

    /// <summary>Said when a multiple calendar reaches its <c>MaxSelected</c>, with <c>{0}</c> for the limit. Leave it
    /// null for the app's text for <see cref="TbStrings.MultiSelectLimitReached"/>.</summary>
    public string? LimitReached { get; init; }
}
