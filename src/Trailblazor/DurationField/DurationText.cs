using System.Globalization;
using System.Text.RegularExpressions;

namespace Trailblazor;

// Writes, says and reads a duration field's durations: the app's unit words with the culture's numbers, or h:mm.
internal sealed partial class DurationText(ITbLocalizer localizer, CultureInfo culture, bool days, bool seconds)
{
    private static readonly Unit Day = new(TimeSpan.TicksPerDay, TbStrings.DurationFieldDaysShort,
        TbStrings.DurationFieldDays, TbStrings.DurationFieldDayWords);

    private static readonly Unit Hour = new(TimeSpan.TicksPerHour, TbStrings.DurationFieldHoursShort,
        TbStrings.DurationFieldHours, TbStrings.DurationFieldHourWords);

    private static readonly Unit Minute = new(TimeSpan.TicksPerMinute, TbStrings.DurationFieldMinutesShort,
        TbStrings.DurationFieldMinutes, TbStrings.DurationFieldMinuteWords);

    private static readonly Unit Second = new(TimeSpan.TicksPerSecond, TbStrings.DurationFieldSecondsShort,
        TbStrings.DurationFieldSeconds, TbStrings.DurationFieldSecondWords);

    // The smallest unit the field writes, which every duration it shows or reads rounds to.
    public TimeSpan Smallest => TimeSpan.FromTicks(seconds ? Second.Ticks : Minute.Ticks);

    // Blazor binds a static form's post through TimeSpan's own reading, which takes no hours past 23.
    public string InvariantPattern => @"-?(\d+\.)?([01]?\d|2[0-3]):[0-5]\d" + (seconds ? @":[0-5]\d" : "");

    public string Write(TimeSpan duration) =>
        Join(duration, (unit, count) => string.Format(culture, localizer[unit.Short], count));

    public string Say(TimeSpan duration) => Join(duration, (unit, count) =>
        string.Format(culture, localizer.Plural(unit.Spoken, (int)Math.Min(count, int.MaxValue)), count));

    public string WriteInvariant(TimeSpan duration)
    {
        var rounded = Round(duration);
        var sign = rounded < TimeSpan.Zero ? "-" : "";
        var wholeDays = Math.Floor(Math.Abs((decimal)rounded.Ticks) / TimeSpan.TicksPerDay);
        var (hours, minutes) = (Math.Abs(rounded.Hours), Math.Abs(rounded.Minutes));
        var clock = seconds ? $"{minutes:00}:{Math.Abs(rounded.Seconds):00}" : $"{minutes:00}";
        return wholeDays > 0 ? $"{sign}{wholeDays}.{hours:00}:{clock}" : $"{sign}{hours}:{clock}";
    }

    public TimeSpan Round(TimeSpan duration)
    {
        var units = Math.Round((decimal)duration.Ticks / Smallest.Ticks, MidpointRounding.AwayFromZero);
        return TimeSpan.FromTicks((long)Math.Clamp(units * Smallest.Ticks, long.MinValue, long.MaxValue));
    }

    public bool TryRead(string text, out TimeSpan duration)
    {
        duration = default;
        var rest = TypedText.Plain(text).Trim();
        var sign = new[] { culture.NumberFormat.NegativeSign, "-", "−" }
            .FirstOrDefault(sign => rest.StartsWith(sign, StringComparison.Ordinal));
        rest = sign is null ? rest : rest[sign.Length..].TrimStart();
        if (!(TryReadClock(rest, out var ticks) || TryReadHours(rest, out ticks) || TryReadWords(rest, out ticks))
            || ticks > long.MaxValue)
        {
            return false;
        }

        duration = Round(TimeSpan.FromTicks((long)(sign is null ? ticks : -ticks)));
        return true;
    }

    private static bool TryReadClock(string text, out decimal ticks)
    {
        var clock = Clock().Match(text);
        decimal Part(int group) => clock.Groups[group].Success
            ? decimal.Parse(clock.Groups[group].Value, CultureInfo.InvariantCulture) : 0;
        ticks = clock.Success ? Part(1) * TimeSpan.TicksPerDay + Part(2) * TimeSpan.TicksPerHour
            + Part(3) * TimeSpan.TicksPerMinute + Part(4) * TimeSpan.TicksPerSecond : 0;
        return clock.Success;
    }

    // A bare number is hours, as a timesheet reads it.
    private bool TryReadHours(string text, out decimal ticks)
    {
        var read = decimal.TryParse(TypedText.PlainNumber(text, culture), NumberStyles.AllowDecimalPoint, culture,
            out var hours) && hours <= long.MaxValue / TimeSpan.TicksPerHour;
        ticks = read ? hours * TimeSpan.TicksPerHour : 0;
        return read;
    }

    private bool TryReadWords(string text, out decimal ticks)
    {
        ticks = 0;
        var words = UnitWords();
        var at = 0;
        for (var piece = Piece().Match(text); piece.Success; piece = piece.NextMatch())
        {
            if (piece.Index != at || !words.TryGetValue(piece.Groups["unit"].Value, out var unit)
                || !decimal.TryParse(TypedText.PlainNumber(piece.Groups["count"].Value, culture),
                    NumberStyles.AllowDecimalPoint, culture, out var count) || count > long.MaxValue / unit)
            {
                return false;
            }

            ticks += count * unit;
            at = piece.Index + piece.Length;
        }

        return at > 0 && at == text.Length;
    }

    // A word two units share goes to the larger one.
    private Dictionary<string, long> UnitWords()
    {
        var words = new Dictionary<string, long>(StringComparer.Create(culture, ignoreCase: true));
        foreach (var unit in new[] { Day, Hour, Minute, Second })
        {
            foreach (var word in localizer[unit.Words].Split('|',
                         StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                words.TryAdd(word.TrimEnd('.'), unit.Ticks);
            }
        }

        return words;
    }

    private string Join(TimeSpan duration, Func<Unit, long, string> write)
    {
        var rounded = Round(duration);
        var rest = Math.Abs((decimal)rounded.Ticks);
        var parts = new List<string>();
        foreach (var unit in new[] { days ? Day : null, Hour, Minute, seconds ? Second : null }.OfType<Unit>())
        {
            var count = Math.Floor(rest / unit.Ticks);
            rest -= count * unit.Ticks;
            if (count > 0)
            {
                parts.Add(write(unit, (long)count));
            }
        }

        var text = parts.Count == 0 ? write(Minute, 0) : string.Join(" ", parts);
        return rounded < TimeSpan.Zero ? culture.NumberFormat.NegativeSign + text : text;
    }

    // [d.]h:mm[:ss], as TimeSpan writes it, though the hours may pass 23 when there's no day part.
    [GeneratedRegex(@"^(?:(\d{1,8})\.)?(\d{1,9}):([0-5]?\d)(?::([0-5]?\d))?$")]
    private static partial Regex Clock();

    // A number and a unit word, such as "2 h", "1.5 hours" or "30min"; the word may end in a period, as "Std." does.
    [GeneratedRegex(@"\s*(?<count>\d+(?:[.,٫]\d+)?)\s*(?<unit>[\p{L}\p{M}]+)\.?\s*")]
    private static partial Regex Piece();

    private sealed record Unit(long Ticks, string Short, string Spoken, string Words);
}
