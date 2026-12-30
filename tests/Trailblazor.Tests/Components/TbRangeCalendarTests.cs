using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbRangeCalendarTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateRange<DateOnly> June3To6 = new(new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 6));
    private readonly List<DateRange<DateOnly>> _changes = [];
    private readonly BunitJSModuleInterop _module;

    public TbRangeCalendarTests()
    {
        Services.AddSingleton<TimeProvider>(
            new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)));
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/calendar.js");
        _module.SetupModule("createCalendar", _ => true).Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(3, 5, null)]
    [InlineData(1, 5, "6/1/2026 can't be chosen.")]
    [InlineData(3, 30, "6/30/2026 can't be chosen.")]
    [InlineData(3, 3, "The range must be at least 2 days long.")]
    [InlineData(5, 3, "The end date is before the start date.")]
    public async Task Submit_ShouldRefuseARangeThatCantBeChosen_WhenTheAppSetIt(int start, int end, string? message)
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .AddChildContent<TbRangeCalendar<DateOnly>>(field => field.Add(calendar => calendar.Label, "Hike dates")
                .Add(calendar => calendar.Culture, English).Add(calendar => calendar.MinDays, 2)
                .Add(calendar => calendar.Value, new(new DateOnly(2026, 6, start), new DateOnly(2026, 6, end)))
                .Add(calendar => calendar.Min, new DateOnly(2026, 6, 2))
                .Add(calendar => calendar.Max, new DateOnly(2026, 6, 20))));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(message, cut.FindAll("[data-part=error]").SingleOrDefault()?.TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldMarkTheEndsAndTheDaysBetween_WhenGivenARange()
    {
        var cut = RenderCalendar(June3To6);

        Assert.Equal(["2026-06-03", "2026-06-04", "2026-06-05", "2026-06-06"],
            cut.FindAll("td[aria-selected=true] [data-date]").Select(day => day.GetAttribute("data-date")));
        Assert.Equal("Wednesday, June 3, 2026, Start date", Day(cut, "2026-06-03").GetAttribute("aria-label"));
        Assert.Equal("Thursday, June 4, 2026, in range", Day(cut, "2026-06-04").GetAttribute("aria-label"));
        Assert.Equal("Saturday, June 6, 2026, End date", Day(cut, "2026-06-06").GetAttribute("aria-label"));
        Assert.Equal("Sunday, June 7, 2026", Day(cut, "2026-06-07").GetAttribute("aria-label"));
        Assert.Contains("tb-calendar__cell--start", Day(cut, "2026-06-03").ClassList);
        Assert.Contains("tb-calendar__cell--in-range", Day(cut, "2026-06-05").ClassList);
        Assert.Contains("tb-calendar__cell--end", Day(cut, "2026-06-06").ClassList);
        var grid = cut.Find("[role=grid]");
        Assert.Equal(("true", "range"),
            (grid.GetAttribute("aria-multiselectable"), grid.GetAttribute("data-selection")));
    }

    [Fact]
    public async Task Click_ShouldSetTheRangeOnlyOnceTheEndIsPicked_WhenTwoDaysArePicked()
    {
        var cut = RenderCalendar(June3To6);

        await Day(cut, "2026-06-10").ClickAsync(new MouseEventArgs());
        Assert.Empty(_changes);
        Assert.Equal("2026-06-10", cut.Find("[role=grid]").GetAttribute("data-anchor"));
        Assert.Equal(["2026-06-10"], cut.FindAll("td[aria-selected=true] [data-date]")
            .Select(day => day.GetAttribute("data-date")));
        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());

        Assert.Equal([new(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12))], _changes);
        Assert.Null(cut.Find("[role=grid]").GetAttribute("data-anchor"));
        Assert.Equal("Friday, June 12, 2026, End date", Day(cut, "2026-06-12").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Click_ShouldStartTheRangeAgain_WhenTheSecondDayComesBeforeTheFirst()
    {
        var cut = RenderCalendar(default);

        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        await Day(cut, "2026-06-05").ClickAsync(new MouseEventArgs());
        Assert.Equal("2026-06-05", cut.Find("[role=grid]").GetAttribute("data-anchor"));
        await Day(cut, "2026-06-08").ClickAsync(new MouseEventArgs());

        Assert.Equal([new(new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 8))], _changes);
    }

    [Fact]
    public async Task Click_ShouldChooseOneDay_WhenTheStartIsPickedAgain()
    {
        var cut = RenderCalendar(default);

        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());

        Assert.Equal([new(new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 12))], _changes);
    }

    [Fact]
    public async Task TelemetryName_ShouldCountOneChange_WhenTheStartAndThenTheEndArePicked()
    {
        var telemetry = this.CollectTelemetry();
        var cut = RenderCalendar(default, parameters => parameters.Add(calendar => calendar.TelemetryName, "stay"));

        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        var afterStart = telemetry.Used("stay").Count;
        await Day(cut, "2026-06-15").ClickAsync(new MouseEventArgs());

        Assert.Equal(0, afterStart);
        Assert.Equal("change", Assert.Single(telemetry.Used("stay")).Action);
    }

    [Fact]
    public async Task Click_ShouldAnnounceTheEndPromptAndThenTheRange_WhenTheStartAndEndArePicked()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCalendar(default);

        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        Assert.Equal("Now choose the end date.", announcer.Find("[role=status]").TextContent.Trim());
        await Day(cut, "2026-06-15").ClickAsync(new MouseEventArgs());

        Assert.Contains("Friday, June 12, 2026 to Monday, June 15, 2026", announcer.Find("[role=status]").TextContent);
    }

    [Fact]
    public async Task Click_ShouldOfferOnlyEndsThatFitTheLength_WhenMinDaysAndMaxDaysAreSet()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCalendar(default, parameters => parameters.Add(calendar => calendar.MinDays, 3)
            .Add(calendar => calendar.MaxDays, 7));

        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        await Day(cut, "2026-06-13").ClickAsync(new MouseEventArgs());
        var offered = new[] { "2026-06-11", "2026-06-12", "2026-06-13", "2026-06-14", "2026-06-18", "2026-06-19" }
            .Select(date => Day(cut, date).GetAttribute("aria-disabled")).ToList();
        await Day(cut, "2026-06-14").ClickAsync(new MouseEventArgs());

        Assert.Equal([null, null, "true", null, null, "true"], offered);
        Assert.Contains("Now choose the end date. The range must be at least 3 days long. The range must be at most 7 "
            + "days long.", announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
        Assert.Equal([new(new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 14))], _changes);
    }

    [Fact]
    public async Task Click_ShouldLeaveTheRangeAlone_WhenADisabledDayIsPicked()
    {
        var cut = RenderCalendar(June3To6, parameters => parameters
            .Add(calendar => calendar.IsDateDisabled, date => date.DayOfWeek == DayOfWeek.Sunday));

        await Day(cut, "2026-06-14").ClickAsync(new MouseEventArgs());

        Assert.Null(cut.Find("[role=grid]").GetAttribute("data-anchor"));
        Assert.Equal("true", Day(cut, "2026-06-14").GetAttribute("aria-disabled"));
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Pick_ShouldSetTheRange_WhenTheBrowserAsksForTheKeysPicks()
    {
        var cut = RenderCalendar(default);
        var events =
            (DotNetObjectReference<CalendarEvents>)_module.Invocations["createCalendar"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => events.Value.OnPick(new DateOnly(2026, 6, 29)));
        await cut.InvokeAsync(() => events.Value.OnPick(new DateOnly(2026, 7, 2)));

        Assert.Equal([new(new DateOnly(2026, 6, 29), new DateOnly(2026, 7, 2))], _changes);
        Assert.Equal("July 2026", cut.Find("[data-part=title]").TextContent.Trim());
    }

    [Fact]
    public async Task Value_ShouldDropAStartWaitingForItsEnd_WhenTheParentSetsANewRange()
    {
        var cut = RenderCalendar(June3To6);
        await Day(cut, "2026-06-10").ClickAsync(new MouseEventArgs());

        cut.Render(parameters => parameters.Add(calendar => calendar.Value,
            new DateRange<DateOnly>(new DateOnly(2026, 6, 20), new DateOnly(2026, 6, 22))));

        Assert.Null(cut.Find("[role=grid]").GetAttribute("data-anchor"));
        Assert.Equal("Saturday, June 20, 2026, Start date", Day(cut, "2026-06-20").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Click_ShouldKeepAnEndsTimeOfDay_WhenThatEndIsPickedAgain()
    {
        var changes = new List<DateRange<DateTime>>();
        var cut = Render<TbRangeCalendar<DateTime>>(parameters => parameters
            .Add(calendar => calendar.Value, new DateRange<DateTime>(new DateTime(2026, 6, 3, 8, 30, 0),
                new DateTime(2026, 6, 6, 17, 0, 0)))
            .Add(calendar => calendar.Culture, English)
            .Add(calendar => calendar.ValueChanged, (DateRange<DateTime> range) => changes.Add(range)));

        await cut.Find("[data-date='2026-06-03']").ClickAsync(new MouseEventArgs());
        await cut.Find("[data-date='2026-06-09']").ClickAsync(new MouseEventArgs());

        Assert.Equal([new(new DateTime(2026, 6, 3, 8, 30, 0), new DateTime(2026, 6, 9))], changes);
    }

    [Fact]
    public void Months_ShouldMarkEachMonthTheRangeSpans_WhenShown()
    {
        var cut = RenderCalendar(new(new DateOnly(2026, 5, 28), new DateOnly(2026, 7, 2)));

        cut.Find("[data-part=title]").Click();

        Assert.Equal(["2026-05-01", "2026-06-01", "2026-07-01"],
            cut.FindAll("td[aria-selected=true] [data-date]").Select(month => month.GetAttribute("data-date")));
    }

    [Fact]
    public async Task Required_ShouldShowItsMessage_WhenTheRangeHasNoEnd()
    {
        var model = new Stay();
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.Model, model)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<TbRangeCalendar<DateOnly>>(0);
                builder.AddAttribute(1, nameof(TbRangeCalendar<DateOnly>.Label), "Stay");
                builder.AddAttribute(2, nameof(TbRangeCalendar<DateOnly>.Required), true);
                builder.AddAttribute(3, nameof(TbRangeCalendar<DateOnly>.Culture), English);
                builder.AddAttribute(4, nameof(TbRangeCalendar<DateOnly>.Value), model.Dates);
                builder.AddAttribute(5, nameof(TbRangeCalendar<DateOnly>.ValueChanged),
                    EventCallback.Factory.Create<DateRange<DateOnly>>(this, range => model.Dates = range));
                builder.AddAttribute(6, nameof(TbRangeCalendar<DateOnly>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<DateRange<DateOnly>>>)(() => model.Dates));
                builder.CloseComponent();
            })));

        cut.Find("form").Submit();
        var message = cut.Find("[data-part=error]").TextContent.Trim();
        await cut.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 5));

        Assert.Equal("Stay is required.", message);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal(new(new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 5)), model.Dates);
    }

    [Fact]
    public void Render_ShouldShowTwoDateBoxesThatPostEachEnd_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", false));
        var model = new Stay { Dates = June3To6 };
        var cut = Render<TbRangeCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Stay")
            .Add(calendar => calendar.Value, model.Dates)
            .Add(calendar => calendar.ValueExpression, () => model.Dates));

        var boxes = cut.FindAll("input[type=date]");
        Assert.Equal(["model.Dates.Start", "model.Dates.End"], boxes.Select(box => box.GetAttribute("name")));
        Assert.Equal(["2026-06-03", "2026-06-06"], boxes.Select(box => box.GetAttribute("value")));
        Assert.Equal(["Stay Start date", "Stay End date"], boxes.Select(box => string.Join(" ", box
            .GetAttribute("aria-labelledby")!.Split(' ').Select(id => cut.Find($"[id='{id}']").TextContent.Trim()))));
        Assert.Empty(cut.FindAll("[role=grid]"));
    }

    [Fact]
    public void Render_ShouldNameItsDateBoxesFromItsId_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", false));

        var cut = Render<TbRangeCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Stay")
            .AddUnmatched("id", "stay"));

        Assert.Equal("stay", cut.Find(".tb-calendar").Id);
        Assert.Equal(["stay-start", "stay-end"], cut.FindAll("input[type=date]").Select(box => box.Id));
        Assert.Equal("stay-start", cut.Find("label").GetAttribute("for"));
    }

    [Fact]
    public async Task ChooseAsync_ShouldPickTheStartAndEndThroughTheViews_WhenUsedFromTheTestingDriver()
    {
        var cut = RenderCalendar(June3To6);

        await cut.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2027, 12, 30), new DateOnly(2028, 1, 2));

        Assert.Equal([new(new DateOnly(2027, 12, 30), new DateOnly(2028, 1, 2))], _changes);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2028, 1, 5)));
    }

    [Fact]
    public async Task ChooseAsync_ShouldThrow_WhenMinDaysRulesOutAOneDayRange()
    {
        var cut = RenderCalendar(default, parameters => parameters.Add(calendar => calendar.MinDays, 2));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 12)));

        Assert.Equal("The calendar can't choose 2026-06-12.", thrown.Message);
        Assert.Empty(_changes);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 0)]
    [InlineData(5, 4)]
    public void Render_ShouldThrow_WhenTheLengthLimitsDontFit(int? minDays, int? maxDays)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => RenderCalendar(default, parameters => parameters
            .Add(calendar => calendar.MinDays, minDays).Add(calendar => calendar.MaxDays, maxDays)));

        Assert.StartsWith("TbRangeCalendar's MinDays and MaxDays", thrown.Message);
    }

    [Fact]
    public async Task Escape_ShouldDropTheWaitingStartAndSaySo_WhenTheBrowserReportsIt()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCalendar(June3To6);
        var events =
            (DotNetObjectReference<CalendarEvents>)_module.Invocations["createCalendar"].Single().Arguments[1]!;
        await Day(cut, "2026-06-10").ClickAsync(new MouseEventArgs());

        await cut.InvokeAsync(() => events.Value.OnCancelRange());

        Assert.Null(cut.Find("[role=grid]").GetAttribute("data-anchor"));
        Assert.Equal(["2026-06-03", "2026-06-04", "2026-06-05", "2026-06-06"],
            cut.FindAll("td[aria-selected=true] [data-date]").Select(day => day.GetAttribute("data-date")));
        Assert.Contains("New range canceled.", announcer.Find("[role=status]").TextContent);
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Reset_ShouldDropAStartWaitingForItsEnd_WhenTheFormResets()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbRangeCalendar<DateOnly>>(0);
            builder.AddAttribute(1, nameof(TbRangeCalendar<DateOnly>.Label), "Stay");
            builder.AddAttribute(2, nameof(TbRangeCalendar<DateOnly>.Culture), English);
            builder.AddAttribute(3, nameof(TbRangeCalendar<DateOnly>.Value), June3To6);
            builder.CloseComponent();
        })));
        await cut.Find("[data-date='2026-06-10']").ClickAsync(new MouseEventArgs());

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Null(cut.Find("[role=grid]").GetAttribute("data-anchor"));
        Assert.Equal("Wednesday, June 3, 2026, Start date",
            cut.Find("[data-date='2026-06-03']").GetAttribute("aria-label"));
    }

    [Fact]
    public void DayTemplate_ShouldDescribeTheDayAndKeepItsRangeName_WhenGiven()
    {
        var cut = RenderCalendar(June3To6, parameters => parameters.Add(calendar => calendar.DayTemplate,
            date => builder => builder.AddContent(0, date.Day == 4 ? "Full" : null)));

        var day = Day(cut, "2026-06-04");
        Assert.Equal("Full", cut.Find($"[id='{day.GetAttribute("aria-describedby")}']").TextContent.Trim());
        Assert.Equal("Thursday, June 4, 2026, in range", day.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task MonthChanged_ShouldReportEachMonthShown_WhenTheUserPagesWhileTheEndWaits()
    {
        var months = new List<DateOnly?>();
        var cut = RenderCalendar(June3To6,
            parameters => parameters.Add(calendar => calendar.MonthChanged, (DateOnly? month) => months.Add(month)));

        await Day(cut, "2026-06-10").ClickAsync(new MouseEventArgs());
        await cut.Find("[data-part=next]").ClickAsync(new MouseEventArgs());
        await Day(cut, "2026-07-02").ClickAsync(new MouseEventArgs());

        Assert.Equal([new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1)], months);
        Assert.Equal([new(new DateOnly(2026, 6, 10), new DateOnly(2026, 7, 2))], _changes);
    }

    private static IElement Day(IRenderedComponent<TbRangeCalendar<DateOnly>> cut, string date) =>
        cut.Find($"[role=grid] [data-date='{date}']");

    private IRenderedComponent<TbRangeCalendar<DateOnly>> RenderCalendar(DateRange<DateOnly> value,
        Action<ComponentParameterCollectionBuilder<TbRangeCalendar<DateOnly>>>? configure = null) =>
        Render<TbRangeCalendar<DateOnly>>(parameters =>
        {
            parameters.Add(calendar => calendar.Value, value).Add(calendar => calendar.Label, "Stay")
                .Add(calendar => calendar.Culture, English)
                .Add(calendar => calendar.ValueChanged, (DateRange<DateOnly> range) => _changes.Add(range));
            configure?.Invoke(parameters);
        });

    private sealed class Stay
    {
        public DateRange<DateOnly> Dates { get; set; }
    }
}
