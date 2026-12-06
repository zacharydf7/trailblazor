namespace Trailblazor;

// Lists the dates a rule repeats on, as RFC 5545 §3.3.10 builds a recurrence set.
internal sealed class RecurrenceDates
{
    // The calendar repeats every 146,097 days, so a rule with no match in that times INTERVAL never matches.
    private const long DaysInCycle = 146_097;

    private readonly Recurrence _rule;
    private readonly DateOnly _start;
    private readonly RecurrenceDay[] _days;
    private readonly int[] _monthDays;
    private readonly int[] _months;

    public RecurrenceDates(Recurrence rule, DateOnly start)
    {
        _rule = rule;
        _start = start;
        _days = [.. rule.ByDay];
        _monthDays = [.. rule.ByMonthDay];
        _months = [.. rule.ByMonth];
        // Without BYDAY or BYMONTHDAY, a rule repeats on the start's weekday, day of the month or date.
        if (_days.Length == 0 && _monthDays.Length == 0)
        {
            switch (rule.Frequency)
            {
                case RecurrenceFrequency.Weekly:
                    _days = [new(start.DayOfWeek)];
                    break;
                case RecurrenceFrequency.Monthly:
                    _monthDays = [start.Day];
                    break;
                case RecurrenceFrequency.Yearly:
                    _monthDays = [start.Day];
                    _months = _months.Length == 0 ? [start.Month] : _months;
                    break;
            }
        }
    }

    // The dates from the start on, in order, up to and including last.
    public IEnumerable<DateOnly> Through(DateOnly last)
    {
        var period = FirstPeriod();
        var cycleEnd = period.First + DaysInCycle * _rule.Interval;
        var found = false;
        while (period.First <= last.DayNumber)
        {
            foreach (var date in Pick(DaysIn(period)))
            {
                if (date > last)
                {
                    yield break;
                }

                if (date >= _start)
                {
                    found = true;
                    yield return date;
                }
            }

            if ((!found && period.First >= cycleEnd) || !TryNext(ref period))
            {
                yield break;
            }
        }
    }

    private Period FirstPeriod()
    {
        switch (_rule.Frequency)
        {
            case RecurrenceFrequency.Daily:
                return new(_start.DayNumber, 1);
            case RecurrenceFrequency.Weekly:
                var intoWeek = ((int)_start.DayOfWeek - (int)_rule.WeekStart + 7) % 7;
                return new(_start.DayNumber - intoWeek, 7);
            case RecurrenceFrequency.Monthly:
                return Month(_start.Year, _start.Month);
            default:
                return Year(_start.Year);
        }
    }

    // Moves to the period INTERVAL periods on, or says there's none before DateOnly.MaxValue.
    private bool TryNext(ref Period period)
    {
        var first = period.First;
        switch (_rule.Frequency)
        {
            case RecurrenceFrequency.Daily or RecurrenceFrequency.Weekly:
                var next = first + period.Length * (long)_rule.Interval;
                if (next > DateOnly.MaxValue.DayNumber)
                {
                    return false;
                }

                period = period with { First = (int)next };
                return true;
            case RecurrenceFrequency.Monthly:
                var date = DateOnly.FromDayNumber(first);
                var month = date.Year * 12L + date.Month - 1 + _rule.Interval;
                if (month / 12 > DateOnly.MaxValue.Year)
                {
                    return false;
                }

                period = Month((int)(month / 12), (int)(month % 12) + 1);
                return true;
            default:
                var year = DateOnly.FromDayNumber(first).Year + (long)_rule.Interval;
                if (year > DateOnly.MaxValue.Year)
                {
                    return false;
                }

                period = Year((int)year);
                return true;
        }
    }

    private List<DateOnly> DaysIn(Period period)
    {
        var days = new List<DateOnly>();
        // A week can start before DateOnly.MinValue, whose days don't exist.
        for (var number = Math.Max(period.First, 0); number < period.First + period.Length; number++)
        {
            var day = DateOnly.FromDayNumber(number);
            if (Matches(day))
            {
                days.Add(day);
            }
        }

        return days;
    }

    private bool Matches(DateOnly day)
    {
        if (_months.Length > 0 && !_months.Contains(day.Month))
        {
            return false;
        }

        // A negative day of the month counts back from its last day, which is -1.
        var monthLength = DateTime.DaysInMonth(day.Year, day.Month);
        if (_monthDays.Length > 0
            && !_monthDays.Any(monthDay => monthDay == day.Day || monthDay == day.Day - monthLength - 1))
        {
            return false;
        }

        return _days.Length == 0 || _days.Any(weekday =>
            weekday.Day == day.DayOfWeek && (weekday.Ordinal == 0 || IsInPlace(day, weekday.Ordinal, monthLength)));
    }

    // RFC 5545 counts an ordinal in the month for MONTHLY, or YEARLY with BYMONTH, and in the year otherwise.
    private bool IsInPlace(DateOnly day, int ordinal, int monthLength)
    {
        var inMonth = _rule.Frequency == RecurrenceFrequency.Monthly || _rule.ByMonth.Count > 0;
        var (index, length) = inMonth ? (day.Day, monthLength) : (day.DayOfYear, DaysInYear(day.Year));
        return ordinal > 0 ? (index - 1) / 7 + 1 == ordinal : (length - index) / 7 + 1 == -ordinal;
    }

    // BYSETPOS keeps the days at its places in the period's list, 1 for the first and -1 for the last.
    private IEnumerable<DateOnly> Pick(List<DateOnly> days)
    {
        if (_rule.BySetPosition.Count == 0)
        {
            return days;
        }

        return _rule.BySetPosition.Select(position => position > 0 ? position - 1 : days.Count + position)
            .Where(index => index >= 0 && index < days.Count).Select(index => days[index]).Distinct().Order();
    }

    private static Period Month(int year, int month) =>
        new(new DateOnly(year, month, 1).DayNumber, DateTime.DaysInMonth(year, month));

    private static Period Year(int year) => new(new DateOnly(year, 1, 1).DayNumber, DaysInYear(year));

    private static int DaysInYear(int year) => DateTime.IsLeapYear(year) ? 366 : 365;

    private readonly record struct Period(int First, int Length);
}
