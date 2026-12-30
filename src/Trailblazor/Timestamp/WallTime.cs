namespace Trailblazor;

// Turns a wall time in a zone into an instant by the RFC 5545 rules, which calendars share: a time skipped by a
// spring-forward gap is read with the offset from before the gap, so it lands after the gap, and a time repeated by a
// fall-back fold is its first occurrence.
internal static class WallTime
{
    public static DateTimeOffset ToInstant(DateTime wall, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        // IsInvalidTime and IsAmbiguousTime miss base-offset changes on Linux, so try the offsets a day either side.
        var before = zone.GetUtcOffset(DayAway(local, -1));
        var after = zone.GetUtcOffset(DayAway(local, 1));
        var fits = new[] { before, after }
            .Where(offset => zone.GetUtcOffset(new DateTimeOffset(local, offset)) == offset).ToList();
        if (fits.Count > 0)
        {
            // A repeated time fits both, and its first occurrence is the earlier instant, so the larger offset.
            return new(local, fits.Max());
        }

        // A skipped time fits neither. Read with the offset from before the gap, it lands after the gap.
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(local, before), zone);
    }

    // Whether a DateTimeOffset can hold the wall time: on the first and last days, some fall outside its range in UTC.
    public static bool IsInRange(DateTime wall, TimeZoneInfo zone)
    {
        var utc = wall.Ticks - zone.GetUtcOffset(DateTime.SpecifyKind(wall, DateTimeKind.Unspecified)).Ticks;
        return utc >= DateTime.MinValue.Ticks && utc <= DateTime.MaxValue.Ticks;
    }

    // Held inside DateTime's range, so the first and last days still work.
    private static DateTime DayAway(DateTime local, int days) =>
        new(Math.Clamp(local.Ticks + days * TimeSpan.TicksPerDay, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks),
            DateTimeKind.Utc);
}
