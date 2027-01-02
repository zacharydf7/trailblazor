using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

public partial class TbScheduler<TEvent>
{
    // How many rows and columns the timeline draws beyond each side of the view, so a short scroll or a key lands on
    // drawn ones.
    private const int RowOverscan = 3;
    private const int ColumnOverscan = 6;

    private TimeAxis _axis = new(DateOnly.MinValue, 1, TimeZoneInfo.Utc, TimeSpan.FromHours(1));
    // The timeline's axis when it was last placed, null while another view shows, and the hours the app set then.
    private TimeAxis? _timelineAxis;
    private (int First, int Last) _hoursSet;
    // Whether the timeline should show other hours once the event held is let go.
    private bool _hoursWait;
    private TimelinePlacement<TEvent> _timeline =
        new(Array.Empty<TimelineEvent<TEvent>>().ToLookup(bar => bar.Row), new Dictionary<(int, int), int>());
    private Dictionary<(int Row, int Slot), int> _timelineStarts = [];
    private IReadOnlyList<AxisCell> _timelineDays = [];
    // The timeline's rows and columns drawn: those the script last reported in view, and more either side.
    private AxisWindow _rows = AxisWindow.Empty;
    private AxisWindow _columns = AxisWindow.Empty;
    // Whether the script has reported the timeline's view since it was shown, so the rows and slots in view are drawn.
    private bool _windowShown;
    // The row and slot whose "+N more" list is open, so opening an event from it closes it.
    private (int Row, int Slot)? _moreCell;
    // The event picked up or dragged in the timeline, its row, the cell it was drawn in and where it started. The row
    // and cell stay drawn while it moves, so its button keeps focus and the pointer however far the view scrolls.
    private (string Id, int Row, int Column, double From, bool LetGo)? _held;

    /// <summary>How many days the timeline view shows, from the date, and how far Previous and Next move. It must be
    /// at least 1. Defaults to 7.</summary>
    [Parameter]
    public int TimelineDays { get; set; } = 7;

    /// <summary>How many rows of events each resource shows in the timeline view, where events that overlap stack.
    /// Where a resource has more at once, a "+N more" button under them lists all of that slot's events. It must be at
    /// least 1. Defaults to 2.</summary>
    [Parameter]
    public int TimelineEventRows { get; set; } = 2;

    private bool IsTimeline => _view == SchedulerView.Timeline;

    // The timeline is ready once the rows and slots in view are drawn, not just once the script attaches.
    private bool IsReady => _script is not null && (!IsTimeline || _windowShown || ResourceList.Count == 0);

    private void PlaceTimeline(TimeAxis period)
    {
        var hours = SchedulerTimelineLayout.Hours(Shown, period, (DayFirst, DayLast), ResourceOf, ItemStart, ItemEnd,
            ItemAllDay);
        _hoursWait = false;
        if (_timelineAxis is { } last && last.Slot == period.Slot && _hoursSet == (DayFirst, DayLast))
        {
            // A data provider's events load as their rows come into view, so the period keeps the hours it has shown.
            if (DataProvider is not null && last.First == period.First && last.Days == period.Days)
            {
                hours = (Math.Min(hours.First, last.FirstSlot), Math.Max(hours.Last, last.LastSlot));
            }

            // The script counts the slots of an event being moved, so they stay until it's let go.
            if (_held is not null && hours != (last.FirstSlot, last.LastSlot))
            {
                (hours, _hoursWait) = ((last.FirstSlot, last.LastSlot), true);
            }
        }

        _axis = new TimeAxis(period.First, period.Days, Zone, SlotDuration, hours);
        FollowHours(_timelineAxis);
        (_timelineAxis, _hoursSet, _shownSlots) = (_axis, (DayFirst, DayLast), hours);
        _timelineDays = _axis.DayCells();
        if (_rows.Count == 0 || _rows.Last >= ResourceList.Count)
        {
            _rows = AxisWindow.Empty.Follow(0, RowOverscan, ResourceList.Count, RowOverscan);
        }

        _columns = _columns.Count == 0 || _columns.Last >= _axis.Slots
            ? AxisWindow.Empty.Follow(HomeColumn, HomeColumn + ColumnOverscan, _axis.Slots, ColumnOverscan) : _columns;
        _timeline = SchedulerTimelineLayout.Place(Shown, _axis, TimelineEventRows, ResourceOf, ItemStart, ItemEnd,
            ItemAllDay);
        _timelineStarts = _timeline.Rows.SelectMany(row => row).Where(bar => !bar.Continues)
            .GroupBy(bar => (bar.Row, (int)Math.Floor(bar.From)))
            .ToDictionary(group => group.Key, group => group.Count());
        if (_held is { } held && !_timeline.Rows[held.Row].Any(bar => IdOf(bar.Item) == held.Id))
        {
            Release();
        }
    }

