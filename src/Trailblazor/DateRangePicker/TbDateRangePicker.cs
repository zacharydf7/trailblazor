using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>Chooses a range of dates, typed into two boxes or picked in a two-month calendar. Bind it with
/// <c>@bind-Value</c> to a <see cref="DateRange{TDate}"/> of <see cref="DateOnly"/> or <see cref="DateTime"/>. It
/// shows and returns exactly the dates it is given and never converts time zones; a picked date is midnight.
/// </summary>
public partial class TbDateRangePicker<TDate> : IAsyncDisposable where TDate : struct
{
    private ElementReference _startInput;
    private ElementReference _panel;
    // Set once the script has attached and given the browser's date; the trigger's data-ready tells tests so.
    private IJSObjectReference? _handle;
    private DotNetObjectReference<DateRangePickerEvents>? _events;
    private string? _startText;
    private string? _endText;
    // The error of the text typed in each box, which describes that box alone.
    private string? _startError;
    private string? _endError;
    private bool _open;
    private bool _lastOpen;
    private bool _openFromParent;
    private DateOnly _firstMonth;
    private DateOnly _focus;
    private DateOnly? _anchor;
    private DateOnly? _browserToday;
    // Takes the two months' place while the user picks another month from the year.
    private TbCalendar<DateOnly>? _months;
    // Which of the two months the pick replaces, 0 or 1; null while the days show.
    private int? _replacing;
    private bool _moveFocus;
    // The first month last reported, so MonthChanged is raised once for each.
    private DateOnly? _reportedMonth;
    private bool _disposed;
    // The opens and closes the script reported whose OpenChanged has finished, shown as data-open-commits.
    private int _openCommits;
    private readonly ItemHandlers<DateOnly, Func<Task>> _pick;

    private PopupContent Popup => field ??= new(this);

    /// <summary>Creates the date range picker.</summary>
    public TbDateRangePicker() => _pick = new(day => () => PickAsync(day));

    /// <summary>Whether the calendar is open. Bind it with <c>@bind-Open</c> to open or close it from code; only a new
    /// value from the parent opens or closes it, so a render that passes the same value again leaves the user's
    /// choice alone.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the calendar opens or closes, by the user or by a pick that completes the range.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>The earliest date that can be chosen.</summary>
    [Parameter]
    public TDate? Min { get; set; }

    /// <summary>The latest date that can be chosen.</summary>
    [Parameter]
    public TDate? Max { get; set; }

    /// <summary>Returns true for a date that can't be chosen, such as a weekend. The calendar still lets focus reach
    /// it. Such a date, or one outside <see cref="Min"/> and <see cref="Max"/>, shows a message when the form validates
    /// if your app sets it or a static form posts it.</summary>
    [Parameter]
    public Func<TDate, bool>? IsDateDisabled { get; set; }

    /// <summary>The fewest days a range can span, counting its start and end, so June 3 to June 5 is 3 days: at least
    /// 1, and no more than <see cref="MaxDays"/>. Once the start is picked, the ends too close to it show as
    /// unavailable and the rule is read out. A shorter range gets a message, whether it's typed, a preset, set by your
    /// app or posted by a static form.</summary>
    [Parameter]
    public int? MinDays { get; set; }

    /// <summary>The most days a range can span, counting its start and end: at least 1. Once the start is picked, the
    /// ends too far from it show as unavailable and the rule is read out. A longer range gets a message, whether it's
    /// typed, a preset, set by your app or posted by a static form.</summary>
    [Parameter]
    public int? MaxDays { get; set; }

    /// <summary>Shows each week's number before its days, by the culture's rule, such as ISO 8601 weeks for de-DE.
    /// </summary>
    [Parameter]
    public bool ShowWeekNumbers { get; set; }

    /// <summary>Content shown under a day's number in the calendar, such as a dot for a booked day. Screen readers hear
    /// its text after the date.</summary>
    [Parameter]
    public RenderFragment<TDate>? DayTemplate { get; set; }

    /// <summary>The first of the two months the calendar opens on while the field is empty, as any date in it, such as
    /// a season's first month. Defaults to today's month. When <see cref="Min"/> and <see cref="Max"/> rule the
    /// month out, the calendar opens on the nearest month they allow.</summary>
    [Parameter]
    public TDate? DefaultMonth { get; set; }

