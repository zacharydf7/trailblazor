using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>Chooses one date, typed into a box or picked in a calendar that opens beside it. Bind it with
/// <c>@bind-Value</c> to a <see cref="DateOnly"/> or <see cref="DateTime"/>. It shows and returns exactly the date it is
/// given and never converts time zones; a date left alone keeps its time, and a newly picked or typed date is midnight.
/// </summary>
public partial class TbDatePicker<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDate> where TDate
    : struct
{
    private ElementReference _input;
    private bool _open;
    private bool _lastOpen;
    private TbCalendar<TDate>? _calendar;
    private bool _hadDate;

    private PopupContent Popup => field ??= new(this);

    /// <summary>Whether the calendar is open. Bind it with <c>@bind-Open</c> to open or close it from code; only a new
    /// value from the parent opens or closes it, so a render that passes the same value again leaves the user's
    /// choice alone.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the calendar opens or closes, by the user or by a pick that closes it.</summary>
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

    /// <summary>What the field chooses: a day by default, or a month or a year. With a month or a year, the
    /// calendar opens on the months or the years and goes no deeper, the box takes the culture's short date without
    /// its day, or the year alone, unless <see cref="Format"/> is set, and <see cref="IsDateDisabled"/> and
    /// <see cref="ShowWeekNumbers"/> don't apply.</summary>
    [Parameter]
    public CalendarPick Pick { get; set; }

    /// <summary>Shows each week's number before its days, by the culture's rule, such as ISO 8601 weeks for de-DE.
    /// </summary>
    [Parameter]
    public bool ShowWeekNumbers { get; set; }

    /// <summary>Content shown under a day's number in the calendar, such as a dot for a booked day. Screen readers hear
    /// its text after the date. With <see cref="Pick"/> there are no days, so it has no effect.</summary>
    [Parameter]
    public RenderFragment<TDate>? DayTemplate { get; set; }

    /// <summary>The month the calendar opens on while the field is empty, as any date in it, such as a season's first
    /// month. Defaults to today's month. When <see cref="Min"/> and <see cref="Max"/> rule the month out, the calendar
    /// opens on the nearest month they allow.</summary>
    [Parameter]
    public TDate? DefaultMonth { get; set; }

    /// <summary>Raised with the first day of the month once the field first renders interactively and whenever the
    /// calendar shows another month, so the app can load what <see cref="DayTemplate"/> shows. It isn't raised with
    /// <see cref="Pick"/>.</summary>
    [Parameter]
    public EventCallback<TDate?> MonthChanged { get; set; }

    /// <summary>How the box shows and reads dates, such as <c>MM/dd/yyyy</c>. Defaults to the culture's short date, or
    /// with <see cref="Pick"/> that date without its day, or the year alone.</summary>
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

    /// <summary>Text shown in the box while it's empty. It is not a label. Leave it null to show the format, such as
    /// MM/DD/YYYY. If you set it, give the format in the field's helper text, since the box reads dates typed in that
    /// format.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Ready-made dates shown beside the calendar, such as "Today" and "Next week". One that can't be chosen is
    /// turned off. With <see cref="Pick"/>, a preset chooses the month or the year its date is in.</summary>
    [Parameter]
    public IReadOnlyList<DatePreset<TDate>>? Presets { get; set; }

    /// <summary>Shows a button that clears the date.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>The words the picker shows and says to screen readers.</summary>
    [Parameter]
    public DatePickerLabels Labels { get; set; } = new();

    /// <summary>Content before the input, usually an icon.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the input, such as a unit or a button. It comes before the field's own buttons.
    /// </summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>Extra CSS classes for the field's parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    private CultureInfo DateCulture => CalendarDates.Gregorian(Culture ?? CultureInfo.CurrentCulture, FirstDayOfWeek);

    private string DateFormat => Format ?? PickPattern(Pick, DateCulture);

    private DateOnly? Chosen => Value is { } value ? ToDate(value) : null;

    private protected override Task ValueDeliveredAsync(TDate? value) => ShowChosenAsync();

    private Task ShowChosenAsync() => _calendar?.ShowDateAsync(Chosen, DefaultMonth) ?? Task.CompletedTask;

    private static readonly IReadOnlyDictionary<string, object> GridAttributes =
        new Dictionary<string, object> { ["data-tb-popover-focus"] = "" };

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) => _input.FocusAsync(preventScroll);

    /// <inheritdoc />
    protected override void OnInitialized() => ThrowUnlessDate<TDate>(nameof(TbDatePicker<TDate>));

    private protected override InputChecks InputChecks => InputChecks.Required;

    private protected override bool Pastable => SmartPasteField.Takes(typeof(TDate));

    private protected override string? FormatValue(TDate? value) =>
        value is { } date ? ToDate(date).ToString(DateFormat, DateCulture) : null;

    // Only text in the field's format, or year first, is read, and a date that can't be chosen is refused like one that
    // can't be read.
    private protected override bool TryParse(string? text, out TDate? value, out string? error)
    {
        value = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!TryReadDate(text, DateFormat, DateCulture, out var date))
        {
            error = string.Format(DateCulture, BadDateLabel, FormatHint(DateFormat, Localizer));
            return false;
        }

        if (IsUnavailable(date))
        {
            error = string.Format(DateCulture, UnavailableLabel, text.Trim());
            return false;
        }

        value = Keep(Picked(Pick, date, MinDate), Value);
        return true;
    }

    // A date that can't be chosen shows a message however it arrived, such as from a static form's post.
    private protected override string? ValueError(TDate? value) => value is { } date && IsUnavailable(ToDate(date))
        ? string.Format(DateCulture, UnavailableLabel, FormatValue(value)) : null;

    // Any pick sets the date, which also takes back a message about typed text, and closes the calendar, so focus goes
    // back to its button.
    private async Task PickAsync(TDate date)
    {
        await SetValueAsync(Keep(ToDate(date), Value));
        await SetOpenAsync(false);
    }

    private bool IsOff(DatePreset<TDate> preset) => Disabled || ReadOnly || IsUnavailable(ToDate(preset.Value));

    private async Task ChoosePresetAsync(DatePreset<TDate> preset)
    {
        await PickAsync(FromDate<TDate>(Picked(Pick, ToDate(preset.Value), MinDate)));
        // A preset for the date already chosen changes nothing, but the user may have moved the calendar elsewhere.
        await ShowChosenAsync();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            _open = Open;
        }

        // The calendar itself reports the first month, so an app that handles MonthChanged has it drawn with the page.
        if (_open || MonthChanged.HasDelegate)
        {
            Popup.Draw();
        }
    }

    private async Task SetOpenAsync(bool open)
    {
        if (open != _open)
        {
            _open = open;
            await OpenChanged.InvokeAsync(open);
        }
    }

    // The picker sets the date when a day is picked, so the calendar's own copy needs no handling.
    private static Task KeepCalendarValue(TDate? date) => Task.CompletedTask;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        var emptied = _hadDate && Value is null;
        _hadDate = Value is not null;
        if (emptied && _calendar is not null)
        {
            await _calendar.ShowEmptyAsync();
        }
    }

    private async Task OnOpenChangedAsync(bool open)
    {
        if (open)
        {
            Popup.Draw();
        }
        else
        {
            _calendar?.ShowChosen();
        }

        await SetOpenAsync(open);
    }

    private async Task ClearAsync()
    {
        await SetValueAsync(null);
        // The clear button goes once the date does, so focus moves to the box instead of the page.
        await _input.FocusAsync();
    }

    private bool IsUnavailable(DateOnly date) => CalendarDates.IsUnavailable(Pick, date, Min, Max, IsDateDisabled);

    private DateOnly MinDate => Min is { } min ? ToDate(min) : DateOnly.MinValue;

    private string OpenLabel => Labels.Open ?? Localizer[TbStrings.DatePickerOpen];
    private string PresetsLabel => Labels.Presets ?? Localizer[TbStrings.DateRangePickerPresets];
    private string ClearLabel => Labels.Clear ?? Localizer[TbStrings.DatePickerClear];
    private string BadDateLabel => Labels.BadDate ?? Localizer[TbStrings.DatePickerBadDate];
    private string UnavailableLabel => Labels.Unavailable ?? Localizer[TbStrings.DatePickerUnavailable];
}
