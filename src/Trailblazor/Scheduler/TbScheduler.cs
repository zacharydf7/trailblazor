using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A calendar of events: a day, a week or a work week of time slots in the user's time zone, with all-day
/// events in a row above, a month of days with each day's events stacked in its cell, an agenda that lists a
/// week's events by day, or a timeline with a row for each resource. Users move between periods, select slots or days
/// for a new event and open an event, by pointer or with a grid's keys. It shows events and
/// doesn't edit them: the app opens its own form from <see cref="OnSlotSelect"/> and <see cref="OnItemClick"/>.
/// </summary>
/// <typeparam name="TEvent">The type of the events.</typeparam>
public partial class TbScheduler<TEvent> : IAsyncDisposable
{
    private static readonly Icon PreviousIcon = BuiltInIcons.ChevronStart with { MirrorsInRightToLeft = true };
    private static readonly Icon NextIcon = BuiltInIcons.ChevronEnd with { MirrorsInRightToLeft = true };

    private static readonly IReadOnlyList<SchedulerView> AllViews =
        [SchedulerView.Day, SchedulerView.Week, SchedulerView.WorkWeek, SchedulerView.Month, SchedulerView.Agenda];

    private ElementReference _grid;
    private IJSObjectReference? _script;
    private DotNetObjectReference<SchedulerEvents>? _events;
    private ITimer? _ticker;
    private bool _disposed;
    private bool _started;
    // The date and view on show, and the ones last given, so a parent's render that passes the same ones keeps what
    // the user moved to.
    private DateOnly _date;
    private DateOnly? _givenDate;
    private SchedulerView _view;
    private SchedulerView _givenView;
    private IReadOnlyList<DateOnly> _days = [];
    private SchedulerPlacement<TEvent> _placement = new([], [], 0);
    private ILookup<(int Day, int Slot), TimedEvent<TEvent>> _cells = Array.Empty<TimedEvent<TEvent>>()
        .ToLookup(piece => (piece.Day, piece.Slot));
    private ILookup<int, AllDayEvent<TEvent>> _bars = Array.Empty<AllDayEvent<TEvent>>().ToLookup(bar => bar.First);
    private Dictionary<(int Day, int Slot), int> _starts = [];
    private MonthPlacement<TEvent> _month = new([], []);
    private ILookup<int, MonthEvent<TEvent>> _monthBars = Array.Empty<MonthEvent<TEvent>>().ToLookup(bar => bar.First);
    private IReadOnlyList<IReadOnlyList<AgendaEntry<TEvent>>> _agenda = [];
    private ElementReference _agendaList;
    // The offer that shows the agenda removes itself, so focus moves into the agenda once it renders.
    private bool _focusAgenda;
    // The slots a printed day or week keeps: the working day, widened to the period's events.
    private (int First, int Last) _printed;
    // The slots the day, week and work week views draw each day.
    private (int First, int Last) _shownSlots;
    // The month day whose "+N more" list is open, so opening an event from it closes it.
    private int? _moreDay;
    // Counts the selections, openings and moves the app has answered, so a test can wait for its own.
    private int _handled;
    private readonly ItemHandlers<TEvent, Func<MouseEventArgs, Task>> _open;
    // Names each event to the script, the same name across renders, so a move reported late still finds its event.
    private readonly KeyIds _ids = new();
    // Set while a move is checked and saved, so a second drop or key press in the meantime puts its event back.
    private bool _moving;

    /// <summary>Creates the scheduler.</summary>
    public TbScheduler() => _open = new(item => args => OpenAsync(item, args));

    /// <summary>Names the scheduler for screen readers, such as "Room bookings". Required.</summary>
    [Parameter, EditorRequired]
    public string AriaLabel { get; set; } = "";

    /// <summary>How the period shows: a day, a week, a work week, a month, an agenda or a timeline. Defaults to
    /// <see cref="SchedulerView.Week"/>.</summary>
    [Parameter]
    public SchedulerView View { get; set; } = SchedulerView.Week;

    /// <summary>Raised when the user switches views.</summary>
    [Parameter]
    public EventCallback<SchedulerView> ViewChanged { get; set; }

    /// <summary>The views the toolbar offers, in order. With one, the toolbar shows no view buttons. Defaults to the
    /// day, week, work week, month and agenda views; add <see cref="SchedulerView.Timeline"/> to offer the timeline.
    /// </summary>
    [Parameter]
    public IReadOnlyList<SchedulerView> Views { get; set; } = AllViews;

    /// <summary>A date in the period to show, in the scheduler's time zone. Null shows the period with today.</summary>
    [Parameter]
    public DateOnly? Date { get; set; }

    /// <summary>Raised with a date in the new period when the user moves to another one.</summary>
    [Parameter]
    public EventCallback<DateOnly?> DateChanged { get; set; }

    /// <summary>The events, held in memory. Give these or <see cref="DataProvider"/>.</summary>
    [Parameter]
    public IEnumerable<TEvent>? Items { get; set; }

    /// <summary>When an event starts. An app that stores a UTC <see cref="DateTime"/> wraps it:
    /// <c>e =&gt; new DateTimeOffset(e.StartUtc, TimeSpan.Zero)</c>. Required.</summary>
    [Parameter, EditorRequired]
    public Func<TEvent, DateTimeOffset> ItemStart { get; set; } = default!;

    /// <summary>When an event ends. An event shorter than half a slot still shows half a slot tall. Required.
    /// </summary>
    [Parameter, EditorRequired]
    public Func<TEvent, DateTimeOffset> ItemEnd { get; set; } = default!;

    /// <summary>An event's text, such as its title, which it shows and is named by. Required.</summary>
    [Parameter, EditorRequired]
    public Func<TEvent, string> ItemText { get; set; } = default!;

    /// <summary>Whether an event lasts all day. An all-day event shows in the row above the slots, on the dates its
    /// start and end give as written, in every time zone, as a holiday does. Its end is the midnight after its last
    /// day, as calendars store it: an event on June 19 and 20 ends at the start of June 21.</summary>
    [Parameter]
    public Func<TEvent, bool>? ItemAllDay { get; set; }

    /// <summary>Draws an event's content in place of its text and time. Screen readers hear what it shows, followed
    /// by the event's times.</summary>
    [Parameter]
    public RenderFragment<TEvent>? ItemTemplate { get; set; }

    /// <summary>A tone for an event's border and background, wherever it's drawn, such as one for each category. Color
    /// alone doesn't reach everyone, so say the same thing in <see cref="ItemText"/> or <see cref="ItemTemplate"/>, in
    /// words or an icon. Null keeps the primary color.</summary>
    [Parameter]
    public Func<TEvent, Tone?>? ItemTone { get; set; }

    /// <summary>CSS classes for an event, wherever it's drawn, such as one that gives a room a color of its own by
    /// setting <c>--tb-scheduler-event-border</c> and <c>--tb-scheduler-event-background</c>, which win over
    /// <see cref="ItemTone"/>.</summary>
    [Parameter]
    public Func<TEvent, string?>? ItemClass { get; set; }