    /// <summary>Raised with the first day of the first of the calendar's two months once the field first renders
    /// interactively, and whenever the calendar shows others, so the app can load what <see cref="DayTemplate"/>
    /// shows.</summary>
    [Parameter]
    public EventCallback<TDate?> MonthChanged { get; set; }

    /// <summary>How the boxes show and read dates, such as <c>MM/dd/yyyy</c>. Defaults to the culture's short date.
    /// </summary>
    [Parameter]
    public string? Format { get; set; }

    /// <summary>The culture for the format, the month and day names, and the first day of the week. Defaults to the
    /// current culture. Dates are always Gregorian, like the grid, even for a culture with its own calendar, such as
    /// th-TH.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The day each week starts on in the calendar, such as <see cref="DayOfWeek.Monday"/>, in place of the
    /// culture's. The week numbers follow it. Defaults to the culture's first day.</summary>
    [Parameter]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>Ready-made ranges shown beside the calendar, such as "Last 7 days".</summary>
    [Parameter]
    public IReadOnlyList<DateRangePreset<TDate>>? Presets { get; set; }

    /// <summary>Shows a button that clears both dates.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>Text shown in the start date's box while it's empty, such as "Arrive". It is not a label. Leave it null
    /// for the format, such as MM/DD/YYYY. Without the format there, give it in the field's helper text, since the box
    /// only reads dates typed in that format.</summary>
    [Parameter]
    public string? StartPlaceholder { get; set; }

    /// <summary>Text shown in the end date's box while it's empty, such as "Depart". It is not a label. Leave it null
    /// for the format. Without the format there, give it in the field's helper text, since the box only reads dates
    /// typed in that format.</summary>
    [Parameter]
    public string? EndPlaceholder { get; set; }

    /// <summary>The words the picker shows and says to screen readers.</summary>
    [Parameter]
    public DateRangePickerLabels Labels { get; set; } = new();

    /// <summary>Content before the start box, usually an icon.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the end box, such as a unit or a button. It comes before the field's own
    /// buttons.</summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>Extra CSS classes for the field's parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    // The label names the group of boxes, not one box.
    private protected override bool LabelTargetsInput => false;

    private CultureInfo DateCulture => CalendarDates.Gregorian(Culture ?? CultureInfo.CurrentCulture, FirstDayOfWeek);

    private string DateFormat => Format ?? DateCulture.DateTimeFormat.ShortDatePattern;

    private string FormatHint => CalendarDates.FormatHint(DateFormat, Localizer);

    // The server's clock can be in another time zone, so the browser's date wins once its script has attached.
    private DateOnly Today => _browserToday ?? DateOnly.FromDateTime(Time.GetLocalNow().DateTime);

    // Neither of its two boxes is the field's one control, so an id it is given stays on its root.
    private protected override bool IdNamesControl => false;

    private string StartId => $"{BoxesId}-start";

    private protected override string ControlId => StartId;

    private string EndId => $"{BoxesId}-end";

    private string PanelId => $"{FieldId}-panel";

    private DateOnly? StartDate => Value.Start is { } start ? ToDate(start) : null;

    private DateOnly? EndDate => Value.End is { } end ? ToDate(end) : null;

    private DateOnly MinDate => Min is { } min ? ToDate(min) : DateOnly.MinValue;

    private DateOnly MaxDate => Max is { } max ? ToDate(max) : DateOnly.MaxValue;

    private string? StartText => _startText ?? FormatDate(StartDate);

    private string? EndText => _endText ?? FormatDate(EndDate);

