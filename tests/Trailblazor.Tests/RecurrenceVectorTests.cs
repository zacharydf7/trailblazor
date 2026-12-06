using System.Globalization;

namespace Trailblazor.Tests;

// Test vectors adapted from python-dateutil's tests/test_rrule.py (Apache-2.0 and BSD-3-Clause) and rrule.js's
// test/rrule.test.ts (BSD-3-Clause), whose notices are in src/Trailblazor/THIRD-PARTY-NOTICES.md. A comment names the
// test each row comes from. Both libraries' starts there have no zone, so these run in UTC. Their rules with parts
// outside the subset are left out, and so are their ordinals on weekly and daily rules, which Recurrence refuses.
public class RecurrenceVectorTests
{
    public static TheoryData<string, string, string> DateutilVectors => new()
    {
        // testYearly
        { "FREQ=YEARLY;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1998-09-02T09:00 1999-09-02T09:00" },
        // testYearlyInterval
        { "FREQ=YEARLY;INTERVAL=2;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1999-09-02T09:00 2001-09-02T09:00" },
        // testYearlyIntervalLarge
        { "FREQ=YEARLY;INTERVAL=100;COUNT=3", "1997-09-02T09:00",
            "1997-09-02T09:00 2097-09-02T09:00 2197-09-02T09:00" },
        // testYearlyByMonth
        { "FREQ=YEARLY;COUNT=3;BYMONTH=1,3", "1997-09-02T09:00", "1998-01-02T09:00 1998-03-02T09:00 1999-01-02T09:00" },
        // testYearlyByMonthDay
        { "FREQ=YEARLY;COUNT=3;BYMONTHDAY=1,3", "1997-09-02T09:00",
            "1997-09-03T09:00 1997-10-01T09:00 1997-10-03T09:00" },
        // testYearlyByMonthAndMonthDay
        { "FREQ=YEARLY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=5,7", "1997-09-02T09:00",
            "1998-01-05T09:00 1998-01-07T09:00 1998-03-05T09:00" },
        // testYearlyByWeekDay
        { "FREQ=YEARLY;COUNT=3;BYDAY=TU,TH", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-04T09:00 1997-09-09T09:00" },
        // testYearlyByNWeekDay
        { "FREQ=YEARLY;COUNT=3;BYDAY=1TU,-1TH", "1997-09-02T09:00",
            "1997-12-25T09:00 1998-01-06T09:00 1998-12-31T09:00" },
        // testYearlyByNWeekDayLarge
        { "FREQ=YEARLY;COUNT=3;BYDAY=3TU,-3TH", "1997-09-02T09:00",
            "1997-12-11T09:00 1998-01-20T09:00 1998-12-17T09:00" },
        // testYearlyByMonthAndWeekDay
        { "FREQ=YEARLY;COUNT=3;BYMONTH=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-01-06T09:00 1998-01-08T09:00" },
        // testYearlyByMonthAndNWeekDay
        { "FREQ=YEARLY;COUNT=3;BYMONTH=1,3;BYDAY=1TU,-1TH", "1997-09-02T09:00",
            "1998-01-06T09:00 1998-01-29T09:00 1998-03-03T09:00" },
        // testYearlyByMonthAndNWeekDayLarge
        { "FREQ=YEARLY;COUNT=3;BYMONTH=1,3;BYDAY=3TU,-3TH", "1997-09-02T09:00",
            "1998-01-15T09:00 1998-01-20T09:00 1998-03-12T09:00" },
        // testYearlyByMonthDayAndWeekDay
        { "FREQ=YEARLY;COUNT=3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-02-03T09:00 1998-03-03T09:00" },
        // testYearlyByMonthAndMonthDayAndWeekDay
        { "FREQ=YEARLY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-03-03T09:00 2001-03-01T09:00" },
        // testMonthly
        { "FREQ=MONTHLY;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-10-02T09:00 1997-11-02T09:00" },
        // testMonthlyInterval
        { "FREQ=MONTHLY;INTERVAL=2;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-11-02T09:00 1998-01-02T09:00" },
        // testMonthlyIntervalLarge
        { "FREQ=MONTHLY;INTERVAL=18;COUNT=3", "1997-09-02T09:00",
            "1997-09-02T09:00 1999-03-02T09:00 2000-09-02T09:00" },
        // testMonthlyByMonth
        { "FREQ=MONTHLY;COUNT=3;BYMONTH=1,3", "1997-09-02T09:00",
            "1998-01-02T09:00 1998-03-02T09:00 1999-01-02T09:00" },
        // testMonthlyByMonthDay
        { "FREQ=MONTHLY;COUNT=3;BYMONTHDAY=1,3", "1997-09-02T09:00",
            "1997-09-03T09:00 1997-10-01T09:00 1997-10-03T09:00" },
        // testMonthlyByMonthAndMonthDay
        { "FREQ=MONTHLY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=5,7", "1997-09-02T09:00",
            "1998-01-05T09:00 1998-01-07T09:00 1998-03-05T09:00" },
        // testMonthlyByNWeekDay
        { "FREQ=MONTHLY;COUNT=3;BYDAY=1TU,-1TH", "1997-09-02T09:00",
            "1997-09-02T09:00 1997-09-25T09:00 1997-10-07T09:00" },
        // testMonthlyByNWeekDayLarge
        { "FREQ=MONTHLY;COUNT=3;BYDAY=3TU,-3TH", "1997-09-02T09:00",
            "1997-09-11T09:00 1997-09-16T09:00 1997-10-16T09:00" },
        // testMonthlyByMonthAndWeekDay
        { "FREQ=MONTHLY;COUNT=3;BYMONTH=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-01-06T09:00 1998-01-08T09:00" },
        // testMonthlyByMonthAndNWeekDay
        { "FREQ=MONTHLY;COUNT=3;BYMONTH=1,3;BYDAY=1TU,-1TH", "1997-09-02T09:00",
            "1998-01-06T09:00 1998-01-29T09:00 1998-03-03T09:00" },
        // testMonthlyByMonthAndNWeekDayLarge
        { "FREQ=MONTHLY;COUNT=3;BYMONTH=1,3;BYDAY=3TU,-3TH", "1997-09-02T09:00",
            "1998-01-15T09:00 1998-01-20T09:00 1998-03-12T09:00" },
        // testMonthlyByMonthDayAndWeekDay
        { "FREQ=MONTHLY;COUNT=3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-02-03T09:00 1998-03-03T09:00" },
        // testMonthlyByMonthAndMonthDayAndWeekDay
        { "FREQ=MONTHLY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-03-03T09:00 2001-03-01T09:00" },
        // testWeekly
        { "FREQ=WEEKLY;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-09T09:00 1997-09-16T09:00" },
        // testWeeklyInterval
        { "FREQ=WEEKLY;INTERVAL=2;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-16T09:00 1997-09-30T09:00" },
        // testWeeklyIntervalLarge
        { "FREQ=WEEKLY;INTERVAL=20;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1998-01-20T09:00 1998-06-09T09:00" },
        // testWeeklyByMonth
        { "FREQ=WEEKLY;COUNT=3;BYMONTH=1,3", "1997-09-02T09:00", "1998-01-06T09:00 1998-01-13T09:00 1998-01-20T09:00" },
        // testWeeklyByMonthDay
        { "FREQ=WEEKLY;COUNT=3;BYMONTHDAY=1,3", "1997-09-02T09:00",
            "1997-09-03T09:00 1997-10-01T09:00 1997-10-03T09:00" },
        // testWeeklyByMonthAndMonthDay
        { "FREQ=WEEKLY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=5,7", "1997-09-02T09:00",
            "1998-01-05T09:00 1998-01-07T09:00 1998-03-05T09:00" },
        // testWeeklyByWeekDay
        { "FREQ=WEEKLY;COUNT=3;BYDAY=TU,TH", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-04T09:00 1997-09-09T09:00" },
        // testWeeklyByMonthAndWeekDay
        { "FREQ=WEEKLY;COUNT=3;BYMONTH=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-01-06T09:00 1998-01-08T09:00" },
        // testWeeklyByMonthDayAndWeekDay
        { "FREQ=WEEKLY;COUNT=3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-02-03T09:00 1998-03-03T09:00" },
        // testWeeklyByMonthAndMonthDayAndWeekDay
        { "FREQ=WEEKLY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-03-03T09:00 2001-03-01T09:00" },
        // testDaily
        { "FREQ=DAILY;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-03T09:00 1997-09-04T09:00" },
        // testDailyInterval
        { "FREQ=DAILY;INTERVAL=2;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-04T09:00 1997-09-06T09:00" },
        // testDailyIntervalLarge
        { "FREQ=DAILY;INTERVAL=92;COUNT=3", "1997-09-02T09:00", "1997-09-02T09:00 1997-12-03T09:00 1998-03-05T09:00" },
        // testDailyByMonth
        { "FREQ=DAILY;COUNT=3;BYMONTH=1,3", "1997-09-02T09:00", "1998-01-01T09:00 1998-01-02T09:00 1998-01-03T09:00" },
        // testDailyByMonthDay
        { "FREQ=DAILY;COUNT=3;BYMONTHDAY=1,3", "1997-09-02T09:00",
            "1997-09-03T09:00 1997-10-01T09:00 1997-10-03T09:00" },
        // testDailyByMonthAndMonthDay
        { "FREQ=DAILY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=5,7", "1997-09-02T09:00",
            "1998-01-05T09:00 1998-01-07T09:00 1998-03-05T09:00" },
        // testDailyByWeekDay
        { "FREQ=DAILY;COUNT=3;BYDAY=TU,TH", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-04T09:00 1997-09-09T09:00" },
        // testDailyByMonthAndWeekDay
        { "FREQ=DAILY;COUNT=3;BYMONTH=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-01-06T09:00 1998-01-08T09:00" },
        // testDailyByMonthDayAndWeekDay
        { "FREQ=DAILY;COUNT=3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-02-03T09:00 1998-03-03T09:00" },
        // testDailyByMonthAndMonthDayAndWeekDay
        { "FREQ=DAILY;COUNT=3;BYMONTH=1,3;BYMONTHDAY=1,3;BYDAY=TU,TH", "1997-09-02T09:00",
            "1998-01-01T09:00 1998-03-03T09:00 2001-03-01T09:00" },
        // testUntilNotMatching
        { "FREQ=DAILY;UNTIL=19970905T080000", "1997-09-02T09:00",
            "1997-09-02T09:00 1997-09-03T09:00 1997-09-04T09:00" },
        // testUntilMatching
        { "FREQ=DAILY;UNTIL=19970904T090000", "1997-09-02T09:00",
            "1997-09-02T09:00 1997-09-03T09:00 1997-09-04T09:00" },
        // testUntilSingle
        { "FREQ=DAILY;UNTIL=19970902T090000", "1997-09-02T09:00", "1997-09-02T09:00" },
        // testUntilEmpty
        { "FREQ=DAILY;UNTIL=19970901T090000", "1997-09-02T09:00", "" },
        // testUntilWithDate
        { "FREQ=DAILY;UNTIL=19970905", "1997-09-02T09:00", "1997-09-02T09:00 1997-09-03T09:00 1997-09-04T09:00" },
        // testWkStIntervalMO
        { "FREQ=WEEKLY;INTERVAL=2;COUNT=3;BYDAY=TU,SU;WKST=MO", "1997-09-02T09:00",
            "1997-09-02T09:00 1997-09-07T09:00 1997-09-16T09:00" },
        // testWkStIntervalSU
        { "FREQ=WEEKLY;INTERVAL=2;COUNT=3;BYDAY=TU,SU;WKST=SU", "1997-09-02T09:00",
            "1997-09-02T09:00 1997-09-14T09:00 1997-09-16T09:00" },
        // testDTStartIsDate
        { "FREQ=DAILY;COUNT=3", "1997-09-02T00:00", "1997-09-02T00:00 1997-09-03T00:00 1997-09-04T00:00" },
        // testMaxYear
        { "FREQ=YEARLY;COUNT=3;BYMONTH=2;BYMONTHDAY=31", "9997-09-02T09:00", "" },
    };

    public static TheoryData<string, string, string> RruleJsVectors => new()
    {
        // missing Feb 28 https://github.com/jakubroztocil/rrule/issues/21
        { "FREQ=MONTHLY;COUNT=3;BYMONTHDAY=28", "2013-01-01T00:00",
            "2013-01-28T00:00 2013-02-28T00:00 2013-03-28T00:00" },
        // testMonthlyNegByMonthDayJanFebForNonLeapYear
        { "FREQ=MONTHLY;COUNT=4;BYMONTHDAY=-1", "2013-12-01T09:00",
            "2013-12-31T09:00 2014-01-31T09:00 2014-02-28T09:00 2014-03-31T09:00" },
        // testMonthlyNegByMonthDayJanFebForLeapYear
        { "FREQ=MONTHLY;COUNT=4;BYMONTHDAY=-1", "2015-12-01T09:00",
            "2015-12-31T09:00 2016-01-31T09:00 2016-02-29T09:00 2016-03-31T09:00" },
        // calculates daily recurrences correctly across DST boundaries
        { "FREQ=DAILY;UNTIL=20181106T110000Z", "2018-11-01T11:00",
            "2018-11-01T11:00 2018-11-02T11:00 2018-11-03T11:00 2018-11-04T11:00 2018-11-05T11:00 2018-11-06T11:00" },
        // calculates weekly recurrences correctly across DST boundaries
        { "FREQ=WEEKLY;UNTIL=20181115T050000Z", "2018-10-31T18:00",
            "2018-10-31T18:00 2018-11-07T18:00 2018-11-14T18:00" },
        // calculates byweekday recurrences correctly across DST boundaries
        { "FREQ=WEEKLY;UNTIL=20181009T000000Z;BYDAY=SU,WE", "2018-09-30T00:00",
            "2018-09-30T00:00 2018-10-03T00:00 2018-10-07T00:00" },
        // generates weekly events (#247)
        { "FREQ=WEEKLY;UNTIL=20181130T225959Z", "2018-08-10T10:00",
            "2018-08-10T10:00 2018-08-17T10:00 2018-08-24T10:00 2018-08-31T10:00 2018-09-07T10:00 2018-09-14T10:00 "
            + "2018-09-21T10:00 2018-09-28T10:00 2018-10-05T10:00 2018-10-12T10:00 2018-10-19T10:00 2018-10-26T10:00 "
            + "2018-11-02T10:00 2018-11-09T10:00 2018-11-16T10:00 2018-11-23T10:00 2018-11-30T10:00" },
        // generates monthly (#233)
        { "FREQ=MONTHLY;UNTIL=20181008T053000Z", "2018-08-06T05:00",
            "2018-08-06T05:00 2018-09-06T05:00 2018-10-06T05:00" },
        // generates around dst (#249)
        { "FREQ=WEEKLY;COUNT=4;BYDAY=MO,WE,FR;WKST=SU", "2018-11-01T12:00",
            "2018-11-02T12:00 2018-11-05T12:00 2018-11-07T12:00 2018-11-09T12:00" },
    };

    [Theory, MemberData(nameof(DateutilVectors)), MemberData(nameof(RruleJsVectors))]
    public void Occurrences_ShouldGiveTheVectorsInstantsAndWriteItsRuleBack_WhenGivenItsRule(string rule, string start,
        string expected)
    {
        var first = Utc(start);
        var recurrence = Recurrence.Parse(rule);

        var occurrences = recurrence.Occurrences(first, TimeZoneInfo.Utc, first, DateTimeOffset.MaxValue);

        Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Utc),
            occurrences.Select(occurrence => occurrence.Start));
        // WKST=MO is the default, which ToString leaves out.
        Assert.Equal(rule.Replace(";WKST=MO", ""), recurrence.ToString());
    }

    private static DateTimeOffset Utc(string time) =>
        new(DateTime.ParseExact(time, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture), TimeSpan.Zero);
}