    /// <summary>Extra attributes for an event's button, such as a <c>data-*</c> hook for a test. Any attribute the
    /// scheduler sets itself wins, such as its ARIA attributes, <c>data-*</c> hooks, <c>style</c> and <c>class</c>;
    /// use <see cref="ItemClass"/> to add classes. An event over several days or in a "+N more" list has more than one
    /// button, so don't give it an <c>id</c>.</summary>
    [Parameter]
    public Func<TEvent, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    /// <summary>More items for an event's menu, such as a <see cref="TbMenuItem"/> for Duplicate and one for Delete,
    /// after "Change time…". When it's set, every event has the menu, on a right-click, a long press, Shift+F10 or the
    /// context menu key, so draw at least one item for every event.</summary>
    [Parameter]
    public RenderFragment<TEvent>? ItemMenuTemplate { get; set; }

    /// <summary>The items of a menu for the slots, such as a <see cref="TbMenuItem"/> for "New booking" and one for
    /// "Block this time". The menu opens on a right-click, a long press, Shift+F10 or the context menu key, on an empty
    /// part of a slot, all-day cell or month day. The template gets the slot as <see cref="OnSlotSelect"/> would, or
    /// the whole selection when the slot is part of one. An event never opens its slot's menu; give it one with
    /// <see cref="ItemMenuTemplate"/>. Draw at least one item for every slot.</summary>
    [Parameter]
    public RenderFragment<SchedulerSlot>? SlotMenuTemplate { get; set; }

