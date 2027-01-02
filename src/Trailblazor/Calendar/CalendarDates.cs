using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Trailblazor;

// The date arithmetic and names shared by the calendar and the date range picker's calendar.
internal static partial class CalendarDates
{
    // Tells a calendar that it's the one in a picker's popup.
    public const string InPickerCascade = "TbCalendar.InPicker";

    private static readonly ConditionalWeakTable<CultureInfo, CultureInfo> GregorianCultures = [];
    private static readonly ConditionalWeakTable<CultureInfo, CultureInfo?[]> FirstDayCultures = [];

    // The grid is Gregorian, so a culture with another calendar, such as th-TH, names and reads dates in Gregorian too.
    public static CultureInfo Gregorian(CultureInfo culture) => culture.DateTimeFormat.Calendar is GregorianCalendar
        || !culture.OptionalCalendars.OfType<GregorianCalendar>().Any()
        ? culture
        : GregorianCultures.GetValue(culture, static other =>
        {
            var copy = (CultureInfo)other.Clone();
            copy.DateTimeFormat.Calendar = other.OptionalCalendars.OfType<GregorianCalendar>().First();
            return CultureInfo.ReadOnly(copy);
        });

    // The Gregorian culture with its weeks starting on the given day, if any. Each culture keeps one copy per weekday,
    // so a render that reads it for every date makes no new copies.
    public static CultureInfo Gregorian(CultureInfo culture, DayOfWeek? firstDay)
    {
        var gregorian = Gregorian(culture);
        if (firstDay is not { } day || gregorian.DateTimeFormat.FirstDayOfWeek == day)
        {
            return gregorian;
        }

        var byDay = FirstDayCultures.GetValue(gregorian, static _ => new CultureInfo?[7]);
        if (byDay[(int)day] is not { } starting)
        {
            var copy = (CultureInfo)gregorian.Clone();
            copy.DateTimeFormat.FirstDayOfWeek = day;
            byDay[(int)day] = starting = CultureInfo.ReadOnly(copy);
        }

        return starting;
    }

    // The most characters a date takes in a format, so a box can make room for its text in a wide font. Days 22 to 28
    // of each month give two-digit days and every month and weekday name, and 2026 a two-digit short year.
    public static int LongestDate(string format, CultureInfo culture) =>
        (from month in Enumerable.Range(1, 12) from day in Enumerable.Range(22, 7)
            select new DateOnly(2026, month, day).ToString(format, culture).Length).Max();

    public static int LongestTime(string format, CultureInfo culture) =>
        Math.Max(new TimeOnly(10, 10, 10).ToString(format, culture).Length,
            new TimeOnly(22, 10, 10).ToString(format, culture).Length);

    public static void ThrowUnlessDate<TDate>(string component) where TDate : struct
    {
        if (typeof(TDate) != typeof(DateOnly) && typeof(TDate) != typeof(DateTime))
        {
            throw new InvalidOperationException($"{component} chooses DateOnly or DateTime, not {typeof(TDate).Name}.");
        }
    }

    // The month's days in weeks, with null for the days of the months either side.
    public static IEnumerable<DateOnly?[]> Weeks(DateOnly month, CultureInfo culture)
    {
        var lead = ((int)month.DayOfWeek - (int)culture.DateTimeFormat.FirstDayOfWeek + 7) % 7;
        var length = DateTime.DaysInMonth(month.Year, month.Month);
        for (var first = -lead; first < length; first += 7)
        {
            yield return [.. Enumerable.Range(first, 7)
                .Select(day => day >= 0 && day < length ? month.AddDays(day) : (DateOnly?)null)];
        }
    }

    // A week's number by the culture's rule, in the Gregorian calendar the grid shows, read from the day that rule
    // decides by, so a week across New Year has one number in both months: its last day for FirstDay, its fourth for
    // FirstFourDayWeek (the ISO 8601 number for Monday weeks) and its first for FirstFullWeek.
    public static int WeekNumber(DateOnly?[] week, CultureInfo culture)
    {
        var at = Array.FindIndex(week, date => date is not null);
        var format = culture.DateTimeFormat;
        var offset = format.CalendarWeekRule switch
        {
            CalendarWeekRule.FirstDay => 6,
            CalendarWeekRule.FirstFourDayWeek => 3,
            _ => 0,
        };
        // Clamped, so the first week of year 1 and the last of 9999 don't step outside the dates DateOnly holds.
        var day = DateOnly.FromDayNumber(Math.Clamp(week[at]!.Value.DayNumber - at + offset,
            DateOnly.MinValue.DayNumber, DateOnly.MaxValue.DayNumber));
        return GridCalendar.GetWeekOfYear(day.ToDateTime(TimeOnly.MinValue), format.CalendarWeekRule,
            format.FirstDayOfWeek);
    }

    private static readonly GregorianCalendar GridCalendar = new();

