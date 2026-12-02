using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs;

public class CalendarExampleTests : DocsTest
{
    [Fact]
    public void PickExample_ShouldHoldTheMonthsFirstDay_WhenAMonthIsPicked()
    {
        var cut = Render<CalendarPickExample>();

        cut.FindAll("[data-part=month]")[2].Click();

        Assert.Matches(@"Report month value: \d{4}-03-01", cut.Find("output").TextContent);
    }

    [Fact]
    public void WeekNumbersExample_ShouldNumberTheWeeksByIso8601_WhenRendered()
    {
        var cut = Render<CalendarWeekNumbersExample>();

        var grids = cut.FindAll("[role=grid]");

        Assert.Equal(["53", "1", "2", "3", "4"],
            grids[0].QuerySelectorAll("[data-part=week]").Select(week => week.TextContent.Trim()));
        Assert.Equal(["23", "24", "25", "26", "27"],
            grids[1].QuerySelectorAll("[data-part=week]").Select(week => week.TextContent.Trim()));
    }

    [Fact]
    public async Task RangeExample_ShouldSayTheStaysLength_WhenAStartAndEndArePicked()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var cut = Render<CalendarRangeExample>();

        await cut.Tb().Calendar("Cabin stay").ChooseAsync(today.AddDays(1), today.AddDays(3));

        Assert.StartsWith("3 days, from", cut.Find("output").TextContent.Trim());
    }

    [Fact]
    public async Task MultipleExample_ShouldTurnOffTheOtherDays_WhenThreeDaysAreChosen()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var cut = Render<CalendarMultipleExample>();
        var calendar = cut.Tb().Calendar("Volunteer days");

        foreach (var day in new[] { 1, 2, 3 })
        {
            await calendar.ChooseAsync(today.AddDays(day));
        }

        Assert.Equal(3, cut.Find("output").TextContent.Split(';').Length);
        await Assert.ThrowsAsync<InvalidOperationException>(() => calendar.ChooseAsync(today.AddDays(4)));
    }
}