    /// <summary>The zone the events show in, such as the user's. Without it, a zone cascaded around the scheduler, then
    /// the app's from <c>TrailblazorOptions.Times.TimeZone</c>, then the local zone of the app's
    /// <see cref="TimeProvider"/>.</summary>
    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    /// <summary>The culture that writes dates and times and gives the first day of the week. Defaults to the current
    /// culture.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The day the week and month views start their weeks on, in place of the culture's.</summary>
    [Parameter]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>How long each slot is. It must divide a day and be at least five minutes. Defaults to 30 minutes.
    /// </summary>
    [Parameter]
    public TimeSpan SlotDuration { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>How many rows of events each day shows in the month view. When a day has more, a "+N more" button
    /// under them lists all of that day's events. It must be at least 1. Defaults to 3.</summary>
    [Parameter]
    public int MonthEventRows { get; set; } = 3;

    /// <summary>The level of the agenda view's day headings, from 1 to 6, to fit the page's outline. Defaults to 3.
    /// </summary>
    [Parameter]
    public int AgendaHeadingLevel { get; set; } = 3;

    /// <summary>When the working day starts. Slots before it are shaded, the grid scrolls to it, and Ctrl+Home moves
    /// to it. Defaults to 8:00.</summary>
    [Parameter]
    public TimeOnly WorkDayStart { get; set; } = new(8, 0);

    /// <summary>When the working day ends. Slots from it on are shaded, and Ctrl+End moves to the slot before it.
    /// Defaults to 17:00.</summary>
    [Parameter]
    public TimeOnly WorkDayEnd { get; set; } = new(17, 0);

    /// <summary>The days the work week view shows, always in the order of the week. It must hold at least one. Defaults
    /// to Monday to Friday.</summary>
    [Parameter]
    public IReadOnlyCollection<DayOfWeek> WorkDays { get; set; } = [DayOfWeek.Monday, DayOfWeek.Tuesday,
        DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    /// <summary>The time each day starts at in the day, week, work week and timeline views, such as 7:00 for a clinic
    /// that opens at 8:00. When an event in the period needs an earlier slot, every day shows from that slot,
    /// so no event is hidden. Defaults to midnight.</summary>
    [Parameter]
    public TimeOnly DayStart { get; set; }

    /// <summary>The time each day ends at in the day, week, work week and timeline views. Midnight is the end of the
    /// day, and any other time must come after <see cref="DayStart"/>. When an event in the period needs a later slot,
    /// every day shows to that slot, so no event is hidden. Defaults to midnight.</summary>
    [Parameter]
    public TimeOnly DayEnd { get; set; }

    /// <summary>Raised when the user selects slots, by a click, a drag across a day's slots or the keys, such as to
    /// open a form for a new event. In the month view, a day selected is an all-day slot. The agenda view selects
    /// nothing.</summary>
    [Parameter]
    public EventCallback<SchedulerSlot> OnSlotSelect { get; set; }

    /// <summary>Raised when the user opens an event, by a click or with Enter on it, or with Space on one that can't
    /// move.</summary>
    [Parameter]
    public EventCallback<TEvent> OnItemClick { get; set; }

    /// <summary>Whether the user may move an event: drag it, pick it up with Space and move it with the arrow keys, or
    /// choose "Change time…" from its menu. Without it, every event can move once <see cref="OnMove"/> is set.
    /// </summary>
    [Parameter]
    public Func<TEvent, bool>? ItemMovable { get; set; }

    /// <summary>Asked whether a move is allowed: as a drag or a key reaches each new place, again at the drop, and
    /// before "Change time…" closes.
    /// <see cref="MoveCheck.Refuse"/> keeps the event where it was, shows its reason beside the event and reads it
    /// out.</summary>
    [Parameter]
    public Func<SchedulerMove<TEvent>, Task<MoveCheck>>? CanMove { get; set; }

    /// <summary>Raised when the user moves or resizes an event. The app saves the new times, and the scheduler shows
    /// the event where the app's data then puts it; with <see cref="DataProvider"/>, it loads the period again first.
    /// Events move only when this is set.</summary>
    [Parameter]
    public EventCallback<SchedulerMove<TEvent>> OnMove { get; set; }

    /// <summary>Whether a timed event that can move can also be resized in the day, week, work week and timeline views,
    /// by dragging its end or, once picked up, with Shift and the Up and Down Arrow keys, or Left and Right in the
    /// timeline. Defaults to true.</summary>
    [Parameter]
    public bool Resizable { get; set; } = true;

    /// <summary>Counts the scheduler's use under this name: in <c>trailblazor.control.shown</c> once as it first
    /// renders, and in <c>trailblazor.control.used</c> with an action: <c>change_view</c> each time the user switches
    /// views, <c>page</c> each time they move to another period, <c>select</c> each time they select a time,
    /// <c>retry</c> each time they load again after a failure, <c>activate</c> each time they open an event when
    /// <see cref="OnItemClick"/> is set, and <c>move</c> or <c>resize</c> each time they move an event or change its
    /// end, with the input <c>pointer</c> or <c>keyboard</c>, or <c>refuse</c> when <see cref="CanMove"/>
    /// refuses a drop or a time chosen in "Change time…". Which event, slot or date is never recorded.
    /// </summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    /// <summary>The words it shows and says.</summary>
    [Parameter]
    public SchedulerLabels Labels { get; set; } = new();

    [CascadingParameter]
    private TimeZoneInfo? CascadedTimeZone { get; set; }

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IDialogService Dialogs { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    // The delays of the tooltips on titles and times that don't fit their events.
    private TooltipSettings Tooltips =>
        Services.GetRequiredService<IOptions<TrailblazorOptions>>().Value.Tooltips;

    private TimeZoneInfo Zone => ShownTime.Zone(TimeZone, CascadedTimeZone, Services);

    private TimeProvider Clock => Services.GetService<TimeProvider>() ?? TimeProvider.System;

    private CultureInfo DateCulture => CalendarDates.Gregorian(Culture ?? CultureInfo.CurrentCulture, FirstDayOfWeek);

    private DateTime Now => TimeZoneInfo.ConvertTime(Clock.GetUtcNow(), Zone).DateTime;

    private DateOnly Today => DateOnly.FromDateTime(Now);

    private int Slots => (int)(TimeSpan.FromDays(1) / SlotDuration);

    private int Step => _view switch
    {
        SchedulerView.Day => 1,
        SchedulerView.Timeline => TimelineDays,
        _ => 7,
    };

    private int WorkFirst => (int)(WorkDayStart.ToTimeSpan() / SlotDuration);

    private int WorkLast => Math.Max(WorkFirst, (int)Math.Ceiling(WorkDayEnd.ToTimeSpan() / SlotDuration) - 1);

    private int DayFirst => (int)(DayStart.ToTimeSpan() / SlotDuration);

    private int DayLast => DayEnd == TimeOnly.MinValue ? Slots - 1
        : (int)Math.Ceiling(DayEnd.ToTimeSpan() / SlotDuration) - 1;

    // Whether the view has slots of time, so it leaves out the hours before DayStart and after DayEnd.
    private bool HasSlots => _view is not (SchedulerView.Month or SchedulerView.Agenda);

    // The working day's first or last slot, or the nearest one shown.
    private int NearestShown(int slot) => HasSlots ? Math.Clamp(slot, _shownSlots.First, _shownSlots.Last) : slot;

    private IEnumerable<TEvent> Given => DataProvider is null ? Items ?? [] : _loaded;

    private IReadOnlyList<TEvent> Shown => _shown;

    /// <summary>Loads the period's events again through <see cref="DataProvider"/>, or lays out
    /// <see cref="Items"/> again after the app changed them in place.</summary>
    public async Task RefreshAsync()
    {
        _made = [];
        await LoadAsync(force: true);
        Place();
        StateHasChanged();
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (SlotDuration < TimeSpan.FromMinutes(5) || TimeSpan.FromDays(1).Ticks % SlotDuration.Ticks != 0)
        {
            throw new ArgumentException($"{nameof(SlotDuration)} must divide a day and be at least five minutes.");
        }

        if (WorkDayEnd <= WorkDayStart)
        {
            throw new ArgumentException($"{nameof(WorkDayEnd)} must come after {nameof(WorkDayStart)}.");
        }

        if (DayEnd != TimeOnly.MinValue && DayEnd <= DayStart)
        {
            throw new ArgumentException($"{nameof(DayEnd)} must come after {nameof(DayStart)}, or be midnight.");
        }

        if (WorkDays.Count == 0)
        {
            throw new ArgumentException($"{nameof(WorkDays)} must have at least one day.");
        }

        if (MonthEventRows < 1)
        {
            throw new ArgumentException($"{nameof(MonthEventRows)} must be at least 1.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(AgendaHeadingLevel, 1, nameof(AgendaHeadingLevel));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(AgendaHeadingLevel, 6, nameof(AgendaHeadingLevel));
        ArgumentOutOfRangeException.ThrowIfLessThan(TimelineDays, 1, nameof(TimelineDays));
        ArgumentOutOfRangeException.ThrowIfLessThan(TimelineEventRows, 1, nameof(TimelineEventRows));
        if (ItemRecurrence is not null && ItemOccurrence is null)
        {
            throw new ArgumentException($"{nameof(ItemOccurrence)} is required with {nameof(ItemRecurrence)}.");
        }

        ReadResources();

        if (!_started || Date != _givenDate)
        {
            _date = Date ?? Today;
            _givenDate = Date;
        }

        if (!_started || View != _givenView)
        {
            _view = View;
            _givenView = View;
        }

        _started = true;
        _days = DaysOf(_date, _view);
        Place();
        await LoadAsync(force: false);
        Place();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusAgenda && IsAgenda)
        {
            _focusAgenda = false;
            await _agendaList.FocusAsync();
        }

        if (!firstRender)
        {
            return;
        }

        Telemetry.Rendered(TelemetryName);
        if (!RendererInfo.IsInteractive)
        {
            return;
        }

        // The "now" line moves on each minute.
        var untilNext = TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(Clock.GetUtcNow().Ticks % TimeSpan.TicksPerMinute);
        _ticker = Clock.CreateTimer(_ => InvokeAsync(StateHasChanged), null, untilNext, TimeSpan.FromMinutes(1));
        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/scheduler.js");
            if (_disposed)
            {
                return;
            }

            _events = DotNetObjectReference.Create(new SchedulerEvents(DispatchExceptionAsync, SelectAsync,
                date => ShowDateAsync(date, "keyboard"), () => AriaLabel, CheckMoveAsync, StepAsync, PickUp, PutBack,
                Hold, DropAsync, WindowAsync, FindEvents));
            var script = await module.InvokeAsync<IJSObjectReference?>("attachScheduler", _grid, _events);
            if (script is null)
            {
                return;
            }

            if (_disposed)
            {
                await script.DisposeHandleAsync();
                return;
            }

            _script = script;
            StateHasChanged();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the scheduler went with it.
        }
    }

    private IReadOnlyList<DateOnly> DaysOf(DateOnly date, SchedulerView view)
    {
        if (view == SchedulerView.Day)
        {
            return [date];
        }

        if (view == SchedulerView.Agenda)
        {
            return [.. Enumerable.Range(0, 7).Select(date.AddDays)];
        }

        if (view == SchedulerView.Timeline)
        {
            return [.. Enumerable.Range(0, TimelineDays).Select(date.AddDays)];
        }

        if (view == SchedulerView.Month)
        {
            var month = CalendarDates.FirstOfMonth(date);
            var weeks = CalendarDates.Weeks(month, DateCulture).Count();
            var start = WeekStart(month);
            return [.. Enumerable.Range(0, weeks * 7).Select(start.AddDays)];
        }

        var first = WeekStart(date);
        var week = Enumerable.Range(0, 7).Select(first.AddDays);
        return view == SchedulerView.WorkWeek
            ? [.. week.Where(day => WorkDays.Contains(day.DayOfWeek))]
            : [.. week];
    }

    private DateOnly WeekStart(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek - (int)DateCulture.DateTimeFormat.FirstDayOfWeek + 7) % 7));

    private SchedulerRequest Request => new(WallTime.ToInstant(_days[0].ToDateTime(TimeOnly.MinValue), Zone),
        WallTime.ToInstant(_days[^1].AddDays(1).ToDateTime(TimeOnly.MinValue), Zone)) { ResourceKeys = RequestedKeys };

    private void Place()
    {
        if (!IsTimeline)
        {
            _windowShown = false;
            _held = null;
            _timelineAxis = null;
        }

        _shown = Expand(Given);
        _open.KeepOnly(Shown);
        _ids.Keep(Shown.Select(item => (object)item!).ToHashSet());
        if (_view == SchedulerView.Month)
        {
            _month = SchedulerLayout.PlaceMonth(Shown, _days, Zone, MonthEventRows, ItemStart, ItemEnd, ItemAllDay);
            _monthBars = _month.Bars.ToLookup(bar => bar.First);
            return;
        }

        if (_view == SchedulerView.Agenda)
        {
            _agenda = SchedulerLayout.PlaceAgenda(Shown, _days, Zone, ItemStart, ItemEnd, ItemAllDay);
            return;
        }

        var period = new TimeAxis(_days[0], _days.Count, Zone, SlotDuration);
        if (IsTimeline)
        {
            PlaceTimeline(period);
            return;
        }

        _axis = period;
        _placement = SchedulerLayout.Place(Shown, _days, Zone, SlotDuration, ItemStart, ItemEnd, ItemAllDay,
            HasResourceColumns ? ResourceOf : null, ColumnsPerDay);
        _cells = _placement.Timed.ToLookup(piece => (piece.Day, piece.Slot));
        _bars = _placement.AllDay.ToLookup(bar => bar.First);
        _starts = _placement.Timed.Where(piece => !piece.Continues).GroupBy(piece => (piece.Day, piece.Slot))
            .ToDictionary(group => group.Key, group => group.Count());
        foreach (var bar in _placement.AllDay)
        {
            _starts[(bar.First, -1)] = _starts.GetValueOrDefault((bar.First, -1)) + 1;
        }

        _shownSlots = WithEvents(DayFirst, DayLast);
        _printed = WithEvents(WorkFirst, WorkLast);
    }

    // The slots from first to last, widened to the period's events.
    private (int First, int Last) WithEvents(int first, int last) =>
        _placement.Timed.Aggregate((First: first, Last: last), (slots, piece) => (Math.Min(slots.First, piece.Slot),
            Math.Max(slots.Last, piece.Slot + (int)Math.Ceiling(piece.Offset + piece.Span) - 1)));

    private bool IsMovable(TEvent item) => OnMove.HasDelegate && ItemMovable?.Invoke(item) != false;

    private bool IsAllDay(TEvent item) => ItemAllDay?.Invoke(item) == true;

    // Only a timed event in a grid of times has an end to drag.
    private bool IsResizable(TEvent item) =>
        Resizable && IsMovable(item) && !IsAllDay(item) && HasSlots;

    private string IdOf(TEvent item) => _ids.IdOf(item!);

    private string HintId => field ??= $"tb-scheduler-{ElementIds.For(Services).Next()}-hint";

    private string MenuHintId => $"{HintId}-menu";

    private string SlotMenuHintId => $"{HintId}-slot-menu";

    // One menu serves the events and the slots, so its name doesn't change with what it opened on.
    private string MenuLabel => SlotMenuTemplate is null
        ? Labels.EventActions ?? Localizer[TbStrings.SchedulerEventActions]
        : Labels.CalendarActions ?? Localizer[TbStrings.SchedulerCalendarActions];

    private bool HasMenu(TEvent item) => IsMovable(item) || ItemMenuTemplate is not null;

    // The key the menu opens for, on every piece of an event that has a menu: one that can move, or any event when the
    // app adds items. Null also drops a data-context-key from ItemAttributes, which would open an empty menu. With
    // SlotMenuTemplate, an event with no menu gets an empty key, so its slot's menu doesn't open on it.
    private string? MenuKey(TEvent item) => HasMenu(item) ? IdOf(item) : SlotMenuTemplate is null ? null : "";

    // The key the menu opens for on a slot: the date, the first and last slot, and the resource's place. The script
    // widens it to the slots selected. A day's all-day cell and a month's day are slot -1.
    private string? SlotKey(string date, string slot, string? resource) =>
        SlotMenuTemplate is null ? null : $"slot:{date}:{slot}:{slot}:{resource}";

    private string? ColumnSlotKey(int column, int slot) => SlotMenuTemplate is null ? null
        : SlotKey(CalendarDates.Iso(_days[DayOf(column)]), slot.ToString(CultureInfo.InvariantCulture),
            HasResourceColumns ? ResourceAt(column).ToString(CultureInfo.InvariantCulture) : null);

    private SchedulerSlot? SlotOf(string? key)
    {
        var invariant = CultureInfo.InvariantCulture;
        if (SlotMenuTemplate is null || key?.Split(':') is not ["slot", var day, var from, var to, var resource]
            || !DateOnly.TryParseExact(day, "yyyy-MM-dd", invariant, DateTimeStyles.None, out var date)
            || !int.TryParse(from, invariant, out var first) || !int.TryParse(to, invariant, out var last))
        {
            return null;
        }

        return SlotOf(date, first, last, int.TryParse(resource, invariant, out var place) ? place : -1);
    }

    private string EventClass(TEvent item) => ClassNames.Join(
        ItemTone?.Invoke(item) is { } tone ? ClassNames.Modifier("tb-scheduler__event", tone) : null,
        ItemClass?.Invoke(item));

    // An event's own attributes from the app, with the description of its keys and, for a piece that moves in the grid,
    // what the move script reads: its key, where it starts, and whether its end can be dragged.
    private IReadOnlyDictionary<string, object>? EventAttributes(TEvent item, bool moves)
    {
        var own = ItemAttributes?.Invoke(item);
        if (!HasMenu(item))
        {
            return own;
        }

        var attributes = own is null ? [] : new Dictionary<string, object>(own);
        if (!moves || !IsMovable(item))
        {
            attributes["aria-describedby"] = MenuHintId;
            return attributes;
        }

        var (date, slot, length) = StartOf(item);
        attributes["aria-describedby"] = HintId;
        attributes["data-key"] = IdOf(item);
        attributes["data-movable"] = "";
        attributes["data-start"] = CalendarDates.Iso(date);
        attributes["data-start-slot"] = slot;
        attributes["data-length"] = length;
        if (IsResizable(item))
        {
            var end = TimeZoneInfo.ConvertTime(ItemEnd(item), Zone).DateTime;
            attributes["data-resizable"] = "";
            attributes["data-end-slot"] = EndSlot(end, date);
            if (end.TimeOfDay.Ticks % SlotDuration.Ticks != 0)
            {
                attributes["data-end-inside"] = "";
            }
        }

        return attributes;
    }

    // When an event starts and ends in the scheduler's zone, as the ISO 8601 interval its data-when shows. One that
    // lasts all day has its dates alone: its first, and the one after its last, unless that's the calendar's last.
    private string When(TEvent item)
    {
        var (start, end) = (ItemStart(item), ItemEnd(item));
        if (!IsAllDay(item))
        {
            return $"{TimeZoneInfo.ConvertTime(start, Zone):s}/{TimeZoneInfo.ConvertTime(end, Zone):s}";
        }

        var (first, last) = SchedulerLayout.Dates(start.DateTime, end.DateTime);
        return $"{CalendarDates.Iso(first)}/{CalendarDates.Iso(last < DateOnly.MaxValue ? last.AddDays(1) : last)}";
    }

    private bool TryFind(string id, out TEvent item)
    {
        foreach (var shown in Shown)
        {
            if (IdOf(shown) == id)
            {
                item = shown;
                return true;
            }
        }

        item = default!;
        return false;
    }

    // Where the script reads an event's start from: the date and slot it starts in, -1 for an all-day event or in the
    // month view, and how many slots long it is.
    private (DateOnly Date, int Slot, int Length) StartOf(TEvent item)
    {
        var (start, end) = (ItemStart(item), ItemEnd(item));
        if (IsAllDay(item))
        {
            return (DateOnly.FromDateTime(start.DateTime), -1, 0);
        }

        var wall = TimeZoneInfo.ConvertTime(start, Zone).DateTime;
        var slot = _view == SchedulerView.Month ? -1 : (int)(wall.TimeOfDay.Ticks / SlotDuration.Ticks);
        return (DateOnly.FromDateTime(wall), slot, Math.Max(1, (int)Math.Ceiling((end - start) / SlotDuration)));
    }

    // The slot that holds a timed event's wall end, counted from the start of the day it starts on.
    private int EndSlot(DateTime end, DateOnly startDate) =>
        (DateOnly.FromDateTime(end).DayNumber - startDate.DayNumber) * Slots
            + (int)(end.TimeOfDay.Ticks / SlotDuration.Ticks);

    // The move to the slot of a date, keeping how far into its slot the event starts, with its end moved grow slots
    // more; a slot of -1 keeps its time of day. A wall time the clocks skip lands after the gap, and the event keeps its
    // length as elapsed time. An all-day event keeps its dates as written. A resource of -1 keeps the event's own, and
    // any other is the place of the one it moves to among the Resources. Null when nothing would change.
    private SchedulerMove<TEvent>? MoveOf(TEvent item, DateOnly date, int slot, int grow, int resource)
    {
        var (start, end) = (ItemStart(item), ItemEnd(item));
        DateTimeOffset from;
        DateTimeOffset to;
        if (IsAllDay(item))
        {
            var days = date.DayNumber - DateOnly.FromDateTime(start.DateTime).DayNumber;
            (from, to) = (start.AddDays(days), end.AddDays(days));
        }
        else
        {
            var wall = TimeZoneInfo.ConvertTime(start, Zone).DateTime;
            var into = slot < 0 ? wall.TimeOfDay
                : slot * SlotDuration + TimeSpan.FromTicks(wall.TimeOfDay.Ticks % SlotDuration.Ticks);
            from = WallTime.ToInstant(date.ToDateTime(TimeOnly.MinValue) + into, Zone);
            to = from + (end - start);
            if (grow != 0)
            {
                to = WallTime.ToInstant(TimeZoneInfo.ConvertTime(to, Zone).DateTime + grow * SlotDuration, Zone);
            }
        }

        var key = resource >= 0 && resource < ResourceList.Count ? ResourceList[resource].Key
            : ItemResource?.Invoke(item);
        return to <= from || (from == start && to == end && Equals(key, ItemResource?.Invoke(item))) ? null
            : Moving(item, from, to, key);
    }

    private SchedulerMove<TEvent> Moving(TEvent item, DateTimeOffset start, DateTimeOffset end, object? resource) =>
        Moving(item, start, end, resource, OccurrenceOf(item));

    private SchedulerMove<TEvent> Moving(TEvent item, DateTimeOffset start, DateTimeOffset end, object? resource,
        (TEvent Series, DateTimeOffset OriginalStart)? occurrence)
    {
        var old = ItemResource?.Invoke(item);
        return new(item, start, end)
        {
            OldStart = ItemStart(item),
            OldEnd = ItemEnd(item),
            ResourceKey = resource,
            OldResourceKey = old,
            Resized = start == ItemStart(item) && end != ItemEnd(item) && Equals(resource, old),
            Series = occurrence is { } made ? made.Series : default,
            OriginalStart = occurrence?.OriginalStart,
        };
    }

    private async Task<MoveCheck> AskAsync(SchedulerMove<TEvent> move) =>
        CanMove is null ? MoveCheck.Allow : await CanMove(move);

    // A refused drop or dialog is counted; the checks while an event moves aren't.
    private async Task<MoveCheck> AskToMoveAsync(SchedulerMove<TEvent> move)
    {
        var check = await AskAsync(move);
        if (!check.Allowed)
        {
            Telemetry.Used(TelemetryName, "refuse");
        }

        return check;
    }

    private async Task<MoveCheck> CheckMoveAsync(string id, DateOnly date, int slot, int grow, int resource) =>
        !TryFind(id, out var item) || !IsMovable(item) ? new(false)
            : MoveOf(item, date, slot, grow, resource) is { } move ? await AskAsync(move) : MoveCheck.Allow;

    // Reads out where a picked-up event would go, with its resource when it moves to another, or why it can't.
    private async Task<MoveCheck> StepAsync(string id, DateOnly date, int slot, int grow, int resource)
    {
        if (!TryFind(id, out var item) || !IsMovable(item))
        {
            return new(false);
        }

        var move = MoveOf(item, date, slot, grow, resource);
        var check = move is null ? MoveCheck.Allow : await AskAsync(move);
        Announcer.Polite(!check.Allowed && check.Reason is { } reason ? reason
            : Join(ItemText(item), WhereText(move, item)));
        return check;
    }

    // Where an event would go or went: its times, after the resource's name when it moves to another resource.
    private string WhereText(SchedulerMove<TEvent>? move, TEvent item)
    {
        var when = WhenText(move?.Start ?? ItemStart(item), move?.End ?? ItemEnd(item), IsAllDay(item));
        return move is not null && !Equals(move.ResourceKey, move.OldResourceKey) && ResourceName(move.ResourceKey) is
            { } name ? Join(name, when) : when;
    }

    private void PickUp(string id)
    {
        if (TryFind(id, out var item) && IsMovable(item))
        {
            Hold(id, true);
            var said = Format(Labels.PickedUp ?? Localizer[TbStrings.SchedulerPickedUp], ItemText(item));
            var resizeKeys = IsTimeline ? Labels.ResizeAlongKeys ?? Localizer[TbStrings.SchedulerResizeAlongKeys]
                : Labels.ResizeKeys ?? Localizer[TbStrings.SchedulerResizeKeys];
            Announcer.Polite(IsResizable(item) ? $"{said} {resizeKeys}" : said);
        }
    }

    private void PutBack(string id)
    {
        LetGo(id);
        SayPutBack(id);
    }

    private void SayPutBack(string id)
    {
        if (TryFind(id, out var item))
        {
            Announcer.Polite(Format(Labels.PutBack ?? Localizer[TbStrings.SchedulerPutBack], ItemText(item)));
        }
    }

    private async Task DropAsync(string id, DateOnly date, int slot, int grow, int resource, string input)
    {
        try
        {
            if (_moving)
            {
                SayPutBack(id);
            }
            else if (TryFind(id, out var item) && IsMovable(item))
            {
                _moving = true;
                try
                {
                    var move = MoveOf(item, date, slot, grow, resource);
                    if (move is not null && IsRecurring(item))
                    {
                        move = await AskScopeAsync(item) is { } scope ? move with { Scope = scope } : null;
                    }

                    if (move is null)
                    {
                        SayPutBack(id);
                    }
                    else if (await AskToMoveAsync(move) is { Allowed: false } refused)
                    {
                        if (refused.Reason is { } reason)
                        {
                            Announcer.Polite(reason);
                        }
                        else
                        {
                            SayPutBack(id);
                        }
                    }
                    else
                    {
                        await RunMoveAsync(move, input);
                    }
                }
                finally
                {
                    _moving = false;
                }
            }
        }
        finally
        {
            if (input == "keyboard")
            {
                LetGo(id);
            }
            else
            {
                Hold(id, false);
            }
        }

        _handled++;
        StateHasChanged();
    }

    // Has OnMove save a move the app's CanMove allowed, and reads out where the event went. With a data provider, the
    // period loads again, so the event shows where the app saved it.
    private async Task RunMoveAsync(SchedulerMove<TEvent> move, string input)
    {
        await OnMove.InvokeAsync(move);
        Telemetry.Used(TelemetryName, move.Resized ? "resize" : "move", input);
        Announcer.Polite(Format(Labels.Moved ?? Localizer[TbStrings.SchedulerMoved], ItemText(move.Item),
            WhereText(move, move.Item)));
        _made = [];
        await LoadAsync(force: true);
        Place();
    }

    // "Change time…": a dialog with the event's start and end, or its first and last day when it lasts all day, and its
    // resource when the scheduler has resources, which asks the app's CanMove before it closes. For a recurring event,
    // it first asks which events to change, as Outlook does.
    private async Task ChangeTimeAsync(string id, MouseEventArgs args)
    {
        if (!TryFind(id, out var item) || !IsMovable(item))
        {
            return;
        }

        // Read before the dialogs, since the app may give other events while they're open.
        var occurrence = OccurrenceOf(item);
        RecurrenceScope? scope = null;
        if (IsRecurring(item) && ((scope = await AskScopeAsync(item)) is null || !TryFind(id, out _)))
        {
            return;
        }

        var allDay = IsAllDay(item);
        var (start, end, resource) = (ItemStart(item), ItemEnd(item), ItemResource?.Invoke(item));
        var title = Format(Labels.ChangeTimeTitle ?? Localizer[TbStrings.SchedulerChangeTimeTitle], ItemText(item));
        var result = await Dialogs.ShowAsync<SchedulerTimesDialog, SchedulerTimes>(title, dialog => dialog
            .Set(times => times.Times, new SchedulerTimes(start, end, resource)).Set(times => times.AllDay, allDay)
            .Set(times => times.Zone, Zone).Set(times => times.Culture, DateCulture)
            .Set(times => times.Step, SlotDuration).Set(times => times.Labels, Labels)
            .Set(times => times.Resources, ItemResource is null ? [] : ResourceList)
            .Set(times => times.Check, chosen => AskToMoveAsync(Moving(item, chosen.Start, chosen.End,
                chosen.ResourceKey, occurrence) with { Scope = scope })));
        if (result is { Confirmed: true, Value: { } chosen }
            && (chosen.Start != start || chosen.End != end || !Equals(chosen.ResourceKey, resource)))
        {
            var move = Moving(item, chosen.Start, chosen.End, chosen.ResourceKey, occurrence) with { Scope = scope };
            _moving = true;
            try
            {
                await RunMoveAsync(move, ControlTelemetry.InputOf(args));
            }
            finally
            {
                _moving = false;
            }

            _handled++;
            StateHasChanged();
        }
    }

    // Where an event is or would be, as read out while it moves and after: its date and times, or its dates when it
    // lasts all day, whose end is the midnight after its last day.
    private string WhenText(DateTimeOffset start, DateTimeOffset end, bool allDay)
    {
        if (allDay)
        {
            var (first, last) = (DateOnly.FromDateTime(start.DateTime), DateOnly.FromDateTime(end.DateTime).AddDays(-1));
            return last <= first ? first.ToString("D", DateCulture)
                : Range(first.ToString("D", DateCulture), last.ToString("D", DateCulture));
        }

        var (from, to) = (TimeZoneInfo.ConvertTime(start, Zone), TimeZoneInfo.ConvertTime(end, Zone));
        var sameDay = from.Date == to.Date || (to.TimeOfDay == TimeSpan.Zero && to.Date == from.Date.AddDays(1));
        return sameDay ? Join(from.ToString("D", DateCulture), Range(MomentText(start), MomentText(end)))
            : Range(Join(from.ToString("D", DateCulture), MomentText(start)),
                Join(to.ToString("D", DateCulture), MomentText(end)));
    }

    private Task PageAsync(int direction, MouseEventArgs args) => ShowDateAsync(_view == SchedulerView.Month
        ? _date.AddMonths(direction) : _date.AddDays(direction * Step), ControlTelemetry.InputOf(args));

    private Task TodayAsync(MouseEventArgs args) => ShowDateAsync(Today, ControlTelemetry.InputOf(args));

    private async Task ShowDateAsync(DateOnly date, string input)
    {
        _date = date;
        _days = DaysOf(date, _view);
        Place();
        Telemetry.Used(TelemetryName, "page", input);
        Announcer.Polite(PeriodText);
        StateHasChanged();
        await DateChanged.InvokeAsync(date);
        await LoadAsync(force: false);
        Place();
        _handled++;
        StateHasChanged();
    }

    private async Task ShowAgendaAsync(MouseEventArgs args)
    {
        _focusAgenda = true;
        await ShowViewAsync(SchedulerView.Agenda, ControlTelemetry.InputOf(args));
    }

    private async Task ShowViewAsync(SchedulerView view, string? input)
    {
        _view = view;
        _days = DaysOf(_date, view);
        Place();
        Telemetry.Used(TelemetryName, "change_view", input);
        // Focus moving into the agenda reads its name, the same dates.
        if (!_focusAgenda)
        {
            Announcer.Polite(PeriodText);
        }

        StateHasChanged();
        await ViewChanged.InvokeAsync(view);
        await LoadAsync(force: false);
        Place();
        _handled++;
        StateHasChanged();
    }

    private async Task SelectAsync(DateOnly date, int first, int last, int resource)
    {
        Telemetry.Used(TelemetryName, "select");
        await OnSlotSelect.InvokeAsync(SlotOf(date, first, last, resource));
        _handled++;
        StateHasChanged();
    }

    private SchedulerSlot SlotOf(DateOnly date, int first, int last, int resource)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        SchedulerSlot slot;
        if (first < 0 || last < 0)
        {
            slot = new(WallTime.ToInstant(midnight, Zone), WallTime.ToInstant(midnight.AddDays(1), Zone), true);
        }
        else
        {
            var (from, to) = (Math.Clamp(Math.Min(first, last), 0, Slots - 1),
                Math.Clamp(Math.Max(first, last), 0, Slots - 1));
            slot = new(WallTime.ToInstant(midnight + from * SlotDuration, Zone),
                WallTime.ToInstant(midnight + (to + 1) * SlotDuration, Zone), false);
        }

        return resource >= 0 && resource < ResourceList.Count
            ? slot with { ResourceKey = ResourceList[resource].Key } : slot;
    }

