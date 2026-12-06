namespace Trailblazor;

// A time axis over whole days in a zone, cut into slots of one length, that runs across or down a page. It places an
// instant by its wall time in the zone, so every day is 24 hours of slots and a day the clocks change keeps its skipped
// or repeated hour where a clock shows it. It also cuts the axis into days for its headers and says which slots are
// working time. It knows nothing of what is drawn along it, so a Gantt chart could share it too.
internal sealed class TimeAxis
{
    public TimeAxis(DateOnly first, int days, TimeZoneInfo zone, TimeSpan slot)
    {
        if (slot <= TimeSpan.Zero || TimeSpan.TicksPerDay % slot.Ticks != 0)
        {
            throw new ArgumentException("A slot must divide a day.", nameof(slot));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        (First, Days, Zone, Slot) = (first, days, zone, slot);
    }

    public DateOnly First { get; }

    public int Days { get; }

    public TimeZoneInfo Zone { get; }

    public TimeSpan Slot { get; }

    public int SlotsPerDay => (int)(TimeSpan.TicksPerDay / Slot.Ticks);

    public int Slots => Days * SlotsPerDay;

    private DateTime Start => First.ToDateTime(TimeOnly.MinValue);

    // Where an instant falls, in slots from the axis's start, by its wall time in the zone. It can fall outside the
    // axis, before 0 or after Slots.
    public double SlotOf(DateTimeOffset instant) => SlotOf(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    public double SlotOf(DateTime wall) => (wall - Start) / Slot;

    public DateTime WallAt(int slot) => Start + slot * Slot;

    public DateOnly DateOf(int slot) => DateOnly.FromDateTime(WallAt(slot));

    public int SlotInDay(int slot) => (slot % SlotsPerDay + SlotsPerDay) % SlotsPerDay;

    // Whether a slot starts at a wall time the clocks skip, so it starts after the gap instead.
    public bool IsSkipped(int slot) => Zone.IsInvalidTime(WallAt(slot));

    public bool IsOnHour(int slot) => (SlotInDay(slot) * Slot).Ticks % TimeSpan.TicksPerHour == 0;

    // The header row of days: each with the wall time its first slot starts at, that slot and how many slots it covers.
    public IReadOnlyList<AxisCell> DayCells() =>
        [.. Enumerable.Range(0, Days).Select(day => new AxisCell(WallAt(day * SlotsPerDay), day * SlotsPerDay,
            SlotsPerDay))];

    // The slots of each day that are working time, from the slot that holds start to the one before the slot that holds
    // end, as fractions when start or end falls inside a slot.
    public (double From, double To) WorkingSlots(TimeOnly start, TimeOnly end) =>
        (start.ToTimeSpan() / Slot, end.ToTimeSpan() / Slot);
}

// A header cell along a time axis: the wall time its first slot starts at, that slot and how many slots it covers.
internal readonly record struct AxisCell(DateTime Start, int First, int Count);
