namespace Trailblazor;

// A time axis over days in a zone, cut into slots of one length, that runs across or down a page. Each day shows the
// same slots, all 24 hours of them or those from FirstSlot to LastSlot, and its last is followed by the next day's
// first. It places an instant by its wall time in the zone, so a day the clocks change keeps its skipped or repeated
// hour where a clock shows it. It also cuts the axis into days for its headers and says which slots are working time.
// It knows nothing of what is drawn along it, so a Gantt chart could share it too.
internal sealed class TimeAxis
{
    public TimeAxis(DateOnly first, int days, TimeZoneInfo zone, TimeSpan slot, (int First, int Last)? shown = null)
    {
        if (slot <= TimeSpan.Zero || TimeSpan.TicksPerDay % slot.Ticks != 0)
        {
            throw new ArgumentException("A slot must divide a day.", nameof(slot));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        (First, Days, Zone, Slot) = (first, days, zone, slot);
        (FirstSlot, LastSlot) = shown ?? (0, (int)(TimeSpan.TicksPerDay / slot.Ticks) - 1);
    }

    public DateOnly First { get; }

    public int Days { get; }

    public TimeZoneInfo Zone { get; }

    public TimeSpan Slot { get; }

    // The first and last slot of each day that the axis shows, counted from midnight.
    public int FirstSlot { get; }

    public int LastSlot { get; }

    public int SlotsPerDay => LastSlot - FirstSlot + 1;

    public int Slots => Days * SlotsPerDay;

    private DateTime Start => First.ToDateTime(TimeOnly.MinValue);

    public DateTime WallOf(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone).DateTime;

    // Where a wall time falls, in slots from the axis's start: a time the axis leaves out falls at the nearest edge of
    // its day. It can fall outside the axis, before 0 or after Slots.
    public double SlotOf(DateTime wall) => (wall.Date - Start).Days * SlotsPerDay
        + Math.Clamp(wall.TimeOfDay / Slot - FirstSlot, 0, SlotsPerDay);

    // Whether a wall time comes before the axis's first midnight, or after its last one.
    public bool IsBefore(DateTime wall) => wall < Start;

    public bool IsAfter(DateTime wall) => wall - Start > TimeSpan.FromDays(Days);

    // Whether any of a span, which can be a moment, falls on the axis's days.
    public bool Overlaps(DateTime from, DateTime to) =>
        from - Start < TimeSpan.FromDays(Days) && (from >= Start || to > Start);

    public bool Shows(DateTime wall) => Overlaps(wall, wall) && SlotAt(wall) >= FirstSlot && SlotAt(wall) <= LastSlot;

    // The slot of its day that holds a wall time, counted from midnight.
    public int SlotAt(DateTime wall) => (int)(wall.TimeOfDay.Ticks / Slot.Ticks);

    public DateTime WallAt(int slot) => DateOf(slot).ToDateTime(TimeOnly.MinValue) + SlotInDay(slot) * Slot;

    public DateOnly DateOf(int slot) => First.AddDays((int)Math.Floor((double)slot / SlotsPerDay));

    // A slot's place in its whole day, counted from midnight.
    public int SlotInDay(int slot) => FirstSlot + (slot % SlotsPerDay + SlotsPerDay) % SlotsPerDay;

    // This axis's slot for the same day, counted from the first, and time as another axis's slot, or the nearest shown.
    public int SlotLike(TimeAxis other, int slot) => (other.DateOf(slot).DayNumber - other.First.DayNumber) * SlotsPerDay
        + Math.Clamp(other.SlotInDay(slot), FirstSlot, LastSlot) - FirstSlot;

    // Whether a slot starts at a wall time the clocks skip, so it starts after the gap instead.
    public bool IsSkipped(int slot) => Zone.IsInvalidTime(WallAt(slot));

    public bool IsOnHour(int slot) => (SlotInDay(slot) * Slot).Ticks % TimeSpan.TicksPerHour == 0;

    // The header row of days: each with the wall time its first slot starts at, that slot and how many slots it covers.
    public IReadOnlyList<AxisCell> DayCells() =>
        [.. Enumerable.Range(0, Days).Select(day => new AxisCell(WallAt(day * SlotsPerDay), day * SlotsPerDay,
            SlotsPerDay))];

    // The slots shown of each day that are working time, from the slot that holds start to the one before the slot that
    // holds end, as fractions when start or end falls inside a slot.
    public (double From, double To) WorkingSlots(TimeOnly start, TimeOnly end) =>
        (SlotOf(Start + start.ToTimeSpan()), SlotOf(Start + end.ToTimeSpan()));
}

// A header cell along a time axis: the wall time its first slot starts at, that slot and how many slots it covers.
internal readonly record struct AxisCell(DateTime Start, int First, int Count);