    private async Task OpenAsync(TEvent item, MouseEventArgs args)
    {
        (_moreDay, _moreCell) = (null, null);
        if (OnItemClick.HasDelegate)
        {
            Telemetry.Clicked(TelemetryName, args, "activate");
            await OnItemClick.InvokeAsync(item);
        }

        _handled++;
    }

    // The title the toolbar shows: the day's date, the month or months of the week, or the month.
    private string Title
    {
        get
        {
            var (first, last) = (_days[0], _days[^1]);
            var format = DateCulture.DateTimeFormat;
            if (_days.Count == 1)
            {
                return first.ToString("D", DateCulture);
            }

            if (_view == SchedulerView.Month)
            {
                return MonthText;
            }

            return first.Month == last.Month ? first.ToString(format.YearMonthPattern, DateCulture)
                : first.Year == last.Year
                    ? $"{format.GetMonthName(first.Month)} – {last.ToString(format.YearMonthPattern, DateCulture)}"
                    : $"{first.ToString(format.YearMonthPattern, DateCulture)} – "
                        + last.ToString(format.YearMonthPattern, DateCulture);
        }
    }

    // The period in full, which names the grid and is read out when the period changes.
    private string PeriodText => _view == SchedulerView.Month ? MonthText
        : _days.Count == 1 ? _days[0].ToString("D", DateCulture)
        : Range(_days[0].ToString("D", DateCulture), _days[^1].ToString("D", DateCulture));

