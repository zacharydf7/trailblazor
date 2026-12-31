using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Trailblazor.Primitives;
using Microsoft.JSInterop;
using static Trailblazor.CalendarDates;

namespace Trailblazor;

/// <summary>Chooses a date and a time of day: the date typed into a box or picked in a calendar beside it, and the time
/// typed in the <see cref="Culture"/>'s form or picked from a list of times. Bind it with <c>@bind-Value</c> to a <see cref="DateTime"/> or
/// <see cref="DateTimeOffset"/>. It shows a <see cref="DateTime"/> as written, and a <see cref="DateTimeOffset"/> in
/// the app's time zone, which <see cref="TimeZone"/> explains. A date chosen with no time is midnight, or the first
/// listed time when midnight can't be chosen on that day.</summary>
public partial class TbDateTimePicker<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDateTime>
    : IAsyncDisposable where TDateTime : struct
{
    private readonly ItemHandlers<TimeOnly, Func<Task>> _pickTime;
    private ElementReference _dateInput;
    private ElementReference _timeInput;
    private ElementReference _timeList;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<AutocompleteEvents>? _events;
    private bool _open;
    private bool _lastOpen;
    private TbCalendar<DateOnly>? _calendar;
    private bool _hadDate;
    private string? _dateText;
    private string? _timeText;
    private bool _dateBad;
    private bool _timeBad;
    private TDateTime? _committed;

    private PopupContent Popup => field ??= new(this);

    /// <summary>Whether the calendar is open. Bind it with <c>@bind-Open</c> to open or close it from code; only a new
    /// value from the parent opens or closes it, so a render that passes the same value again leaves the user's
    /// choice alone.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the calendar opens or closes, by the user or by a pick that closes it.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>The earliest date and time that can be chosen. The calendar's days before its date can't be picked.
    /// </summary>
    [Parameter]
    public TDateTime? Min { get; set; }

    /// <summary>The latest date and time that can be chosen. The calendar's days after its date can't be picked.
    /// </summary>
    [Parameter]
    public TDateTime? Max { get; set; }

    /// <summary>Returns true for a day that can't be chosen, such as a weekend. The calendar still lets focus reach it.
    /// A value on such a day that your app sets or a static form posts shows a message when the form validates.
    /// </summary>
    [Parameter]
    public Func<DateOnly, bool>? IsDateDisabled { get; set; }

    /// <summary>Returns true for a date and time that can't be chosen, such as a slot that is already booked. On the
    /// chosen day, the time box's list leaves those times out, and a typed one shows a message. A
    /// <see cref="DateTimeOffset"/> is given in the zone the picker shows.</summary>
    [Parameter]
    public Func<TDateTime, bool>? IsTimeDisabled { get; set; }

    /// <summary>Shows each week's number before its days, by the culture's rule, such as ISO 8601 weeks for de-DE.
    /// </summary>
    [Parameter]
    public bool ShowWeekNumbers { get; set; }

    /// <summary>Content shown under a day's number in the calendar, such as a dot for a booked day. Its context is the
    /// day as a <see cref="DateOnly"/>, whatever <typeparamref name="TDateTime"/> is. Screen readers hear its text
    /// after the date.</summary>
    [Parameter]
    public RenderFragment<DateOnly>? DayTemplate { get; set; }

    /// <summary>The month the calendar opens on while the field is empty, as any date in it, such as a season's first
    /// month. Defaults to today's month. When <see cref="Min"/> and <see cref="Max"/> rule the month out, the calendar
    /// opens on the nearest month they allow.</summary>
    [Parameter]
    public DateOnly? DefaultMonth { get; set; }

    /// <summary>Raised with the first day of the month, as a <see cref="DateOnly"/>, once the field first renders
    /// interactively and whenever the calendar shows another month, so the app can load what
    /// <see cref="DayTemplate"/> shows.</summary>
    [Parameter]
    public EventCallback<DateOnly?> MonthChanged { get; set; }

    /// <summary>How far apart the times in the time box's list are, such as 15 minutes. Without a step, or with one
    /// under five minutes, the list is every half hour; a step that isn't a whole number of minutes adds seconds to the
    /// box.</summary>
    [Parameter]
    public TimeSpan? Step { get; set; }

    /// <summary>How the date box shows and reads dates, such as <c>MM/dd/yyyy</c>. Defaults to the culture's short
    /// date.</summary>
    [Parameter]
    public string? Format { get; set; }

    /// <summary>The culture for the date's format, the month and day names, and the first day of the week. Defaults to
    /// the current culture. Dates are always Gregorian, like the grid, even for a culture with its own calendar, such as
    /// th-TH. It also sets the form the time box shows and reads times in, such as 9:30 PM or 21:30; the box reads a
    /// 24-hour time in any culture.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The day each week starts on in the calendar, such as <see cref="DayOfWeek.Monday"/>, in place of the
    /// culture's. The week numbers follow it. Defaults to the culture's first day.</summary>
    [Parameter]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>Text shown in the date box while it's empty. It is not a label. Leave it null to show the format, such
    /// as MM/DD/YYYY. If you set it, give the format in the field's helper text, since the box only reads dates typed
    /// in that format.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>For a <see cref="DateTimeOffset"/>, the time zone it shows the value in; each date and time the user
    /// chooses takes this zone's offset. Left null, it uses the same zone as every other date the library shows: a
    /// <see cref="TimeZoneInfo"/> cascaded around it, then <see cref="TimeSettings.TimeZone"/>, then the local zone of
    /// the app's <see cref="TimeProvider"/>, which on a server is the server's. A static form shows the value in that
    /// zone but posts it with no offset, and Blazor reads it in the server's, so an unchanged value moves unless the
    /// two zones match.</summary>
    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    /// <summary>Ready-made dates and times shown beside the calendar, such as "Tomorrow at 9". One that can't be chosen
    /// is turned off.</summary>
    [Parameter]
    public IReadOnlyList<DatePreset<TDateTime>>? Presets { get; set; }

    /// <summary>Shows a button that clears the date and time.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>The words the picker shows and says to screen readers.</summary>
    [Parameter]
    public DateTimePickerLabels Labels { get; set; } = new();

    /// <summary>Content before the date box, usually an icon.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the time box and the field's own buttons, such as a unit or a button.</summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>Extra CSS classes for the field's parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    [CascadingParameter]
    private TimeZoneInfo? CascadedTimeZone { get; set; }

    // The zone a DateTimeOffset shows in and takes its offset from.
    private TimeZoneInfo Zone => ShownTime.Zone(TimeZone, CascadedTimeZone, Services);

    // The label names the group of boxes, not one box, unless the browser's own box stands in for both.
    private protected override bool LabelTargetsInput => !RendererInfo.IsInteractive;

    // Neither of its two boxes is the field's one control, so an id it is given stays on its root.
    private protected override bool IdNamesControl => false;

    private protected override InputChecks InputChecks => InputChecks.Required;

    private protected override bool Pastable => SmartPasteField.Takes(typeof(TDateTime));

    // Its boxes don't go through TryParse, so a pasted value gets the checks they make: a disabled date is refused,
    // and the time as written, whatever offset follows it, takes the field's zone.
    private protected override bool TryTakePasted(string text, out TDateTime? taken)
    {
        taken = null;
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var read)
            || (IsDateDisabled?.Invoke(DateOnly.FromDateTime(read.DateTime)) ?? false))
        {
            return false;
        }

        taken = Combine(DateOnly.FromDateTime(read.DateTime), TimeOnly.FromDateTime(read.DateTime));
        return true;
    }

    private string DateId => $"{BoxesId}-date";

    // A static page shows the browser's own date and time box in place of the two boxes.
    private protected override string ControlId => RendererInfo.IsInteractive ? DateId : InputId;

    /// <summary>Creates the picker.</summary>
    public TbDateTimePicker() => _pickTime = new(time => () => Disabled || ReadOnly ? Task.CompletedTask
        : SetTimeTextAsync(TimeOfDay(time)));

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    private string TimeId => $"{BoxesId}-time";

    private string TimeListId => $"{InputId}-times";

    // Min and Max are moments, so what the list leaves out depends on the day; without one it holds every time. A typed
    // date can still wait in its box for a time that can be read.
    private List<TimeOnly> ListTimes =>
        TimesOn(_dateText is not null && TryReadDate(_dateText, out var typed, out _) ? typed : ChosenDate);

    private List<TimeOnly> TimesOn(DateOnly? day) => TimeList.From(TimeOnly.MinValue, Step,
        time => day is not { } date || (IsMoment(date, time) && MomentError(Combine(date, time)) is null));

    private bool IsMoment(DateOnly date, TimeOnly time) =>
        typeof(TDateTime) == typeof(DateTime) || WallTime.IsInRange(date.ToDateTime(time), Zone);

    private TimeOnly? ChosenTime => Chosen is { } chosen ? TimeOnly.FromDateTime(chosen) : null;

    private CultureInfo DateCulture => CalendarDates.Gregorian(Culture ?? CultureInfo.CurrentCulture, FirstDayOfWeek);

    private string DateFormat => Format ?? DateCulture.DateTimeFormat.ShortDatePattern;

    private bool ShowsSeconds => Step is { } step && step.TotalSeconds % 60 != 0;

    private string? StepSeconds => Step is { } step ? step.TotalSeconds.ToString(CultureInfo.InvariantCulture) : null;

    private DateTime? Chosen => Value is { } value ? WallClock(value) : null;

    private DateOnly? ChosenDate => Chosen is { } chosen ? DateOnly.FromDateTime(chosen) : null;

    private protected override Task ValueDeliveredAsync(TDateTime? value) => ShowChosenAsync();

    private Task ShowChosenAsync() => _calendar?.ShowDateAsync(ChosenDate, DefaultMonth) ?? Task.CompletedTask;

    private string? DateText => _dateText ?? ChosenDate?.ToString(DateFormat, DateCulture);

    private int DateChars => CalendarDates.LongestDate(DateFormat, DateCulture);

    private string DatePlaceholder => Placeholder ?? CalendarDates.FormatHint(DateFormat, Localizer);

    // Times with the most and widest digits, morning and evening, one to a line, which the time box sizes itself to.
    private string TimeSamples =>
        string.Join('\n', new[] { 10, 12, 20, 22 }.Select(hour => TimeOfDay(new(hour, 48, 48))));

    private string? TimeText => _timeText ?? (ChosenTime is { } time ? TimeOfDay(time) : null);

    private DateOnly? MinDate => Min is { } min ? DateOnly.FromDateTime(WallClock(min)) : null;

    private DateOnly? MaxDate => Max is { } max ? DateOnly.FromDateTime(WallClock(max)) : null;

    private bool HasEntry => Value is not null || _dateText is { Length: > 0 } || _timeText is { Length: > 0 };

    private static readonly IReadOnlyDictionary<string, object> GridAttributes =
        new Dictionary<string, object> { ["data-tb-popover-focus"] = "" };

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) => _dateInput.FocusAsync(preventScroll);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (typeof(TDateTime) != typeof(DateTime) && typeof(TDateTime) != typeof(DateTimeOffset))
        {
            throw new InvalidOperationException($"{nameof(TbDateTimePicker<TDateTime>)} chooses DateTime or "
                + $"DateTimeOffset, not {typeof(TDateTime).Name}.");
        }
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

        // A new value from the parent replaces what the user typed into either box.
        if (!EqualityComparer<TDateTime?>.Default.Equals(Value, _committed))
        {
            _committed = Value;
            ClearTexts();
        }
    }

    private protected override Task OnResetAsync()
    {
        ClearTexts();
        return Task.CompletedTask;
    }

    // A value that can't be chosen shows a message however it arrived. Typing holds back only a date IsDateDisabled
    // rules out.
    private protected override string? ValueError(TDateTime? value)
    {
        if (value is not { } chosen)
        {
            return null;
        }

        var day = DateOnly.FromDateTime(WallClock(chosen));
        return IsDateDisabled?.Invoke(day) ?? false
            ? string.Format(DateCulture, UnavailableLabel, day.ToString(DateFormat, DateCulture)) : MomentError(chosen);
    }

    // The message for a moment Min, Max or IsTimeDisabled rules out. It skips IsDateDisabled, so the time box still
    // lists a disabled day's times.
    private string? MomentError(TDateTime chosen)
    {
        var early = Min is { } min && Comparer<TDateTime>.Default.Compare(chosen, min) < 0;
        var late = Max is { } max && Comparer<TDateTime>.Default.Compare(chosen, max) > 0;
        return (early || late, Min, Max) switch
        {
            (false, _, _) => IsTimeDisabled?.Invoke(InZone(chosen)) ?? false
                ? string.Format(DateCulture, UnavailableTimeLabel,
                    WallClock(chosen).ToString(ShowsSeconds ? "G" : "g", DateCulture)) : null,
            (_, { } first, { } last) => string.Format(DateCulture, OutOfRangeLabel, Shown(first), Shown(last)),
            (_, { } first, null) => string.Format(DateCulture, AtLeastLabel, Shown(first)),
            (_, null, { } last) => string.Format(DateCulture, AtMostLabel, Shown(last)),
            _ => null,
        };
    }

    private Task SetDateTextAsync(string? text)
    {
        _dateText = text;
        return CommitTextsAsync();
    }

    private Task SetTimeTextAsync(string? text)
    {
        _timeText = text;
        return CommitTextsAsync();
    }

    // The boxes commit together once both can be read. A time with no date waits in its box for one, and a date with no
    // time takes the first listed, or midnight when the list is empty. A picked day is taken as it is, since not every
    // format writes and reads back the same day.
    private async Task CommitTextsAsync(DateOnly? picked = null)
    {
        if (picked is not null)
        {
            _dateText = null;
        }

        var date = picked ?? ChosenDate;
        var time = ChosenTime;
        string? dateError = null;
        _dateBad = _dateText is not null && !TryReadDate(_dateText, out date, out dateError);
        _timeBad = _timeText is not null && !TryReadTime(_timeText, out time);
        if (_dateBad || _timeBad)
        {
            ShowParseError(dateError ?? Message(TbStrings.FieldInvalid), null);
            return;
        }

        if (date is not { } day)
        {
            // The time stays in its box for the next date.
            _timeText = TimeText;
            _dateText = null;
            await CommitAsync(null);
            return;
        }

        ClearTexts();
        await CommitAsync(Combine(day, time ?? TimesOn(day).FirstOrDefault()));
    }

    private Task CommitAsync(TDateTime? value)
    {
        _committed = value;
        // A value that didn't change still takes back a message about text the user has since fixed.
        if (EqualityComparer<TDateTime?>.Default.Equals(value, Value))
        {
            ClearParseError();
        }

        return SetValueAsync(value);
    }

    private bool TryReadDate(string text, out DateOnly? date, out string? error)
    {
        date = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!CalendarDates.TryReadDate(text, DateFormat, DateCulture, out var read))
        {
            error = string.Format(DateCulture, BadDateLabel, FormatHint(DateFormat, Localizer));
            return false;
        }

        if (IsDateDisabled?.Invoke(read) ?? false)
        {
            error = string.Format(DateCulture, UnavailableLabel, text.Trim());
            return false;
        }

        date = read;
        return true;
    }

    private bool TryReadTime(string text, out TimeOnly? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!TimeList.TryRead(text, DateCulture, out var read))
        {
            return false;
        }

        time = read;
        return true;
    }

    // A pick keeps the time and closes the calendar, so focus goes back to its button.
    private async Task PickAsync(DateOnly day)
    {
        await CommitTextsAsync(day);
        await SetOpenAsync(false);
    }

    private bool IsOff(DatePreset<TDateTime> preset) => Disabled || ReadOnly || ValueError(preset.Value) is not null;

    private async Task ChoosePresetAsync(DatePreset<TDateTime> preset)
    {
        ClearTexts();
        await CommitAsync(InZone(preset.Value));
        await SetOpenAsync(false);
        // A preset for the value already chosen changes nothing, but the user may have moved the calendar elsewhere.
        await ShowChosenAsync();
    }

    private async Task SetOpenAsync(bool open)
    {
        if (open != _open)
        {
            _open = open;
            await OpenChanged.InvokeAsync(open);
        }
    }

    // The picker sets the value when a day is picked, so the calendar's own copy needs no handling.
    private static Task KeepCalendarValue(DateOnly? date) => Task.CompletedTask;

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
        ClearTexts();
        await CommitAsync(null);
        // The clear button goes once the value does, so focus moves to the date box instead of the page.
        await _dateInput.FocusAsync();
    }

    private void ClearTexts()
    {
        _dateText = null;
        _timeText = null;
        _dateBad = false;
        _timeBad = false;
    }

    // A message from typing belongs to the box that has it; any other belongs to both.
    private string? AriaInvalid(bool bad) => ShowsInvalid && (bad || !(_dateBad || _timeBad)) ? "true" : null;

    // The time box shows times in the culture's form.
    private string TimeOfDay(TimeOnly time) => time.ToString(ShowsSeconds ? "T" : "t", DateCulture);

    private string Shown(TDateTime value) => WallClock(value).ToString("g", DateCulture);

    // A DateTime as written, and a DateTimeOffset in the zone it shows in.
    private DateTime WallClock(TDateTime value) =>
        InZone(value) is DateTimeOffset offset ? offset.DateTime : (DateTime)(object)value;

    private TDateTime InZone(TDateTime value) =>
        value is DateTimeOffset offset ? (TDateTime)(object)TimeZoneInfo.ConvertTime(offset, Zone) : value;

    // A DateTime keeps its kind. A DateTimeOffset is the moment that wall time names in the zone.
    private TDateTime Combine(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time);
        if (typeof(TDateTime) == typeof(DateTime))
        {
            return (TDateTime)(object)(Value is DateTime old ? DateTime.SpecifyKind(local, old.Kind) : local);
        }

        return (TDateTime)(object)WallTime.ToInstant(local, Zone);
    }

    private string DateLabel => Labels.Date ?? Localizer[TbStrings.DateTimePickerDate];
    private string TimeLabel => Labels.Time ?? Localizer[TbStrings.DateTimePickerTime];
    private string OpenLabel => Labels.Open ?? Localizer[TbStrings.DatePickerOpen];
    private string PresetsLabel => Labels.Presets ?? Localizer[TbStrings.DateRangePickerPresets];
    private string ClearLabel => Labels.Clear ?? Localizer[TbStrings.DatePickerClear];
    private string BadDateLabel => Labels.BadDate ?? Localizer[TbStrings.DatePickerBadDate];
    private string UnavailableLabel => Labels.Unavailable ?? Localizer[TbStrings.DatePickerUnavailable];
    private string OutOfRangeLabel => Labels.OutOfRange ?? Localizer[TbStrings.DateTimePickerOutOfRange];
    private string AtLeastLabel => Labels.AtLeast ?? Localizer[TbStrings.TimePickerAtLeast];
    private string AtMostLabel => Labels.AtMost ?? Localizer[TbStrings.TimePickerAtMost];
    private string EmptyTimesLabel => Labels.EmptyTimes ?? Localizer[TbStrings.SelectEmpty];
    private string UnavailableTimeLabel => Labels.UnavailableTime ?? Localizer[TbStrings.TimePickerUnavailable];
    private string OpenTimesLabel => Labels.OpenTimes ?? Localizer[TbStrings.TimePickerOpen];

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        var emptied = _hadDate && ChosenDate is null;
        _hadDate = ChosenDate is not null;
        if (emptied && _calendar is not null)
        {
            await _calendar.ShowEmptyAsync();
        }

        if (!firstRender || !RendererInfo.IsInteractive)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/time-picker.js");
            if (IsDisposed)
            {
                return;
            }

            // The list's opening and closing need nothing from the server.
            _events = DotNetObjectReference.Create(
                new AutocompleteEvents(DispatchExceptionAsync, _ => Task.CompletedTask, () => Task.CompletedTask));
            var handle = await module.InvokeAsync<IJSObjectReference?>("createTimePicker", _timeInput, _timeList,
                _events);
            if (handle is not null && IsDisposed)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
        }
        catch (JSDisconnectedException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Blazor calls only DisposeAsync when both exist, so the field's own cleanup has to run from here.
        Dispose();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
