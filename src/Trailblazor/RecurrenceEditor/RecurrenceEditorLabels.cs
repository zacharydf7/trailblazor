namespace Trailblazor;

/// <summary>The words a <see cref="TbRecurrenceEditor"/> shows and says. Each one left null uses the app's
/// text.</summary>
public sealed record RecurrenceEditorLabels
{
    /// <summary>The label of the choice of how often the event repeats. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorFrequency"/>.</summary>
    public string? Frequency { get; init; }

    /// <summary>The choice of no rule. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorNone"/>.</summary>
    public string? None { get; init; }

    /// <summary>The choice of a daily rule. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorDaily"/>.</summary>
    public string? Daily { get; init; }

    /// <summary>The choice of a weekly rule. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorWeekly"/>.</summary>
    public string? Weekly { get; init; }

    /// <summary>The choice of a monthly rule. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorMonthly"/>.</summary>
    public string? Monthly { get; init; }

    /// <summary>The choice of a yearly rule. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorYearly"/>.</summary>
    public string? Yearly { get; init; }

    /// <summary>The label of the field for how many days, weeks, months or years lie between occurrences. Leave it null
    /// for the app's text for <see cref="TbStrings.RecurrenceEditorInterval"/>.</summary>
    public string? Interval { get; init; }

    /// <summary>The unit after that field for a daily rule, for any number but one. Leave it null for the app's text
    /// for <see cref="TbStrings.RecurrenceEditorDays"/>.</summary>
    public string? Days { get; init; }

    /// <summary>The unit after that field for a daily rule every day. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorDaysOne"/>.</summary>
    public string? DaysOne { get; init; }

    /// <summary>The unit after that field for a weekly rule, for any number but one. Leave it null for the app's text
    /// for <see cref="TbStrings.RecurrenceEditorWeeks"/>.</summary>
    public string? Weeks { get; init; }

    /// <summary>The unit after that field for a weekly rule every week. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorWeeksOne"/>.</summary>
    public string? WeeksOne { get; init; }

    /// <summary>The unit after that field for a monthly rule, for any number but one. Leave it null for the app's text
    /// for <see cref="TbStrings.RecurrenceEditorMonths"/>.</summary>
    public string? Months { get; init; }

    /// <summary>The unit after that field for a monthly rule every month. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorMonthsOne"/>.</summary>
    public string? MonthsOne { get; init; }

    /// <summary>The unit after that field for a yearly rule, for any number but one. Leave it null for the app's text
    /// for <see cref="TbStrings.RecurrenceEditorYears"/>.</summary>
    public string? Years { get; init; }

    /// <summary>The unit after that field for a yearly rule every year. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorYearsOne"/>.</summary>
    public string? YearsOne { get; init; }

    /// <summary>The name of the weekday buttons, and of the choice of a monthly rule's day or weekday. Leave it null
    /// for the app's text for <see cref="TbStrings.RecurrenceEditorOn"/>.</summary>
    public string? On { get; init; }

    /// <summary>The choice of a monthly rule on a day of the month, such as the 15th. Leave it null for the app's text
    /// for <see cref="TbStrings.RecurrenceEditorDayOfMonth"/>.</summary>
    public string? DayOfMonth { get; init; }

    /// <summary>The choice of a monthly rule on a weekday of the month, such as the third Tuesday. Leave it null for
    /// the app's text for <see cref="TbStrings.RecurrenceEditorWeekdayOfMonth"/>.</summary>
    public string? WeekdayOfMonth { get; init; }

    /// <summary>The label of the choice of the day of the month. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorDay"/>.</summary>
    public string? Day { get; init; }

    /// <summary>The choice of the month's last day. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorLastDay"/>.</summary>
    public string? LastDay { get; init; }

    /// <summary>The label of the choice of which of the month's weekdays, such as the third. Leave it null for the
    /// app's text for <see cref="TbStrings.RecurrenceEditorWeek"/>.</summary>
    public string? Week { get; init; }

    /// <summary>The choice of the month's first such weekday. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorFirst"/>.</summary>
    public string? First { get; init; }

    /// <summary>The choice of the month's second such weekday. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorSecond"/>.</summary>
    public string? Second { get; init; }

    /// <summary>The choice of the month's third such weekday. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorThird"/>.</summary>
    public string? Third { get; init; }

    /// <summary>The choice of the month's fourth such weekday. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorFourth"/>.</summary>
    public string? Fourth { get; init; }

    /// <summary>The choice of the month's last such weekday. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorLast"/>.</summary>
    public string? Last { get; init; }

    /// <summary>The label of the choice of a monthly rule's weekday. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorWeekday"/>.</summary>
    public string? Weekday { get; init; }

    /// <summary>The name of the choices of when the series ends. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorEnds"/>.</summary>
    public string? Ends { get; init; }

    /// <summary>The choice of a series with no end. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorNever"/>.</summary>
    public string? Never { get; init; }

    /// <summary>The choice of a series that ends after a number of occurrences. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorAfter"/>.</summary>
    public string? After { get; init; }

    /// <summary>The choice of a series that ends on a date. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorOnDate"/>.</summary>
    public string? OnDate { get; init; }

    /// <summary>The label of the field for how many occurrences the series has. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorCount"/>.</summary>
    public string? Count { get; init; }

    /// <summary>The label of the field for the last date an occurrence may fall on. Leave it null for the app's text
    /// for <see cref="TbStrings.RecurrenceEditorUntil"/>.</summary>
    public string? Until { get; init; }

    /// <summary>The error for a rule that ends before the series starts, with <c>{0}</c> for the start date. Leave it
    /// null for the app's text for <see cref="TbStrings.RecurrenceEditorUntilAtLeast"/>.</summary>
    public string? UntilAtLeast { get; init; }

    /// <summary>The error for a value that isn't an RRULE the editor reads. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorUnreadable"/>.</summary>
    public string? Unreadable { get; init; }

    /// <summary>The note for a rule with parts the editor can't show. Leave it null for the app's text for
    /// <see cref="TbStrings.RecurrenceEditorUnsupported"/>.</summary>
    public string? Unsupported { get; init; }
}