    private string MonthText => _date.ToString(DateCulture.DateTimeFormat.YearMonthPattern, DateCulture);

    private string ViewName(SchedulerView view) => view switch
    {
        SchedulerView.Day => Labels.Day ?? Localizer[TbStrings.SchedulerDay],
        SchedulerView.Week => Labels.Week ?? Localizer[TbStrings.SchedulerWeek],
        SchedulerView.WorkWeek => Labels.WorkWeek ?? Localizer[TbStrings.SchedulerWorkWeek],
        SchedulerView.Month => Labels.Month ?? Localizer[TbStrings.SchedulerMonth],
        SchedulerView.Timeline => Labels.Timeline ?? Localizer[TbStrings.SchedulerTimeline],
        _ => Labels.Agenda ?? Localizer[TbStrings.SchedulerAgenda],
    };

    // How the root's and the view buttons' data-view name a view, such as work-week.
    private static string ViewMark(SchedulerView view) => view switch
    {
        SchedulerView.Day => "day",
        SchedulerView.Week => "week",
        SchedulerView.WorkWeek => "work-week",
        SchedulerView.Month => "month",
        SchedulerView.Timeline => "timeline",
        _ => "agenda",
    };

    // A timeline pages by its days, named as a day or a week when it shows one.
    private string PreviousLabel => (_view, Step) switch
    {
        (SchedulerView.Month, _) => Labels.PreviousMonth ?? Localizer[TbStrings.SchedulerPreviousMonth],
        (_, 1) => Labels.PreviousDay ?? Localizer[TbStrings.SchedulerPreviousDay],
        (_, 7) => Labels.PreviousWeek ?? Localizer[TbStrings.SchedulerPreviousWeek],
        _ => Labels.PreviousPeriod ?? Localizer[TbStrings.SchedulerPreviousPeriod],
    };

