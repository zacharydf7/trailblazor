namespace Trailblazor;

// Turns a wall time in a zone into an instant by the RFC 5545 rules, which calendars share: a time skipped by a
// spring-forward gap is read with the offset from before the gap, so it lands after the gap, and a time repeated by a
// fall-back fold is its first occurrence.
internal static class WallTime
{
    public static DateTimeOffset ToInstant(DateTime wall, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        if (zone.IsAmbiguousTime(local))
        {
            // The first occurrence is the earlier instant, so the larger offset.
            return new(local, zone.GetAmbiguousTimeOffsets(local).Max());
        }

        if (!zone.IsInvalidTime(local))
        {
            return new(local, zone.GetUtcOffset(local));
        }

        // Steps back in quarter hours until the time is valid, so it reaches the offset from before the gap.
        var before = local;
        while (zone.IsInvalidTime(before))
        {
            before = before.AddMinutes(-15);
        }

        return TimeZoneInfo.ConvertTime(new DateTimeOffset(local, zone.GetUtcOffset(before)), zone);
    }
}