    // When the hours change, the columns drawn and the open list keep their days and times.
    private void FollowHours(TimeAxis? old)
    {
        if (old is null || old.Slot != _axis.Slot)
        {
            return;
        }

        _columns = new(_axis.SlotLike(old, _columns.First), _axis.SlotLike(old, _columns.Last));
        if (_moreCell is { } more)
        {
            _moreCell = (more.Row, _axis.SlotLike(old, more.Slot));
        }
    }

    // Lets go of the held event, and shows the hours that waited for it.
    private void Release()
    {
        _held = null;
        if (_hoursWait)
        {
            Place();
            StateHasChanged();
        }
    }

    // The script reports the rows and columns in view once they leave those drawn. With a data provider, new rows load
    // their events after they're drawn, and the grid is busy until they have.
    private async Task WindowAsync(int firstRow, int lastRow, int firstColumn, int lastColumn)
    {
        if (!IsTimeline)
        {
            return;
        }

        var first = !_windowShown;
        _windowShown = true;
        var reached = _held is { LetGo: true } held && held.Row >= firstRow && held.Row <= lastRow
            && held.Column >= firstColumn && held.Column <= lastColumn;
        // Letting go can show other hours than those the columns reported count.
        var seen = _axis;
        if (reached)
        {
            Release();
        }

        var rows = _rows.Follow(firstRow, lastRow, ResourceList.Count, RowOverscan);
        var columns = _columns.Follow(_axis.SlotLike(seen, firstColumn), _axis.SlotLike(seen, lastColumn), _axis.Slots,
            ColumnOverscan);
        if (rows == _rows && columns == _columns)
        {
            if (first || reached)
            {
                StateHasChanged();
            }

            return;
        }

        var newRows = rows != _rows;
        (_rows, _columns) = (rows, columns);
        if (newRows && DataProvider is not null && Request != _requested)
        {
            // This renders the new rows as busy before it asks for their events.
            await LoadAsync(force: false);
            Place();
        }

        StateHasChanged();
    }

    // The events with this text, row by row from the top and by start within a row. Each has the column it starts in,
    // or the first column when it starts before the timeline. With a data provider, only the rows drawn have their
    // events.
    private EventPlace[] FindEvents(string text) => IsTimeline ? [.. _timeline.Rows.OrderBy(row => row.Key)
        .SelectMany(row => row.OrderBy(bar => bar.From)).Where(bar => ItemText(bar.Item) == text)
        .Select(bar => new EventPlace(bar.Row, (int)Math.Floor(bar.From), When(bar.Item)))] : [];

    // The bars drawn in a row, each in the cell where it starts, or in the first drawn cell when it starts before them,
    // leaving out those past the rows of events a resource shows. A held event stays in the cell it was drawn in.
    private ILookup<int, TimelineEvent<TEvent>> TimelineBars(int row)
    {
        var held = _held?.Row == row ? _held : null;
        bool IsHeld(TimelineEvent<TEvent> bar) => held is { } hold && IdOf(bar.Item) == hold.Id;
        return _timeline.Rows[row]
            .Where(bar => bar.Lane < TimelineEventRows
                && (bar.To > _columns.First && bar.From < _columns.Last + 1 || IsHeld(bar)))
            .ToLookup(bar => IsHeld(bar) ? held!.Value.Column : Math.Max((int)Math.Floor(bar.From), _columns.First));
    }

    // The rows or columns to draw: the window's, and the held event's when it's outside the window, in order.
    private static IEnumerable<int> WithHeld(AxisWindow window, int? held)
    {
        if (held < window.First)
        {
            yield return held.Value;
        }

        for (var index = window.First; index <= window.Last; index++)
        {
            yield return index;
        }

        if (held > window.Last)
        {
            yield return held.Value;
        }
    }

    private IEnumerable<int> DrawnRows => WithHeld(_rows, _held?.Row).Where(row => row < ResourceList.Count);

    private IEnumerable<int> DrawnColumns => WithHeld(_columns, _held?.Column).Where(column => column < _axis.Slots);

    // Holds an event picked up or dragged in the timeline, in the cell it's drawn in, or lets it go.
    private void Hold(string id, bool held)
    {
        if (!held)
        {
            if (_held?.Id == id)
            {
                Release();
            }

            return;
        }

        _held = null;
        if (IsTimeline && TryFind(id, out var item) && ResourceOf(item) is var row and >= 0
            && _timeline.Rows[row].FirstOrDefault(bar => bar.Lane < TimelineEventRows && IdOf(bar.Item) == id) is
                { } shown)
        {
            _held = (id, row, Math.Max((int)Math.Floor(shown.From), _columns.First), shown.From, false);
        }
    }

    // Marks the held event's button, so the script can focus it again if letting go draws it in another cell.
    private bool IsHeldEvent(TEvent item) => _held is { } held && held.Id == IdOf(item);

    // Lets go of an event held by the keys. One that hasn't moved, in its cell outside those drawn, stays drawn, so its
    // button keeps focus, until the script reports a view that reaches it, not an older report sent before it scrolled.
    private void LetGo(string id)
    {
        if (_held is { } held && held.Id == id
            && (held.Row < _rows.First || held.Row > _rows.Last || held.Column < _columns.First
                || held.Column > _columns.Last)
            && _timeline.Rows[held.Row].Any(bar => IdOf(bar.Item) == id && bar.From == held.From))
        {
            _held = held with { LetGo = true };
            return;
        }

        Hold(id, false);
    }