    private string NextLabel => (_view, Step) switch
    {
        (SchedulerView.Month, _) => Labels.NextMonth ?? Localizer[TbStrings.SchedulerNextMonth],
        (_, 1) => Labels.NextDay ?? Localizer[TbStrings.SchedulerNextDay],
        (_, 7) => Labels.NextWeek ?? Localizer[TbStrings.SchedulerNextWeek],
        _ => Labels.NextPeriod ?? Localizer[TbStrings.SchedulerNextPeriod],
    };

    private string TodayLabel => Labels.Today ?? Localizer[TbStrings.SchedulerToday];

    private string ViewsLabel => Labels.Views ?? Localizer[TbStrings.SchedulerViews];

    private string AllDayLabel => Labels.AllDay ?? Localizer[TbStrings.SchedulerAllDay];

    private string NoEventsLabel => Labels.NoEvents ?? Localizer[TbStrings.SchedulerNoEvents];

    private string ShowAgendaLabel => Labels.ShowAgenda ?? Localizer[TbStrings.SchedulerShowAgenda];

    // A narrow scheduler offers the agenda in place of a grid of days too tight to read.
    private bool OffersAgenda => _view is SchedulerView.Week or SchedulerView.WorkWeek or SchedulerView.Month
        && Views.Contains(SchedulerView.Agenda);

