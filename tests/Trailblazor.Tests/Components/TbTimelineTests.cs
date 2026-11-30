using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests.Components;

public class TbTimelineTests : BunitContext
{
    private static readonly DateTimeOffset Booked = new(2026, 3, 3, 9, 30, 0, TimeSpan.FromHours(-5));

    public TbTimelineTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldListTheEventsInOrder_WhenGivenEvents()
    {
        var cut = Render<TbTimeline>(parameters => parameters.Add(timeline => timeline.AriaLabel, "Trip history")
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Trip booked").Add(i => i.Time, Booked)
                .AddChildContent("Two seats on the ridge loop."))
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Gear packed")));

        var list = cut.Find("ol[data-part=timeline]");

        Assert.Equal(("list", "Trip history"), (list.GetAttribute("role"), list.GetAttribute("aria-label")));
        Assert.Equal(["Trip booked", "Gear packed"],
            cut.FindAll("[data-part=title]").Select(title => title.TextContent));
        Assert.Equal("Two seats on the ridge loop.", cut.Find("[data-part=content]").TextContent);
        Assert.All(cut.FindAll("[data-part=dot]"),
            dot => Assert.Equal("true", dot.ParentElement!.GetAttribute("aria-hidden")));
    }

    [Fact]
    public void Render_ShouldShowTheTimeInTheCurrentCultureForPeopleAndInIsoForMachines_WhenGivenATime()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        // Times show in the shared zone, so the test sets one with the booking's own offset.
        Services.Configure<TrailblazorOptions>(options => options.Times.TimeZone =
            TimeZoneInfo.CreateCustomTimeZone("Booking", TimeSpan.FromHours(-5), "Booking", "Booking"));
        try
        {
            var cut = Render<TbTimeline>(parameters => parameters
                .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Time, Booked))
                .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Time, Booked)
                    .Add(i => i.TimeFormat, "d. MMMM")));

            var times = cut.FindAll("time[data-part=time]");

            Assert.Equal("2026-03-03T09:30:00.000-05:00", times[0].GetAttribute("datetime"));
            Assert.Equal(["03.03.2026 09:30", "3. März"], times.Select(time => time.TextContent));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Render_ShouldColorTheDotAndShowItsIcon_WhenGivenAToneAndAnIcon()
    {
        var cut = Render<TbTimeline>(parameters => parameters.AddChildContent<TbTimelineItem>(item => item
            .Add(i => i.Title, "Trip booked").Add(i => i.Tone, Tone.Success).Add(i => i.Icon, BuiltInIcons.Check)
            .Add(i => i.Class, "booked").Add(i => i.Style, "color: teal").AddUnmatched("data-kind", "booking")));

        var item = cut.Find("li[data-part=timeline-item]");

        Assert.Equal(["tb-timeline__item", "tb-timeline__item--success", "tb-timeline__item--icon", "booked"],
            item.ClassList);
        Assert.Equal(("color: teal", "booking"), (item.GetAttribute("style"), item.GetAttribute("data-kind")));
        Assert.NotNull(cut.Find("[data-part=dot] svg"));
    }

    [Fact]
    public void Render_ShouldLeaveOutTheTimeAndTitle_WhenTheyAreNotGiven()
    {
        var cut = Render<TbTimeline>(parameters => parameters.AddChildContent<TbTimelineItem>(item => item
            .AddChildContent("Weather checked.")));

        Assert.Empty(cut.FindAll("[data-part=time], [data-part=title]"));
        Assert.Equal("Weather checked.", cut.Find("[data-part=content]").TextContent);
    }

    [Fact]
    public void Render_ShouldDrawAnEmptyNeutralDotAndNoListName_WhenNoToneIconOrLabelIsGiven()
    {
        var cut = Render<TbTimeline>(parameters => parameters.AddChildContent<TbTimelineItem>(item => item
            .Add(i => i.Title, "Weather checked")));

        Assert.Equal(["tb-timeline__item", "tb-timeline__item--neutral"], cut.Find("li").ClassList);
        Assert.Empty(cut.Find("[data-part=dot]").Children);
        Assert.False(cut.Find("ol").HasAttribute("aria-label"));
    }

    [Theory]
    [InlineData(TimelinePosition.End, false, "tb-timeline--end", null)]
    [InlineData(TimelinePosition.Start, false, "tb-timeline--start", null)]
    [InlineData(TimelinePosition.Alternate, true, "tb-timeline--alternate", "0")]
    public void Render_ShouldMarkTheListWithItsPositionAndRow_WhenGivenAPositionAndRow(TimelinePosition position,
        bool row, string modifier, string? tabIndex)
    {
        var cut = Render<TbTimeline>(parameters => parameters.Add(timeline => timeline.Position, position)
            .Add(timeline => timeline.Row, row)
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Ordered")));

        var list = cut.Find("ol");

        Assert.Equal(row ? ["tb-timeline", modifier, "tb-timeline--row"] : ["tb-timeline", modifier], list.ClassList);
        Assert.Equal(tabIndex, list.GetAttribute("tabindex"));
        Assert.Equal("list", list.GetAttribute("role"));
    }

    [Theory]
    [InlineData(TimelinePosition.End, false), InlineData(TimelinePosition.End, true)]
    [InlineData(TimelinePosition.Start, false), InlineData(TimelinePosition.Start, true)]
    [InlineData(TimelinePosition.Alternate, false), InlineData(TimelinePosition.Alternate, true)]
    public void Render_ShouldMoveTheTimeAboveTheOppositeContent_WhenGivenOppositeContentAndATime(
        TimelinePosition position, bool row)
    {
        var cut = Render<TbTimeline>(parameters => parameters.Add(timeline => timeline.Position, position)
            .Add(timeline => timeline.Row, row)
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Left the trailhead")
                .Add(i => i.Time, Booked).Add(i => i.Opposite, "<span>1,200 m</span>").AddChildContent("Clear skies."))
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Reached the lake")
                .Add(i => i.Time, Booked)));

        var items = cut.FindAll("li");
        var opposite = items[0].QuerySelector("[data-part=opposite]")!;

        Assert.Equal(["tb-timeline__marker", "tb-timeline__opposite", "tb-timeline__body"],
            items[0].Children.Select(part => part.ClassName));
        Assert.Equal(["TIME", "SPAN"], opposite.Children.Select(part => part.TagName));
        Assert.Equal("1,200 m", opposite.Children[1].TextContent);
        Assert.Null(items[0].QuerySelector(".tb-timeline__body time"));
        Assert.Null(items[1].QuerySelector("[data-part=opposite]"));
        Assert.NotNull(items[1].QuerySelector(".tb-timeline__body > time[data-part=time]"));
    }

    [Fact]
    public void Render_ShouldShowOnlyTheOppositeContent_WhenGivenOppositeContentWithoutATime()
    {
        var cut = Render<TbTimeline>(parameters => parameters.AddChildContent<TbTimelineItem>(item => item
            .Add(i => i.Title, "Summit").Add(i => i.Opposite, "2,410 m")));

        Assert.Equal("2,410 m", cut.Find("[data-part=opposite]").TextContent);
        Assert.Empty(cut.FindAll("time"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMarkTheListReversedAndKeepTheGivenOrder_WhenGivenReverse(bool reverse)
    {
        var cut = Render<TbTimeline>(parameters => parameters.Add(timeline => timeline.Reverse, reverse)
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Campsite booked"))
            .AddChildContent<TbTimelineItem>(item => item.Add(i => i.Title, "Trip created")));

        var list = cut.Find("ol");

        Assert.Equal(reverse, list.HasAttribute("reversed"));
        Assert.Equal(["Campsite booked", "Trip created"],
            cut.FindAll("[data-part=title]").Select(title => title.TextContent));
    }
}
