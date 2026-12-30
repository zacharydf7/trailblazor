using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>A month of days shown in place, for choosing any number of dates: picking a day adds it, and picking it
/// again takes it out. Bind it with <c>@bind-Value</c> to an <see cref="IReadOnlyList{T}"/> of <see cref="DateOnly"/>
/// or <see cref="DateTime"/>, which keeps the dates in the order they were picked; it never converts time zones, and a
/// picked date is midnight.</summary>
public class TbMultiCalendar<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDate>
    : TbCalendarBase<TDate, IReadOnlyList<TDate>> where TDate : struct
{
    /// <summary>The most dates that can be chosen: at least 1. At the limit, the days not chosen are unavailable until
    /// one is taken out, and screen readers hear that the limit is reached. A value the app sets, or a static form
    /// posts, isn't held to it, nor to <c>Min</c>, <c>Max</c> and <c>IsDateDisabled</c>.</summary>
    [Parameter]
    public int? MaxSelected { get; set; }

    private IEnumerable<DateOnly> Dates => Value?.Select(ToDate) ?? [];

    private bool AtLimit => MaxSelected is int most && (Value?.Count ?? 0) >= most;

    private protected override DateOnly? ShownDate => Value is { Count: > 0 } ? Dates.Min() : null;

    private protected override string Selection => "multiple";

    private protected override string ReportedValue => string.Join(',', Dates.Select(Iso));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (MaxSelected < 1)
        {
            throw new InvalidOperationException(
                $"{nameof(TbMultiCalendar<TDate>)}'s {nameof(MaxSelected)} must be at least 1.");
        }

        base.OnParametersSet();
    }

    private protected override bool Holds(DateOnly cell, Func<DateOnly, DateOnly> unit) =>
        Dates.Any(date => unit(date) == cell);

    private protected override bool IsDayUnavailable(DateOnly date) =>
        IsUnavailable(date) || (AtLimit && !Holds(date, DayOf));

    private protected override async Task ChooseAsync(DateOnly cell)
    {
        var chosen = Holds(cell, DayOf);
        await CommitAsync(chosen ? [.. Value!.Where(date => ToDate(date) != cell)]
            : [.. Value ?? [], FromDate<TDate>(cell)]);
        var name = cell.ToString("D", DateCulture);
        Announcer.Polite(chosen ? string.Format(DateCulture, RemovedLabel, name)
            : AtLimit ? $"{string.Format(DateCulture, AddedLabel, name)} {LimitReachedText}"
            : string.Format(DateCulture, AddedLabel, name));
    }

    // A list that holds the same dates in another order is the same value.
    private protected override bool SameValue(IReadOnlyList<TDate>? value, IReadOnlyList<TDate>? other) =>
        SameItems(value, other, null);

    private protected override RenderFragment StaticControl => ListedDates([.. Dates]);

    private string AddedLabel => Labels.Added ?? Localizer[TbStrings.MultiSelectAdded];

    private string RemovedLabel => Labels.Removed ?? Localizer[TbStrings.MultiSelectRemoved];

    private string LimitReachedText => string.Format(DateCulture,
        Labels.LimitReached ?? Localizer.Plural(TbStrings.MultiSelectLimitReached, MaxSelected ?? 1), MaxSelected);
}