    private string Join(string first, string second) =>
        Format(Labels.Join ?? Localizer[TbStrings.SchedulerJoin], first, second);

    private string Range(string start, string end) =>
        Format(Labels.Range ?? Localizer[TbStrings.SchedulerRange], start, end);

    private static string Format(string format, params object?[] parts) =>
        string.Format(CultureInfo.CurrentCulture, format, parts);

    private string TimeText(DateTime wall) => wall.ToString("t", DateCulture);

    // A time, with the zone's name in an hour the clocks repeat, where the time alone could be either.
    private string MomentText(DateTimeOffset instant)
    {
        var wall = TimeZoneInfo.ConvertTime(instant, Zone);
        var text = TimeText(wall.DateTime);
        return Zone.IsAmbiguousTime(wall)
            ? $"{text} {ShownTime.ZoneName(wall, Zone, Services, Labels.Zone ?? Localizer[TbStrings.SchedulerZone])}"
            : text;
    }

    private (string Start, string End) Times(TEvent item)
    {
        var (start, end) = (ItemStart(item), ItemEnd(item));
        var (from, to) = (TimeZoneInfo.ConvertTime(start, Zone), TimeZoneInfo.ConvertTime(end, Zone));
        return from.Date == to.Date ? (MomentText(start), MomentText(end))
            : (Join(from.ToString("M", DateCulture), MomentText(start)),
                Join(to.ToString("M", DateCulture), MomentText(end)));
    }