    private bool HasDates => Value.Start is not null || Value.End is not null || _startText is not null
        || _endText is not null;

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) => _startInput.FocusAsync(preventScroll);

    private protected override Task OnResetAsync()
    {
        ClearTexts();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ThrowUnlessDate<TDate>(nameof(TbDateRangePicker<TDate>));
        RangeMarks.ThrowUnlessLengthsFit(nameof(TbDateRangePicker<TDate>), MinDays, MaxDays);

        base.OnParametersSet();
        // The typed dates go with their error, which a new range from the parent or a new binding clears.
        if (!HasParseError)
        {
            ClearTexts();
        }

        if (!_open)
        {
            ShowValue();
        }

        if (Open)
        {
            Popup.Draw();
        }

        // Noted here, since two changes can come before the browser has the first one's render.
        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            _openFromParent = Open != _open;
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

            // The browser opens and closes the calendar, so a new Open from the parent goes to its script. One the
            // browser reported itself doesn't: sent back late, it would reopen a calendar the user has closed since.
            if (_handle is not null && _openFromParent)
            {
                _openFromParent = false;
                if (Open != _open)
                {
                    _open = Open;
                    await _handle.InvokeVoidAsync("setOpen", Open);
                    if (!Open)
                    {
                        ShowValue();
                        StateHasChanged();
                        await ReportMonthAsync();
                    }
                }
            }

            if (_moveFocus)
            {
                _moveFocus = false;
                await MoveFocusAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the picker went with it.
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/date-range-picker.js");
        if (_disposed)
        {
            return;
        }

        _events = DotNetObjectReference.Create(
            new DateRangePickerEvents(DispatchExceptionAsync, OnToggleAsync, OnShowDateAsync, OnPickAsync, PanelId));
        var handle = await module.InvokeAsync<IJSObjectReference?>("createDateRangePicker", _panel, _events);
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
        if (!_open)
        {
            ShowValue();
            await ReportMonthAsync();
        }

        StateHasChanged();
    }

    // While closed, the calendar waits on the range's start, DefaultMonth or today, so it opens with no round trip.
    private void ShowValue()
    {
        _anchor = null;
        _replacing = null;
        _focus = Clamp(StartDate ?? EndDate ?? OpeningDate(DefaultMonth, Today));
        _firstMonth = FirstShown(_focus);
    }

    // The script reports what the user does. A change from code is echoed back only if an earlier report was still on
    // its way.
    private async Task OnToggleAsync(bool open)
    {
        try
        {
            await ToggledAsync(open);
        }
        finally
        {
            // Counted once the app's OpenChanged and MonthChanged have finished, so a test can wait for them.
            _openCommits++;
            StateHasChanged();
        }
    }

    private async Task ToggledAsync(bool open)
    {
        var changed = open != _open;
        _open = open;
        if (open)
        {
            Popup.Draw();
        }
        else
        {
            ShowValue();
        }

        StateHasChanged();
        if (changed)
        {
            await OpenChanged.InvokeAsync(open);
        }

        await ReportMonthAsync();
    }

    // The browser moves focus among the days it shows; a date in another month brings that month into view.
    private async Task OnShowDateAsync(DateOnly date)
    {
        _focus = date;
        if (date < _firstMonth || FirstOfMonth(date) > _firstMonth.AddMonths(1))
        {
            _firstMonth = FirstShown(date, date < _firstMonth ? 0 : -1);
            StateHasChanged();
            await ReportMonthAsync();
        }
    }

    // A call from the browser renders only when asked to, unlike a click.
    private async Task OnPickAsync(DateOnly day)
    {
        await PickAsync(day);
        StateHasChanged();
    }

    private Task ShowMonthsAsync(int months)
    {
        if (!CanShowMonths(months))
        {
            return Task.CompletedTask;
        }

        _firstMonth = FirstShown(_firstMonth, months);
        _focus = _focus.AddMonths(months);
        return ReportMonthAsync();
    }

    private bool CanShowMonths(int months) => FirstShown(_firstMonth, months) != _firstMonth;

    // The first of the two months to show, months after the date's own, kept where both fit in years 1 to 9999.
    private static DateOnly FirstShown(DateOnly date, int months = 0)
    {
        var month = Math.Clamp(date.Year * 12 + date.Month - 1 + months, 12, 9999 * 12 + 10);
        return new DateOnly(month / 12, month % 12 + 1, 1);
    }

    private void ShowYear(int offset)
    {
        _replacing = offset;
        _moveFocus = true;
    }

    // The picked month goes where the one it replaces was.
    private Task ReplaceMonthAsync(DateOnly month)
    {
        var first = FirstOfMonth(month);
        _firstMonth = FirstShown(first, -_replacing!.Value);
        _focus = Clamp(SameDayIn(first, _focus.Day));
        _replacing = null;
        _moveFocus = true;
        return ReportMonthAsync();
    }

    // The button that was clicked goes with the view it was in, so focus moves into the one that replaced it.
    private async Task MoveFocusAsync()
    {
        if (_replacing is not null && _months is { } months)
        {
            // The year's calendar attaches its script after this render, and only then can it take the keys.
            await Task.Yield();
            await months.FocusAsync();
        }
        else if (_handle is not null)
        {
            await _handle.InvokeVoidAsync("focusCurrent");
        }
    }

    // A closed picker shows the new range's months and reports the first before the commit counts, so a test that
    // waits for the commit waits for the app's MonthChanged too.
    private protected override Task ValueDeliveredAsync(DateRange<TDate> value)
    {
        if (_open)
        {
            return Task.CompletedTask;
        }

        ShowValue();
        return ReportMonthAsync();
    }

    // The months show only once the page is interactive, so a static or prerendered page reports none.
    private async Task ReportMonthAsync()
    {
        if (!RendererInfo.IsInteractive || _firstMonth == _reportedMonth)
        {
            return;
        }

        _reportedMonth = _firstMonth;
        await MonthChanged.InvokeAsync(FromDate<TDate>(_firstMonth));
    }

    private async Task PickAsync(DateOnly day)
    {
        // The panel can't open while the field is disabled or read-only, but a pick that still arrives changes nothing.
        if (Disabled || ReadOnly || IsUnavailable(day) || Marks.Refuses(day))
        {
            return;
        }

        _focus = day;
        if (Marks.Starts(day))
        {
            _anchor = day;
            Announcer.Polite(Marks.StartedText(ChooseEndLabel, TooShort, TooLong));
            return;
        }

        var start = _anchor!.Value;
        await CommitAsync(start, day);
        Announcer.Polite(RangeMarks.ChosenText(DateCulture, ChosenLabel, start, day));
        await CloseAsync();
    }

    private async Task ChoosePresetAsync(DateRangePreset<TDate> preset)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        ClearTexts();
        await SetValueAsync(preset.Range);
        await CloseAsync();
    }

    private Task SetStartTextAsync(string? text)
    {
        _startText = text;
        return CommitTextsAsync();
    }

    private Task SetEndTextAsync(string? text)
    {
        _endText = text;
        return CommitTextsAsync();
    }

    // Typed dates commit only once both read as dates in order; until then the text stays for the user to fix.
    private async Task CommitTextsAsync()
    {
        DateOnly? start = StartDate;
        DateOnly? end = EndDate;
        _startError = _startText is null ? null : ReadError(_startText, BadStartLabel, out start);
        _endError = _endText is null ? null : ReadError(_endText, BadEndLabel, out end);
        if (_startError is null && _endError is null)
        {
            _endError = Marks.Error(start, end, EndBeforeStartLabel, TooShort, TooLong);
        }

        if (_startError is not null || _endError is not null)
        {
            ShowParseErrors([.. new[] { _startError, _endError }.OfType<string>()], null);
            return;
        }

        await CommitAsync(start, end);
        ShowValue();
        await ReportMonthAsync();
    }

    // A range that can't be chosen shows a message however it arrived, such as from a preset or a static form's post.
    private protected override string? ValueError(DateRange<TDate> value) => UnavailableError(StartDate)
        ?? UnavailableError(EndDate) ?? Marks.Error(StartDate, EndDate, EndBeforeStartLabel, TooShort, TooLong);

    private string? UnavailableError(DateOnly? date) => date is { } day && IsUnavailable(day)
        ? string.Format(DateCulture, UnavailableLabel, FormatDate(day)) : null;

    private string? ReadError(string text, string badFormat, out DateOnly? date)
    {
        date = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!CalendarDates.TryReadDate(text, DateFormat, DateCulture, out var read))
        {
            return string.Format(DateCulture, badFormat, FormatHint);
        }

        if (IsUnavailable(read))
        {
            return string.Format(DateCulture, UnavailableLabel, text.Trim());
        }

        date = read;
        return null;
    }

    private async Task ClearAsync()
    {
        ClearTexts();
        // The clear button goes once the dates do, so focus moves to the first box instead of the page. It moves
        // before the value is set, so a slow MonthChanged can't hold it up.
        await _startInput.FocusAsync();
        await SetValueAsync(default);
        ShowValue();
        await ReportMonthAsync();
    }

    private Task CommitAsync(DateOnly? start, DateOnly? end)
    {
        ClearTexts();
        return SetValueAsync(new DateRange<TDate>(Keep(start, Value.Start), Keep(end, Value.End)));
    }

    private async Task CloseAsync()
    {
        if (_handle is not null)
        {
            await _handle.InvokeVoidAsync("setOpen", false);
            await ToggledAsync(open: false);
        }
    }

    private void ClearTexts()
    {
        _startText = null;
        _endText = null;
        _startError = null;
        _endError = null;
    }

    // An error from Validation belongs to both boxes; one from typing belongs to the box that has it.
    private string? AriaInvalid(string? error) =>
        ShowsInvalid && (error is not null || (_startError is null && _endError is null)) ? "true" : null;

    // A required range needs both of its dates.
    private protected override bool IsMissing(DateRange<TDate> value) => value.Start is null || value.End is null;

    private bool IsUnavailable(DateOnly date) =>
        CalendarDates.IsUnavailable(date, Min, Max, IsDateDisabled);

    private RangeMarks Marks => new(_anchor, StartDate, EndDate, MinDays, MaxDays);

    private string TooShort => string.Format(DateCulture,
        Labels.TooShort ?? Localizer.Plural(TbStrings.DateRangePickerTooShort, MinDays ?? 1), MinDays);

    private string TooLong => string.Format(DateCulture,
        Labels.TooLong ?? Localizer.Plural(TbStrings.DateRangePickerTooLong, MaxDays ?? 1), MaxDays);

    private string DayName(DateOnly date) => Marks.DayName(date, DateCulture, StartLabel, EndLabel, InRangeLabel);

    private string DayClass(DateOnly date) => ClassNames.Join("tb-date-range__day",
        Marks.IsSelected(date) ? "tb-date-range__day--selected" : null,
        Marks.IsStart(date) ? "tb-date-range__day--start" : null,
        Marks.IsEnd(date) ? "tb-date-range__day--end" : null,
        date == Today ? "tb-date-range__day--today" : null);

    private DateOnly Clamp(DateOnly date) => date < MinDate ? MinDate : date > MaxDate ? MaxDate : date;

    private string? FormatDate(DateOnly? date) => date?.ToString(DateFormat, DateCulture);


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

    private string StartLabel => Labels.Start ?? Localizer[TbStrings.DateRangePickerStart];
    private string EndLabel => Labels.End ?? Localizer[TbStrings.DateRangePickerEnd];

    private string InRangeLabel => Labels.InRange ?? Localizer[TbStrings.DateRangePickerInRange];
    private string OpenLabel => Labels.Open ?? Localizer[TbStrings.DateRangePickerOpen];
    private string PreviousMonthLabel => Labels.PreviousMonth ?? Localizer[TbStrings.DateRangePickerPreviousMonth];
    private string WeekShortLabel => Labels.WeekShort ?? Localizer[TbStrings.CalendarWeekShort];
    private string WeekLabel => Labels.Week ?? Localizer[TbStrings.CalendarWeek];

    private string WeekName(int number) =>
        string.Format(DateCulture, Labels.WeekNumber ?? Localizer[TbStrings.CalendarWeekNumber], number);
    private string NextMonthLabel => Labels.NextMonth ?? Localizer[TbStrings.DateRangePickerNextMonth];

    private string ChooseMonthName(int offset) => string.Format(DateCulture,
        Labels.Calendar?.ChooseMonth ?? Localizer[TbStrings.CalendarChooseMonth], MonthTitle(offset));

    private string PresetsLabel => Labels.Presets ?? Localizer[TbStrings.DateRangePickerPresets];
    private string ClearLabel => Labels.Clear ?? Localizer[TbStrings.DateRangePickerClear];
    private string ChooseEndLabel => Labels.ChooseEnd ?? Localizer[TbStrings.DateRangePickerChooseEnd];
    private string ChosenLabel => Labels.Chosen ?? Localizer[TbStrings.DateRangePickerChosen];
    private string BadStartLabel => Labels.BadStart ?? Localizer[TbStrings.DateRangePickerBadStart];
    private string BadEndLabel => Labels.BadEnd ?? Localizer[TbStrings.DateRangePickerBadEnd];
    private string UnavailableLabel => Labels.Unavailable ?? Localizer[TbStrings.DateRangePickerUnavailable];
    private string EndBeforeStartLabel => Labels.EndBeforeStart ?? Localizer[TbStrings.DateRangePickerEndBeforeStart];
}
