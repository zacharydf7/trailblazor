using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>A month of days shown in place, for choosing a range of dates: the first day picked starts it and the
/// second ends it, unless it comes before the first, which starts the range again there. Bind it with
/// <c>@bind-Value</c> to a <see cref="DateRange{TDate}"/> of <see cref="DateOnly"/> or <see cref="DateTime"/>, which
/// changes once the end is picked; it never converts time zones, and a picked date is midnight.</summary>
public class TbRangeCalendar<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDate>
    : TbCalendarBase<TDate, DateRange<TDate>> where TDate : struct
{
    // The start picked while the end is still to come.
    private DateOnly? _anchor;
    private DateRange<TDate> _lastRange;

    /// <summary>The fewest days a range can span, counting its start and end, so June 3 to June 5 is 3 days: at least
    /// 1, and no more than <see cref="MaxDays"/>. Once the start is picked, the ends too close to it show as
    /// unavailable and the rule is read out. A shorter range that your app sets or a static form posts shows a message
    /// when the form validates.</summary>
    [Parameter]
    public int? MinDays { get; set; }

    /// <summary>The most days a range can span, counting its start and end: at least 1. Once the start is picked, the
    /// ends too far from it show as unavailable and the rule is read out. A longer range that your app sets or a static
    /// form posts shows a message when the form validates.</summary>
    [Parameter]
    public int? MaxDays { get; set; }

    private DateOnly? StartDate => Value.Start is { } start ? ToDate(start) : null;

    private DateOnly? EndDate => Value.End is { } end ? ToDate(end) : null;

    private RangeMarks Marks => new(_anchor, StartDate, EndDate, MinDays, MaxDays);

    // Before the page is interactive it shows two date boxes, so an id it is given stays on its root.
    private protected override bool IdNamesControl => false;

    private protected override string ControlId => RendererInfo.IsInteractive ? InputId : $"{BoxesId}-start";

    private protected override DateOnly? ShownDate => StartDate ?? EndDate;

    private protected override string Selection => "range";

    private protected override string ReportedValue => $"{IsoOrNull(StartDate)}/{IsoOrNull(EndDate)}";

    private protected override DateOnly? Anchor => _anchor;

    private protected override int? ShortestRange => MinDays;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        RangeMarks.ThrowUnlessLengthsFit(nameof(TbRangeCalendar<TDate>), MinDays, MaxDays);
        // A new range from the parent replaces a start still waiting for its end.
        if (Value != _lastRange)
        {
            _lastRange = Value;
            _anchor = null;
        }

        base.OnParametersSet();
    }

    // While the end is still to come, only the start is marked.
    private protected override bool Holds(DateOnly cell, Func<DateOnly, DateOnly> unit) => Marks.Spans(cell, unit);

    private protected override bool IsDayUnavailable(DateOnly date) => IsUnavailable(date) || Marks.OutsideLength(date);

    private protected override string DayLabel(DateOnly date) =>
        Marks.DayName(date, DateCulture, StartLabel, EndLabel, InRangeLabel);

    private protected override string DayClass(DateOnly date) => ClassNames.Join("tb-calendar__cell",
        Marks.IsStart(date) || Marks.IsEnd(date) ? "tb-calendar__cell--selected" : null,
        Marks.IsStart(date) ? "tb-calendar__cell--start" : null, Marks.IsEnd(date) ? "tb-calendar__cell--end" : null,
        Marks.IsBetween(date) ? "tb-calendar__cell--in-range" : null,
        IsToday(date, DayOf) ? "tb-calendar__cell--today" : null);

    private protected override async Task ChooseAsync(DateOnly cell)
    {
        if (Marks.Refuses(cell))
        {
            return;
        }

        if (Marks.Starts(cell))
        {
            _anchor = cell;
            Announcer.Polite(Marks.StartedText(ChooseEndLabel, TooShort, TooLong));
            return;
        }

        var start = _anchor!.Value;
        _anchor = null;
        await CommitAsync(new DateRange<TDate>(Keep(start, Value.Start), Keep(cell, Value.End)));
        Announcer.Polite(RangeMarks.ChosenText(DateCulture, ChosenLabel, start, cell));
    }

    private protected override void CancelRange()
    {
        if (_anchor is not null)
        {
            _anchor = null;
            Announcer.Polite(RangeCanceledLabel);
        }
    }

    private protected override Task OnResetAsync()
    {
        _anchor = null;
        return Task.CompletedTask;
    }

    // A required range needs both of its dates.
    private protected override bool IsMissing(DateRange<TDate> value) => value.Start is null || value.End is null;

    private protected override string? ValueError(DateRange<TDate> value) =>
        UnavailableError(StartDate) ?? UnavailableError(EndDate) ?? Marks.Error(StartDate, EndDate,
            Labels.EndBeforeStart ?? Localizer[TbStrings.DateRangePickerEndBeforeStart], TooShort, TooLong);

    private protected override RenderFragment StaticControl => DateBoxes(StartDate, EndDate, StartLabel, EndLabel);

    private string StartLabel => Labels.Start ?? Localizer[TbStrings.DateRangePickerStart];

    private string EndLabel => Labels.End ?? Localizer[TbStrings.DateRangePickerEnd];

    private string InRangeLabel => Labels.InRange ?? Localizer[TbStrings.DateRangePickerInRange];

    private string ChooseEndLabel => Labels.ChooseEnd ?? Localizer[TbStrings.DateRangePickerChooseEnd];

    private string ChosenLabel => Labels.Chosen ?? Localizer[TbStrings.DateRangePickerChosen];

    private string RangeCanceledLabel => Labels.RangeCanceled ?? Localizer[TbStrings.CalendarRangeCanceled];

    private string TooShort => string.Format(DateCulture,
        Labels.TooShort ?? Localizer.Plural(TbStrings.DateRangePickerTooShort, MinDays ?? 1), MinDays);

    private string TooLong => string.Format(DateCulture,
        Labels.TooLong ?? Localizer.Plural(TbStrings.DateRangePickerTooLong, MaxDays ?? 1), MaxDays);
}
