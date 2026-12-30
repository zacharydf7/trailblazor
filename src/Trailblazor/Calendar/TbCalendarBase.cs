using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>What <see cref="TbCalendar{TDate}"/>, <see cref="TbRangeCalendar{TDate}"/> and
/// <see cref="TbMultiCalendar{TDate}"/> share: a month of days shown in place, whose title shows the year's months,
/// and then the decade's years, to reach a distant date quickly. <c>TDate</c> is <see cref="DateOnly"/> or
/// <see cref="DateTime"/>; it never converts time zones, and a picked date is midnight.</summary>
public abstract partial class TbCalendarBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDate,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue> : TbFieldBase<TValue>, IAsyncDisposable
    where TDate : struct
{
    private ElementReference _grid;
    // Set once the script has attached and given the browser's date; the grid's data-ready tells tests so.
    private IJSObjectReference? _handle;
    private DotNetObjectReference<CalendarEvents>? _events;
    private View _view;
    // The cell that holds the grid's tab stop; its month, year or decade is the one shown.
    private DateOnly _focus;
    private DateOnly? _browserToday;
    private TValue? _lastValue;
    private TDate? _lastMonth;
    // The month last shown or reported, so MonthChanged is raised once for each.
    private DateOnly? _reportedMonth;
    private bool _moved;
    // Counts ShowChosen calls, so the grid's data-shown changes and the script moves focus in the grid to the shown
    // day.
    private int _shown;
    private bool _disposed;
    private readonly ItemHandlers<DateOnly, Func<Task>> _pick;

    private enum View { Days, Months, Years }

    /// <summary>Creates the calendar.</summary>
    protected TbCalendarBase() => _pick = new(date => () => PickAsync(date));

    /// <summary>The month shown, as any date in it. It defaults to the value's month, or without a value to
    /// today's, or the nearest month <see cref="Min"/> and <see cref="Max"/> allow. It follows the user as they move to
    /// other months; bind it with <c>@bind-Month</c> to load what <see cref="DayTemplate"/> shows.</summary>
    [Parameter]
    public TDate? Month { get; set; }

    /// <summary>Raised with the first day of the month whenever the calendar shows another month.</summary>
    [Parameter]
    public EventCallback<TDate?> MonthChanged { get; set; }

    /// <summary>The earliest date that can be chosen.</summary>
    [Parameter]
    public TDate? Min { get; set; }

    /// <summary>The latest date that can be chosen.</summary>
    [Parameter]
    public TDate? Max { get; set; }

    /// <summary>Returns true for a date that can't be chosen, such as a weekend. The calendar still lets focus reach
    /// it. Such a date, or one outside <see cref="Min"/> and <see cref="Max"/>, shows a message when the form validates
    /// if your app sets it or a static form posts it, except in a <see cref="TbMultiCalendar{TDate}"/>, whose list can
    /// keep dates that can no longer be chosen.</summary>
    [Parameter]
    public Func<TDate, bool>? IsDateDisabled { get; set; }

    /// <summary>Content shown under a day's number, such as a dot for a day with events. Screen readers hear its text
    /// after the date.</summary>
    [Parameter]
    public RenderFragment<TDate>? DayTemplate { get; set; }

    /// <summary>The culture for the month and day names and the first day of the week. Defaults to the current
    /// culture. Dates are always Gregorian, like the grid, even for a culture with its own calendar, such as th-TH.
    /// </summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The day each week starts on in the calendar, such as <see cref="DayOfWeek.Monday"/>, in place of the
    /// culture's. The week numbers follow it. Defaults to the culture's first day.</summary>
    [Parameter]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>Shows each week's number before its days, by the culture's rule, such as ISO 8601 weeks for de-DE.
    /// </summary>
    [Parameter]
    public bool ShowWeekNumbers { get; set; }

    /// <summary>The words the calendar says to screen readers.</summary>
    [Parameter]
    public CalendarLabels Labels { get; set; } = new();

    /// <summary>Extra CSS classes for the calendar's label, helper text and messages.</summary>
    [Parameter]
    public ChoiceClasses? Classes { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    private protected CultureInfo DateCulture =>
        CalendarDates.Gregorian(Culture ?? CultureInfo.CurrentCulture, FirstDayOfWeek);

    // The server's clock can be in another time zone, so the browser's date wins once its script has attached.
    private DateOnly Today => _browserToday ?? DateOnly.FromDateTime(Time.GetLocalNow().DateTime);

    private protected DateOnly MinDate => Min is { } min ? ToDate(min) : DateOnly.MinValue;

    private DateOnly MaxDate => Max is { } max ? ToDate(max) : DateOnly.MaxValue;

    // What a pick chooses: a day, or with TbCalendar's Pick a month or a year.
    private protected virtual CalendarPick Unit => CalendarPick.Day;

    // The date the calendar opens on and comes back to, from the value, or null for today.
    private protected abstract DateOnly? ShownDate { get; }

    // Whether the value holds a date in the cell, where unit gives the cell a date falls in.
    private protected abstract bool Holds(DateOnly cell, Func<DateOnly, DateOnly> unit);

    // Sets the value for a cell the user picked, once the calendar knows it can be chosen.
    private protected abstract Task ChooseAsync(DateOnly cell);

    // The browser's own date boxes, or what stands in for them, before the page is interactive.
    private protected abstract RenderFragment StaticControl { get; }

    // What the grid tells the testing helpers it chooses: a range, several dates, or nothing for one date.
    private protected virtual string? Selection => null;

    // What the calendar holds, as the testing helpers read it.
    private protected abstract string ReportedValue { get; }

    // The range's start while its end is still to be picked, which the script previews the range from.
    private protected virtual DateOnly? Anchor => null;

    // A range's fewest days, which tells the testing helpers that the start picked again is refused.
    private protected virtual int? ShortestRange => null;

    // Drops the range's start that waits for its end, when Escape is pressed.
    private protected virtual void CancelRange()
    {
    }

    private protected virtual bool IsDayUnavailable(DateOnly date) => IsUnavailable(date);

    private protected virtual string DayLabel(DateOnly date) =>
        NameChosen(CalendarDates.DayName(date, DateCulture), date, DayOf);

    private protected virtual string DayClass(DateOnly date) => CellClass(date, DayOf);

    private int DecadeStart => _focus.Year - _focus.Year % 10;

    private string TitleId => $"{FieldId}-title";

    private string Title => _view switch
    {
        View.Days => _focus.ToString("Y", DateCulture),
        View.Months => _focus.Year.ToString(DateCulture),
        _ => $"{DecadeStart.ToString(DateCulture)}–{(DecadeStart + 9).ToString(DateCulture)}",
    };

    /// <inheritdoc />
    public override async ValueTask FocusAsync(bool preventScroll = false)
    {
        // The grid's tab stop is rendered from the start, so focus needn't wait for the script to attach.
        var module = await Modules.ImportAsync("./_content/Trailblazor/calendar.js");
        await module.InvokeVoidAsync("focusGrid", _grid, preventScroll);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        ThrowUnlessDate<TDate>(GetType().Name.Split('`')[0]);
        _focus = Clamp(Today);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (_view < Deepest)
        {
            _view = Deepest;
        }

        // A value from the parent brings its month into view; one the calendar reported is already there.
        if (!SameValue(Value, _lastValue))
        {
            _lastValue = Value;
            if (ShownDate is { } shown)
            {
                _focus = Clamp(shown);
            }
        }

        // A month from the parent moves the calendar only when it's a new one, so re-rendering with the old one, or
        // with the month the calendar reported, leaves it where the user took it.
        if (!Nullable.Equals(Month, _lastMonth))
        {
            _lastMonth = Month;
            if (Month is { } month && FirstOfMonth(ToDate(month)) != FirstOfMonth(_focus))
            {
                _focus = Clamp(SameDayIn(FirstOfMonth(ToDate(month)), _focus.Day));
            }
        }
    }

    /// <inheritdoc />
    protected override Task OnParametersSetAsync() => ReportMonthAsync();

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        try
        {
            if (firstRender && RendererInfo.IsInteractive)
            {
                await AttachAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the calendar went with it.
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/calendar.js");
        if (_disposed)
        {
            return;
        }

        _events = DotNetObjectReference.Create(
            new CalendarEvents(DispatchExceptionAsync, OnShowDateAsync, OnPickAsync, OnCancelRange));
        var handle = await module.InvokeAsync<IJSObjectReference?>("createCalendar", _grid, _events);
        if (handle is null)
        {
            return;
        }

        _browserToday = await handle.InvokeAsync<DateOnly?>("today");
        if (_disposed)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
        // With nothing given to show, the calendar opened on the server's today, which may not be the browser's.
        if (!_moved && ShownDate is null && Month is null)
        {
            _focus = Clamp(Today);
            await ReportMonthAsync();
        }

        StateHasChanged();
    }

    // The browser moves focus among the cells it shows; one in another month, year or decade brings that into view.
    private async Task OnShowDateAsync(DateOnly date)
    {
        _moved = true;
        _focus = FocusFrom(date);
        await ReportMonthAsync();
        StateHasChanged();
    }

    // A call from the browser renders only when asked to, unlike a click.
    private async Task OnPickAsync(DateOnly date)
    {
        await PickAsync(date);
        StateHasChanged();
    }

    private void OnCancelRange()
    {
        CancelRange();
        StateHasChanged();
    }

    private Task PickAsync(DateOnly date)
    {
        var unavailable = _view switch
        {
            View.Days => IsDayUnavailable(date),
            View.Months => IsUnavailableMonth(date),
            _ => IsUnavailableYear(date.Year),
        };
        return _view == Deepest ? PickValueAsync(date, unavailable)
            : ZoomInAsync(_view == View.Months ? View.Days : View.Months, date, unavailable);
    }

    // Where focus goes from a cell in the view shown: the day itself, or the same day of the month or year's month.
    private DateOnly FocusFrom(DateOnly cell) => _view switch
    {
        View.Days => cell,
        View.Months => SameDayIn(cell, _focus.Day),
        _ => SameDayIn(new DateOnly(cell.Year, _focus.Month, 1), _focus.Day),
    };

    // The view Unit stops at, where a pick sets the value instead of showing what's inside.
    private View Deepest => Unit switch
    {
        CalendarPick.Month => View.Months,
        CalendarPick.Year => View.Years,
        _ => View.Days,
    };

    private async Task PickValueAsync(DateOnly date, bool unavailable)
    {
        _moved = true;
        _focus = FocusFrom(date);
        if (!ReadOnly && !unavailable)
        {
            await ChooseAsync(date);
        }

        await ReportMonthAsync();
    }

    // Takes a value the user picked, which is already in view, so it doesn't move the calendar as one from the parent
    // does.
    private protected Task CommitAsync(TValue value)
    {
        _lastValue = value;
        return SetValueAsync(value);
    }

    // A month or year opens on the same day of the month, or its last day if it's shorter, so moving back down keeps
    // the day.
    private async Task ZoomInAsync(View view, DateOnly date, bool unavailable)
    {
        if (unavailable)
        {
            return;
        }

        _moved = true;
        _focus = Clamp(FocusFrom(date));
        _view = view;
        await ReportMonthAsync();
    }

    // Shows the chosen date's month again, or the given one, or today's, each time a date picker's popup closes.
    internal void ShowChosen()
    {
        _view = Deepest;
        _focus = Clamp(ShownDate ?? OpeningDate(Month, Today));
        _shown++;
        StateHasChanged();
    }

    // Once the app has taken a date picker's date away, its calendar goes back to the month an empty one opens on.
    internal Task ShowEmptyAsync()
    {
        ShowChosen();
        return ReportMonthAsync();
    }

    private void ZoomOut()
    {
        _moved = true;
        _view = _view == View.Days ? View.Months : View.Years;
    }

    private async Task PageAsync(int step)
    {
        if (Paged(step) is not { } paged)
        {
            return;
        }

        _moved = true;
        _focus = paged;
        await ReportMonthAsync();
    }

    // The same day a month, year or decade away, or null if that's outside the years 1 to 9999.
    private DateOnly? Paged(int step)
    {
        var months = _focus.Year * 12 + _focus.Month - 1 + step * (_view switch
        {
            View.Days => 1,
            View.Months => 12,
            _ => 120,
        });
        var year = months / 12;
        return year is < 1 or > 9999 ? null : SameDayIn(new DateOnly(year, months % 12 + 1, 1), _focus.Day);
    }

    // A picker shows its new value's month and reports it before the value's commit counts, so a test that waits for
    // the commit waits for the app's MonthChanged too.
    internal Task ShowDateAsync(DateOnly? date, TDate? defaultMonth)
    {
        _view = Deepest;
        _focus = Clamp(date ?? OpeningDate(defaultMonth, Today));
        return ReportMonthAsync();
    }

    // Only the days view shows a month, so paging through years or decades reports nothing until a month shows.
    private async Task ReportMonthAsync()
    {
        var month = FirstOfMonth(_focus);
        if (_view != View.Days || month == _reportedMonth)
        {
            return;
        }

        _reportedMonth = month;
        await MonthChanged.InvokeAsync(FromDate<TDate>(month));
    }

    // The message when the value holds a date that can't be chosen, which the app or a static form's post can set.
    private protected string? UnavailableError(DateOnly? date) =>
        date is { } day && CalendarDates.IsUnavailable(Unit, day, Min, Max, IsDateDisabled)
            ? string.Format(DateCulture, Labels.Unavailable ?? Localizer[TbStrings.DatePickerUnavailable],
                day.ToString(PickPattern(Unit, DateCulture), DateCulture)) : null;

    private protected bool IsUnavailable(DateOnly date) => CalendarDates.IsUnavailable(date, Min, Max, IsDateDisabled);

    private bool IsUnavailableMonth(DateOnly month) => CalendarDates.IsUnavailableMonth(month, MinDate, MaxDate);

    private bool IsUnavailableYear(int year) => CalendarDates.IsUnavailableYear(year, MinDate, MaxDate);

    private DateOnly Clamp(DateOnly date) => date < MinDate ? MinDate : date > MaxDate ? MaxDate : date;

    private protected bool IsToday(DateOnly cell, Func<DateOnly, DateOnly> unit) => unit(Today) == cell;

    private string CellClass(DateOnly cell, Func<DateOnly, DateOnly> unit) => ClassNames.Join("tb-calendar__cell",
        Holds(cell, unit) ? "tb-calendar__cell--selected" : null,
        IsToday(cell, unit) ? "tb-calendar__cell--today" : null);

    private protected static DateOnly DayOf(DateOnly date) => date;

    private static DateOnly YearOf(DateOnly date) => new(date.Year, 1, 1);

    private string WeekShortLabel => Labels.WeekShort ?? Localizer[TbStrings.CalendarWeekShort];

    private string WeekLabel => Labels.Week ?? Localizer[TbStrings.CalendarWeek];

    private string SelectedLabel => Labels.Selected ?? Localizer[TbStrings.CalendarSelected];

    // The cell holds aria-selected, but focus is on its button, so the button's name says it too.
    private string NameChosen(string name, DateOnly cell, Func<DateOnly, DateOnly> unit) =>
        Holds(cell, unit) ? $"{name}, {SelectedLabel}" : name;

    private string WeekName(int number) =>
        string.Format(DateCulture, Labels.WeekNumber ?? Localizer[TbStrings.CalendarWeekNumber], number);

    private string PreviousLabel => _view switch
    {
        View.Days => Labels.PreviousMonth ?? Localizer[TbStrings.CalendarPreviousMonth],
        View.Months => Labels.PreviousYear ?? Localizer[TbStrings.CalendarPreviousYear],
        _ => Labels.PreviousDecade ?? Localizer[TbStrings.CalendarPreviousDecade],
    };

    private string NextLabel => _view switch
    {
        View.Days => Labels.NextMonth ?? Localizer[TbStrings.CalendarNextMonth],
        View.Months => Labels.NextYear ?? Localizer[TbStrings.CalendarNextYear],
        _ => Labels.NextDecade ?? Localizer[TbStrings.CalendarNextDecade],
    };

    private string ZoomOutLabel => string.Format(DateCulture, _view == View.Days
        ? Labels.ChooseMonth ?? Localizer[TbStrings.CalendarChooseMonth]
        : Labels.ChooseYear ?? Localizer[TbStrings.CalendarChooseYear], Title);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Blazor calls only DisposeAsync when both exist, so the field's own cleanup has to run from here.
        Dispose();
        _disposed = true;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