    // A row's events over a slot, by start, for the slot's "+N more" list.
    private IEnumerable<TimelineEvent<TEvent>> TimelineListed(int row, int slot) =>
        _timeline.Rows[row].Where(bar => bar.From < slot + 1 && bar.To > slot).OrderBy(bar => bar.From);

    private int TimelineHidden(int row, int slot) => _timeline.Hidden.GetValueOrDefault((row, slot));

    // What every cell of a drawn column shares, worked out once a render rather than for each of its rows: its column,
    // its aria-colindex, its date, its slot of the day, its date and times as each cell says them, its class and style.
    private List<TimelineColumn> TimelineColumns()
    {
        var columns = new List<TimelineColumn>(_columns.Count + 1);
        foreach (var slot in DrawnColumns)
        {
            var (date, start, skipped) = (_axis.DateOf(slot), _axis.WallAt(slot), _axis.IsSkipped(slot));
            var text = Join(date.ToString("D", DateCulture), Range(TimeText(start), TimeText(start + SlotDuration)));
            columns.Add(new(slot, KeyOf(slot), (slot + 2).ToString(CultureInfo.InvariantCulture),
                CalendarDates.Iso(date), _axis.SlotInDay(slot).ToString(CultureInfo.InvariantCulture),
                skipped ? Join(text, Labels.NoSuchTime ?? Localizer[TbStrings.SchedulerNoSuchTime]) : text,
                skipped ? "tb-scheduler__slot tb-scheduler__slot--skipped" : "tb-scheduler__slot",
                ColumnStyle(slot)));
        }

        return columns;
    }

    // A column's key: its place counted over all 24 hours of each day, so a cell stays the same element when the hours
    // shown change.
    private int KeyOf(int slot) => slot / _axis.SlotsPerDay * Slots + _axis.SlotInDay(slot);

    // A slot's time as its header shows it, with a plain space before AM or PM, where the header breaks the line.
    private string SlotHeadText(int slot) => TimeText(_axis.WallAt(slot)).Replace('\u202F', ' ');

    // A cell's name: its resource, then its column's date and times, then how many events start in it.
    private string TimelineCellName(CompositeFormat join, string resource, string columnText, int row, int slot) =>
        WithCount(string.Format(CultureInfo.CurrentCulture, join, resource, columnText),
            _timelineStarts.GetValueOrDefault((row, slot)));

    // The timeline's tab stop before focus has been in the grid: the first resource at the start of the working day.
    private bool IsTimelineHome(int row, int slot) => row == 0 && slot == HomeColumn;

    private int HomeColumn => NearestShown(WorkFirst) - _shownSlots.First;

    private string? TimelineEventStyle(TimelineEvent<TEvent> bar, int cell) =>
        $"--_tb-offset: {Css(bar.From - cell)}; --_tb-span: {Css(bar.To - bar.From)}; "
        + $"--_tb-lane: {bar.Lane.ToString(CultureInfo.InvariantCulture)}";

    private static string CssVar(string property, int value) =>
        $"{property}: {value.ToString(CultureInfo.InvariantCulture)}";

    private string TimelineStyle
    {
        get
        {
            var (from, to) = _axis.WorkingSlots(WorkDayStart, WorkDayEnd);
            return $"{CssVar("--_tb-timeline-rows", ResourceList.Count)}; "
                + $"{CssVar("--_tb-timeline-slots", _axis.Slots)}; "
                + $"{CssVar("--_tb-day-slots", _axis.SlotsPerDay)}; "
                + $"{CssVar("--_tb-scheduler-rows", TimelineEventRows)}; "
                + $"--_tb-work-from: {Css(from)}; --_tb-work-to: {Css(to)}";
        }
    }

    // Where the "now" line crosses the timeline, in slots from its start, while the timeline shows this hour.
    private double? TimelineNow => _axis.Shows(Now) ? _axis.SlotOf(Now) : null;

    private static string ColumnStyle(int slot) => CssVar("--_tb-column", slot);

    private static string RowStyle(int row) => CssVar("--_tb-row", row);

    private static string DaySpanStyle(AxisCell day) =>
        $"{CssVar("--_tb-column", day.First)}; {CssVar("--_tb-span", day.Count)}";

    private void MoreCellChanged((int Row, int Slot) cell, bool open)
    {
        if (open)
        {
            _moreCell = cell;
        }
        else if (_moreCell == cell)
        {
            _moreCell = null;
        }
    }

    private readonly record struct TimelineColumn(int Column, int Key, string Index, string Date, string Slot,
        string Text, string Class, string Style);

    private string Window(AxisWindow window) => $"{window.First.ToString(CultureInfo.InvariantCulture)},"
        + window.Last.ToString(CultureInfo.InvariantCulture);
}