    // The event's times, shown under its text, or in a template as hidden text, so its name holds them either way.
    private string EventTimeText(TEvent item)
    {
        var (start, end) = Times(item);
        return Range(start, end);
    }

    // A plain event is named by its text and times, which both show; a templated one by what it shows and the hidden
    // times after it, so its name always holds the text it shows.
    private string? EventLabel(TEvent item, bool allDay) => ItemTemplate is null ? EventName(item, allDay) : null;

    private string WeekdayText(DateOnly date) => DateCulture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek);

    private string SlotClass(int day, int slot) => ClassNames.Join("tb-scheduler__slot",
        IsOffHours(slot) ? "tb-scheduler__slot--off" : null,
        IsSkipped(day, slot) ? "tb-scheduler__slot--skipped" : null);

    private string EventName(TEvent item, bool allDay) => WithRepeats(item, allDay
        ? Format(Labels.AllDayItem ?? Localizer[TbStrings.SchedulerAllDayItem], ItemText(item))
        : Join(ItemText(item), EventTimeText(item)));

    private DateTime SlotStart(int day, int slot) => _days[day].ToDateTime(TimeOnly.MinValue) + slot * SlotDuration;

    private bool IsSkipped(int day, int slot) => Zone.IsInvalidTime(SlotStart(day, slot));

    // A slot's name in a column of the day, week or work week, after its resource's name in a resource's column.
    private string SlotName(int column, int slot)
    {
        var day = DayOf(column);
        var date = _days[day].ToString("D", DateCulture);
        string name;
        if (slot < 0)
        {
            name = Join(date, AllDayLabel);
        }
        else
        {
            var start = SlotStart(day, slot);
            name = Join(date, Range(TimeText(start), TimeText(start + SlotDuration)));
            if (IsSkipped(day, slot))
            {
                name = Join(name, Labels.NoSuchTime ?? Localizer[TbStrings.SchedulerNoSuchTime]);
            }
        }

        if (HasResourceColumns)
        {
            name = Join(ResourceList[ResourceAt(column)].Name, name);
        }

        return WithCount(name, _starts.GetValueOrDefault((column, slot)));
    }

    // A month's day is named by its date, with the day unpadded as it shows, and how many events it has.
    private string MonthDayName(int day) =>
        WithCount(CalendarDates.DayName(_days[day], DateCulture), _month.Days[day].Count);

    private string WithCount(string name, int count) => count == 0 ? name
        : Join(name, Format((count == 1 ? Labels.EventsOne : Labels.Events)
            ?? Localizer.Plural(TbStrings.SchedulerEvents, count), count));

    private string MoreText(int count) => Format(Labels.More ?? Localizer[TbStrings.SchedulerMore], count);

    private string MoreCountText(int count) =>
        Format(Labels.MoreCount ?? Localizer[TbStrings.SchedulerMoreCount], count);

    // The cell that takes the tab stop before focus has been in the grid: the working day's first slot, or in the month
    // view the day itself, on the date shown, in its first resource's column when the days have resource columns.
    private bool IsHome(int column, int slot) =>
        slot == (_view == SchedulerView.Month ? -1 : NearestShown(WorkFirst))
        && column == Math.Max(0, IndexOf(_date)) * ColumnsPerDay;

    private int IndexOf(DateOnly date)
    {
        for (var day = 0; day < _days.Count; day++)
        {
            if (_days[day] == date)
            {
                return day;
            }
        }

        return -1;
    }

    private bool IsOffHours(int slot) => slot < WorkFirst || slot > WorkLast;

    private static string Css(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private string? EventStyle(TimedEvent<TEvent> piece) =>
        $"--_tb-offset: {Css(piece.Offset)}; --_tb-span: {Css(piece.Span)}; "
        + $"--_tb-left: {Css(100.0 * piece.Lane / piece.Lanes)}; --_tb-width: {Css(100.0 * piece.Width / piece.Lanes)}";

    // A bar across days, in the all-day row or a week of the month.
    private static string BarStyle(int days, int lane) =>
        $"--_tb-days: {days.ToString(CultureInfo.InvariantCulture)}; "
        + $"--_tb-lane: {lane.ToString(CultureInfo.InvariantCulture)}";

    private string GridStyle => IsTimeline ? TimelineStyle
        : $"--_tb-scheduler-days: {(_days.Count * ColumnsPerDay).ToString(CultureInfo.InvariantCulture)}; "
        + $"--_tb-scheduler-lanes: {Math.Max(1, _placement.AllDayLanes).ToString(CultureInfo.InvariantCulture)}; "
        + $"--_tb-scheduler-rows: {MonthEventRows.ToString(CultureInfo.InvariantCulture)}";

    // A month event that begins and ends on one day writes its start after its text, so its name reads text then
    // time, as voice control needs; CSS shows the start first.
    private string? MonthTimeText(TEvent item)
    {
        if (ItemAllDay?.Invoke(item) == true)
        {
            return null;
        }

        var (start, end) = (ItemStart(item), ItemEnd(item));
        return TimeZoneInfo.ConvertTime(start, Zone).Date == TimeZoneInfo.ConvertTime(end, Zone).Date
            ? MomentText(start) : null;
    }

    private string? ListedEventLabel(TEvent item) => EventLabel(item, ItemAllDay?.Invoke(item) == true);

    // An agenda event shows its times, or that it lasts all day.
    private string AgendaTimeText(TEvent item) => ItemAllDay?.Invoke(item) == true ? AllDayLabel : EventTimeText(item);

    private bool IsPrinted(int slot) => slot >= _printed.First && slot <= _printed.Last;

    private void MoreChanged(int day, bool open)
    {
        if (open)
        {
            _moreDay = day;
        }
        else if (_moreDay == day)
        {
            _moreDay = null;
        }
    }

    // The zone's name for the corner of the grid, such as EST or UTC−5.
    // The zone as it is on the first day shown, which may differ from today across a clock change.
    private string ZoneText => ShownTime.ZoneName(TimeZoneInfo.ConvertTime(
        WallTime.ToInstant(_days[0].ToDateTime(new TimeOnly(12, 0)), Zone), Zone), Zone, Services,
        Labels.Zone ?? Localizer[TbStrings.SchedulerZone]);

    // Where the "now" line sits: today's column, the slot that holds now, and how far into it.
    private (int Day, int Slot, double Offset)? NowAt
    {
        get
        {
            var now = Now;
            var day = IndexOf(DateOnly.FromDateTime(now));
            if (day < 0)
            {
                return null;
            }

            var into = now.TimeOfDay;
            var slot = (int)(into.Ticks / SlotDuration.Ticks);
            return (day, slot, (into - slot * SlotDuration) / SlotDuration);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _loading?.Cancel();
        _keepsPrerendered?.Dispose();
        _ticker?.Dispose();
        if (_script is not null)
        {
            await _script.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
