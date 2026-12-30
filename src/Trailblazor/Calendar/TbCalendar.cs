using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>A month of days shown in place, for choosing one date. Its title shows the year's months, and then the
/// decade's years, to reach a distant date quickly. Bind it with <c>@bind-Value</c> to a <see cref="DateOnly"/> or
/// <see cref="DateTime"/>; it never converts time zones, and a picked date is midnight.</summary>
public class TbCalendar<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDate>
    : TbCalendarBase<TDate, TDate?> where TDate : struct
{
    /// <summary>What a pick chooses: a day by default, or a month or a year. With a month or a year, the calendar
    /// opens on the months or the years and goes no deeper, so <c>IsDateDisabled</c>, <c>ShowWeekNumbers</c> and
    /// <c>DayTemplate</c> have no effect and <c>MonthChanged</c> isn't raised. A value set by the app keeps its day.
    /// </summary>
    [Parameter]
    public CalendarPick Pick { get; set; }

    /// <summary>Raised when a day that can be chosen is picked, or a month or a year with <see cref="Pick"/>, even
    /// the one already chosen, so a popup holding the calendar can close.
    /// <see cref="TbFieldBase{TValue}.ValueChanged"/> is raised only for a new date.</summary>
    [Parameter]
    public EventCallback<TDate> OnDayPicked { get; set; }

    [CascadingParameter(Name = InPickerCascade)]
    private bool InPicker { get; set; }

    private DateOnly? Chosen => Value is { } value ? ToDate(value) : null;

    private protected override CalendarPick Unit => Pick;

    private protected override DateOnly? ShownDate => Chosen;

    private protected override string ReportedValue => Chosen is { } chosen ? Iso(chosen) : "";

    private protected override bool Holds(DateOnly cell, Func<DateOnly, DateOnly> unit) =>
        Chosen is { } chosen && unit(chosen) == cell;

    private protected override async Task ChooseAsync(DateOnly cell)
    {
        var value = Keep(Picked(Pick, cell, MinDate), Value);
        await CommitAsync(value);
        await OnDayPicked.InvokeAsync(value!.Value);
    }

    // A picker checks its date itself, so the calendar in its popup says nothing more.
    private protected override string? ValueError(TDate? value) => InPicker ? null : UnavailableError(Chosen);

    private protected override RenderFragment StaticControl => DateBox(InputId, InputName, Chosen, "input");
}
