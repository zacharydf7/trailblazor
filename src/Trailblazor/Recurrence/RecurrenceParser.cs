using System.Globalization;
using System.Text.RegularExpressions;

namespace Trailblazor;

// Reads an RRULE value into a Recurrence. A part outside the subset fails the whole rule, so none is half-read.
internal static partial class RecurrenceParser
{
    private static readonly string[] Supported =
        ["FREQ", "INTERVAL", "COUNT", "UNTIL", "BYDAY", "BYMONTHDAY", "BYMONTH", "BYSETPOS", "WKST"];

    public static Recurrence Parse(string rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var text = rule.Trim().ToUpperInvariant();
        text = text.StartsWith("RRULE:", StringComparison.Ordinal) ? text["RRULE:".Length..] : text;
        var parts = new Dictionary<string, string>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var equals = part.IndexOf('=');
            if (equals <= 0)
            {
                throw new FormatException($"'{part}' isn't an RRULE part, which is written NAME=value.");
            }

            var name = part[..equals];
            if (!Supported.Contains(name))
            {
                throw new FormatException($"The RRULE part {name} isn't supported.");
            }

            if (!parts.TryAdd(name, part[(equals + 1)..]))
            {
                throw new FormatException($"The RRULE part {name} is there twice.");
            }
        }

        var frequency = Frequency(parts.GetValueOrDefault("FREQ")
            ?? throw new FormatException("The rule has no FREQ."));
        var weekStart = parts.TryGetValue("WKST", out var code) ? Weekday(code, "WKST=" + code) : DayOfWeek.Monday;
        try
        {
            return new Recurrence(frequency, Number(parts, "INTERVAL") ?? 1, Number(parts, "COUNT"), Until(parts),
                List(parts, "BYDAY", Day), List(parts, "BYMONTHDAY", Number), List(parts, "BYMONTH", Number),
                List(parts, "BYSETPOS", Number), weekStart);
        }
        catch (ArgumentException exception)
        {
            throw new FormatException(exception.Message, exception);
        }
    }

    private static RecurrenceFrequency Frequency(string value) => value switch
    {
        "DAILY" => RecurrenceFrequency.Daily,
        "WEEKLY" => RecurrenceFrequency.Weekly,
        "MONTHLY" => RecurrenceFrequency.Monthly,
        "YEARLY" => RecurrenceFrequency.Yearly,
        "HOURLY" or "MINUTELY" or "SECONDLY" =>
            throw new FormatException($"FREQ={value} isn't supported. FREQ must be DAILY, WEEKLY, MONTHLY or "
                + "YEARLY."),
        _ => throw new FormatException($"FREQ={value} isn't a frequency. FREQ must be DAILY, WEEKLY, MONTHLY or "
            + "YEARLY."),
    };

    private static int? Number(Dictionary<string, string> parts, string name) =>
        parts.TryGetValue(name, out var value) ? Number(value, name) : null;

    private static int Number(string value, string name) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number
            : throw new FormatException($"{name}={value} isn't a whole number.");

    // UNTIL ending in Z is an instant; without it, a wall time or a date in the series' zone.
    private static DateTime? Until(Dictionary<string, string> parts)
    {
        if (!parts.TryGetValue("UNTIL", out var value))
        {
            return null;
        }

        var parsed = value.EndsWith('Z')
            ? DateTime.TryParseExact(value, "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var until)
            : DateTime.TryParseExact(value, ["yyyyMMdd'T'HHmmss", "yyyyMMdd"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out until);
        return parsed ? until
            : throw new FormatException(
                $"UNTIL={value} isn't a date such as 20270331 or a time such as 20270331T000000Z.");
    }

    private static List<T> List<T>(Dictionary<string, string> parts, string name, Func<string, string, T> read) =>
        parts.TryGetValue(name, out var value) ? [.. value.Split(',').Select(item => read(item, name))] : [];

    private static RecurrenceDay Day(string value, string name)
    {
        var match = DayPattern().Match(value);
        if (!match.Success)
        {
            throw new FormatException($"{name}={value} isn't a weekday such as MO, or one by its place such as 1MO.");
        }

        var ordinal = match.Groups["place"].Success ? Number(match.Groups["place"].Value, name) : 0;
        if (ordinal is < -53 or > 53)
        {
            throw new FormatException($"{name}={value} has an ordinal outside -53 to 53.");
        }

        return new(Weekday(match.Groups["day"].Value, $"{name}={value}"), ordinal);
    }

    private static DayOfWeek Weekday(string code, string part)
    {
        var index = Array.IndexOf(RecurrenceDay.Codes, code);
        return index >= 0 ? (DayOfWeek)index : throw new FormatException($"{part} isn't a weekday.");
    }

    [GeneratedRegex("^(?<place>[+-]?[1-9][0-9]?)?(?<day>[A-Z]{2})$")]
    private static partial Regex DayPattern();
}