    public static IEnumerable<int> WeekDays(CultureInfo culture) => Enumerable.Range(0, 7)
        .Select(day => ((int)culture.DateTimeFormat.FirstDayOfWeek + day) % 7);

    // The day is written unpadded, as its button shows it: a culture's long date can pad it (the invariant culture
    // writes "04"), and the accessible name must contain the visible label.
    public static string DayName(DateOnly date, CultureInfo culture) =>
        date.ToString(PaddedDay().Replace(culture.DateTimeFormat.LongDatePattern, "d"), culture);

    public static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    public static DateOnly SameDayIn(DateOnly month, int day) =>
        new(month.Year, month.Month, Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));

    // The day an empty calendar starts on: the given month's day with today's number, or today when none is given.
    public static DateOnly OpeningDate<TDate>(TDate? month, DateOnly today) where TDate : struct =>
        month is { } shown ? SameDayIn(ToDate(shown), today.Day) : today;

    // The date a pick holds: a month's first day, or January 1 for a year, moved up to min when min falls inside it.
    public static DateOnly Picked(CalendarPick pick, DateOnly date, DateOnly min)
    {
        var first = pick switch
        {
            CalendarPick.Month => FirstOfMonth(date),
            CalendarPick.Year => new DateOnly(date.Year, 1, 1),
            _ => date,
        };
        return first < min ? min : first;
    }

    // What the grid and the date picker's box tell the testing helpers about Pick, or nothing for a day.
    public static string? PickMark(CalendarPick pick) =>
        pick == CalendarPick.Day ? null : pick.ToString().ToLowerInvariant();

    // A month or a year can't be chosen when it lies wholly before min or after max.
    public static bool IsUnavailableMonth(DateOnly month, DateOnly min, DateOnly max) =>
        month < FirstOfMonth(min) || month > max;

    public static bool IsUnavailableYear(int year, DateOnly min, DateOnly max) => year < min.Year || year > max.Year;

    // A culture's short date without its day, such as M/yyyy from M/d/yyyy or MM.yyyy from dd.MM.yyyy.
    public static string MonthPattern(string datePattern) => DayAndSeparator().Replace(datePattern, "", 1);

    // How a picked day, month or year is written: the culture's short date, that date without its day, or the year.
    public static string PickPattern(CalendarPick pick, CultureInfo culture) => pick switch
    {
        CalendarPick.Month => MonthPattern(culture.DateTimeFormat.ShortDatePattern),
        CalendarPick.Year => "yyyy",
        _ => culture.DateTimeFormat.ShortDatePattern,
    };

    // A date before min, after max, or one isDisabled rules out can't be chosen.
    public static bool IsUnavailable<TDate>(DateOnly date, TDate? min, TDate? max, Func<TDate, bool>? isDisabled)
        where TDate : struct =>
        (min is { } first && date < ToDate(first)) || (max is { } last && date > ToDate(last))
        || (isDisabled?.Invoke(FromDate<TDate>(date)) ?? false);

    // Whether the day, month or year that holds a date can't be picked.
    public static bool IsUnavailable<TDate>(CalendarPick pick, DateOnly date, TDate? min, TDate? max,
        Func<TDate, bool>? isDisabled) where TDate : struct
    {
        var (first, last) = (min is { } from ? ToDate(from) : DateOnly.MinValue,
            max is { } to ? ToDate(to) : DateOnly.MaxValue);
        return pick switch
        {
            CalendarPick.Month => IsUnavailableMonth(FirstOfMonth(date), first, last),
            CalendarPick.Year => IsUnavailableYear(date.Year, first, last),
            _ => IsUnavailable(date, min, max, isDisabled),
        };
    }

    public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string? IsoOrNull(DateOnly? date) => date is { } day ? Iso(day) : null;

    public static DateOnly ToDate<TDate>(TDate value) where TDate : struct =>
        value is DateTime time ? DateOnly.FromDateTime(time) : (DateOnly)(object)value;

    public static TDate FromDate<TDate>(DateOnly date) where TDate : struct => typeof(TDate) == typeof(DateTime)
        ? (TDate)(object)date.ToDateTime(TimeOnly.MinValue)
        : (TDate)(object)date;

    // A date the user left alone keeps its time of day; only a changed date becomes midnight.
    public static TDate? Keep<TDate>(DateOnly? date, TDate? old) where TDate : struct =>
        date is not { } day ? null : old is { } kept && ToDate(kept) == day ? kept : FromDate<TDate>(day);

    // The format as people write it, such as MM/DD/YYYY, in the localizer's letters, for a placeholder and messages.
    public static string FormatHint(string format, ITbLocalizer localizer) => DatePart().Replace(format,
        match => string.Concat(Enumerable.Repeat(localizer[match.Value[0] switch
        {
            'd' => TbStrings.DateHintDay,
            'M' => TbStrings.DateHintMonth,
            _ => TbStrings.DateHintYear,
        }], match.Value[0] == 'y' ? match.Length : 2)));

    // Typed text may leave out a day's or month's leading zero, give the year in two digits, or use another script's
    // digits. It may also be year first, such as 1990-05-04, as a browser fills in a birthday, unless the culture has
    // another calendar, where that year would be taken for one of its own.
    public static bool TryReadDate(string text, string format, CultureInfo culture, out DateOnly date)
    {
        var loose = PaddedMonth().Replace(PaddedDay().Replace(TypedText.Plain(format), "d"), "M");
        string[] formats = [loose, FullYear().Replace(loose, "yy")];
        if (culture.DateTimeFormat.Calendar is GregorianCalendar)
        {
            formats = [.. formats, "yyyy-M-d"];
        }

        return DateOnly.TryParseExact(TypedText.Plain(text).Trim(), formats, TypedText.Plain(culture),
            DateTimeStyles.None, out date);
    }

    public static bool TryReadMoment(string text, string? format, CultureInfo culture, out DateTime moment) =>
        TryReadMoment(text, format, culture, DateTimeStyles.None, out moment);

    // The app's format comes first. The culture's own patterns come before TryParse, for the reason TimeList.TryRead
    // gives.
    private static bool TryReadMoment(string text, string? format, CultureInfo culture, DateTimeStyles styles,
        out DateTime moment)
    {
        (text, culture) = (TypedText.Plain(text), TypedText.Plain(culture));
        return DateTime.TryParseExact(text, MomentFormats(format, culture), culture,
                styles | DateTimeStyles.AllowWhiteSpaces, out moment)
            || DateTime.TryParse(TimeList.WithColon(text), culture, styles, out moment);
    }

    // Text without an offset is a time in the zone. Text with one is first read in UTC, since the local time of a moment
    // on the first or last day can be out of range.
    public static bool TryReadMoment(string text, string? format, CultureInfo culture, TimeZoneInfo zone,
        out DateTimeOffset moment)
    {
        moment = default;
        if (!TryReadMoment(text, format, culture, DateTimeStyles.AdjustToUniversal, out var read))
        {
            return false;
        }

        if (read.Kind == DateTimeKind.Unspecified)
        {
            var fits = WallTime.IsInRange(read, zone);
            moment = fits ? WallTime.ToInstant(read, zone) : default;
            return fits;
        }

        (text, culture) = (TypedText.Plain(text), TypedText.Plain(culture));
        return DateTimeOffset.TryParseExact(text, MomentFormats(format, culture), culture,
                DateTimeStyles.AllowWhiteSpaces, out moment)
            || DateTimeOffset.TryParse(TimeList.WithColon(text), culture, DateTimeStyles.None, out moment);
    }

    private static string[] MomentFormats(string? format, CultureInfo culture)
    {
        var own = culture.DateTimeFormat;
        string[] shown = [$"{own.ShortDatePattern} {own.ShortTimePattern}",
            $"{own.ShortDatePattern} {own.LongTimePattern}"];
        string[] patterns = [.. shown, .. shown.Select(pattern => $"{pattern} zzz")];
        return [.. format is null ? [] : LooseFormats(TypedText.Plain(format), culture),
            .. patterns.SelectMany(pattern => LooseFormats(pattern, culture))];
    }

    // The formats a date in this format is read in: the format itself, so a fixed one such as "o" reads what it
    // wrote, then a standard format such as "d" as the culture writes it, each with one digit allowed where it has
    // two, so "dd/MM/yyyy" also reads "3/4/2026".
    public static string[] LooseFormats(string format, CultureInfo culture)
    {
        var patterns = format.Length == 1 ? culture.DateTimeFormat.GetAllDateTimePatterns(format[0]) : [format];
        // A lone letter left over, as from "dd", would be a standard format.
        return [format, .. patterns, .. patterns
            .Select(pattern => PaddedPart().Replace(pattern, part => part.Value[..1]))
            .Select(loose => loose.Length == 1 ? $"%{loose}" : loose)];
    }

    [GeneratedRegex("(?<!d)dd(?!d)|(?<!M)MM(?!M)|(?<!H)HH(?!H)|(?<!h)hh(?!h)|(?<!m)mm(?!m)|(?<!s)ss(?!s)")]
    private static partial Regex PaddedPart();

    [GeneratedRegex("^d{1,2}[^dMy]*|[^dMy]*(?<!d)d{1,2}(?!d)")]
    private static partial Regex DayAndSeparator();

    [GeneratedRegex("(?<!d)dd(?!d)")]
    private static partial Regex PaddedDay();

    [GeneratedRegex("(?<!M)MM(?!M)")]
    private static partial Regex PaddedMonth();

    [GeneratedRegex("(?<!y)yyyy(?!y)")]
    private static partial Regex FullYear();

    [GeneratedRegex("(?<!d)d{1,2}(?!d)|(?<!M)M{1,2}(?!M)|y+")]
    private static partial Regex DatePart();
}
