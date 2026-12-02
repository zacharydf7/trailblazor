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

public class TbMultiCalendarTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateOnly June3 = new(2026, 6, 3);
    private static readonly DateOnly June10 = new(2026, 6, 10);
    private readonly List<IReadOnlyList<DateOnly>> _changes = [];

    public TbMultiCalendarTests()
    {
        Services.AddSingleton<TimeProvider>(
            new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)));
        this.AddTrailblazor();
        var module = JSInterop.SetupModule("./_content/Trailblazor/calendar.js");
        module.SetupModule("createCalendar", _ => true).Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Render_ShouldMarkEachChosenDaySelected_WhenGivenDates()
    {
        var cut = RenderCalendar([June10, June3]);

        Assert.Equal(["2026-06-03", "2026-06-10"],
            cut.FindAll("td[aria-selected=true] [data-date]").Select(day => day.GetAttribute("data-date")));
        Assert.Equal("Wednesday, June 10, 2026, selected", Day(cut, "2026-06-10").GetAttribute("aria-label"));
        Assert.Contains("tb-calendar__cell--selected", Day(cut, "2026-06-03").ClassList);
        var grid = cut.Find("[role=grid]");
        Assert.Equal(("true", "multiple"),
            (grid.GetAttribute("aria-multiselectable"), grid.GetAttribute("data-selection")));
    }

    [Fact]
    public async Task Click_ShouldAddTheDayAndThenTakeItOut_WhenPickedTwice()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCalendar([June3]);

        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());
        var added = announcer.Find("[role=status]").TextContent.Trim();
        await Day(cut, "2026-06-03").ClickAsync(new MouseEventArgs());

        Assert.Equal([[June3, new DateOnly(2026, 6, 12)], [new DateOnly(2026, 6, 12)]], _changes);
        Assert.Equal("Friday, June 12, 2026 added", added);
        Assert.Contains("Wednesday, June 3, 2026 removed", announcer.Find("[role=status]").TextContent);
        Assert.Null(Day(cut, "2026-06-03").ParentElement!.GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task Click_ShouldTurnOffTheOtherDaysAndSaySo_WhenMaxSelectedIsReached()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCalendar([June3], parameters => parameters.Add(calendar => calendar.MaxSelected, 2));

        await Day(cut, "2026-06-10").ClickAsync(new MouseEventArgs());
        await Day(cut, "2026-06-12").ClickAsync(new MouseEventArgs());

        Assert.Single(_changes);
        Assert.Contains("Wednesday, June 10, 2026 added You can choose up to 2.",
            announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
        Assert.Equal("true", Day(cut, "2026-06-12").GetAttribute("aria-disabled"));
        Assert.Null(Day(cut, "2026-06-10").GetAttribute("aria-disabled"));
        await Day(cut, "2026-06-10").ClickAsync(new MouseEventArgs());
        Assert.Null(Day(cut, "2026-06-12").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task Click_ShouldLeaveTheDatesAlone_WhenADisabledDayIsPicked()
    {
        var cut = RenderCalendar([June3], parameters => parameters
            .Add(calendar => calendar.IsDateDisabled, date => date.DayOfWeek == DayOfWeek.Sunday));

        await Day(cut, "2026-06-14").ClickAsync(new MouseEventArgs());

        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Click_ShouldTakeOutADateWithATimeOfDay_WhenItsDayIsPickedAgain()
    {
        var changes = new List<IReadOnlyList<DateTime>>();
        var cut = Render<TbMultiCalendar<DateTime>>(parameters => parameters
            .Add(calendar => calendar.Value, [new DateTime(2026, 6, 3, 8, 30, 0)])
            .Add(calendar => calendar.Culture, English)
            .Add(calendar => calendar.ValueChanged, (IReadOnlyList<DateTime> dates) => changes.Add(dates)));

        await cut.Find("[data-date='2026-06-05']").ClickAsync(new MouseEventArgs());
        await cut.Find("[data-date='2026-06-03']").ClickAsync(new MouseEventArgs());

        Assert.Equal([[new DateTime(2026, 6, 3, 8, 30, 0), new DateTime(2026, 6, 5)], [new DateTime(2026, 6, 5)]],
            changes);
    }

    [Fact]
    public void Value_ShouldLeaveTheMonthAlone_WhenTheParentGivesTheSameDatesInAnotherOrder()
    {
        var cut = RenderCalendar([June3, new DateOnly(2026, 8, 1)]);
        cut.Find("[data-part=next]").Click();

        cut.Render(parameters => parameters.Add(calendar => calendar.Value, [new DateOnly(2026, 8, 1), June3]));

        Assert.Equal("July 2026", cut.Find("[data-part=title]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldListTheDatesAndPostThemUnchanged_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", false));
        var model = new Volunteer { Days = [June10, June3] };
        var cut = Render<TbMultiCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Days")
            .Add(calendar => calendar.Culture, English).Add(calendar => calendar.Value, model.Days)
            .Add(calendar => calendar.ValueExpression, () => model.Days));

        Assert.Equal(["2026-06-10", "2026-06-03"],
            cut.FindAll("input[type=hidden][name='model.Days']").Select(input => input.GetAttribute("value")));
        var box = cut.Find("input[data-part=input]");
        Assert.Equal(("6/10/2026, 6/3/2026", true), (box.GetAttribute("value"), box.HasAttribute("readonly")));
        Assert.Equal(box.Id, cut.Find("label").GetAttribute("for"));
        Assert.Empty(cut.FindAll("[role=grid]"));

        // A name given through InputAttributes posts the dates, never the box's text.
        var named = Render<TbMultiCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Days")
            .Add(calendar => calendar.Value, model.Days)
            .Add(calendar => calendar.InputAttributes, new Dictionary<string, object> { ["name"] = "days" }));
        Assert.Equal(2, named.FindAll("input[type=hidden][name=days]").Count);
        Assert.True(string.IsNullOrEmpty(named.Find("input[data-part=input]").GetAttribute("name")));
    }

    [Fact]
    public async Task ChooseAsync_ShouldAddAndUnchooseAsyncTakeOut_WhenUsedFromTheTestingDriver()
    {
        var cut = RenderCalendar([June3]);
        var calendar = cut.Tb().Calendar("Volunteer days");

        await calendar.ChooseAsync(new DateOnly(2027, 2, 14));
        await calendar.ChooseAsync(June3);
        await calendar.UnchooseAsync(June3);
        await calendar.UnchooseAsync(June10);

        Assert.Equal([[June3, new DateOnly(2027, 2, 14)], [new DateOnly(2027, 2, 14)]], _changes);
        await Assert.ThrowsAsync<InvalidOperationException>(() => calendar.ChooseAsync(June3, June10));
    }

    [Fact]
    public void Render_ShouldThrow_WhenMaxSelectedIsBelowOne()
    {
        var thrown = Assert.Throws<InvalidOperationException>(
            () => RenderCalendar([], parameters => parameters.Add(calendar => calendar.MaxSelected, 0)));

        Assert.Equal("TbMultiCalendar's MaxSelected must be at least 1.", thrown.Message);
    }

    [Fact]
    public async Task Required_ShouldShowItsMessage_WhenNoDateIsChosen()
    {
        var model = new Volunteer();
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.Model, model)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<TbMultiCalendar<DateOnly>>(0);
                builder.AddAttribute(1, nameof(TbMultiCalendar<DateOnly>.Label), "Volunteer days");
                builder.AddAttribute(2, nameof(TbMultiCalendar<DateOnly>.Required), true);
                builder.AddAttribute(3, nameof(TbMultiCalendar<DateOnly>.Culture), English);
                builder.AddAttribute(4, nameof(TbMultiCalendar<DateOnly>.Value), model.Days);
                builder.AddAttribute(5, nameof(TbMultiCalendar<DateOnly>.ValueChanged),
                    EventCallback.Factory.Create<IReadOnlyList<DateOnly>>(this, days => model.Days = days));
                builder.AddAttribute(6, nameof(TbMultiCalendar<DateOnly>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<IReadOnlyList<DateOnly>>>)(() => model.Days));
                builder.CloseComponent();
            })));

        cut.Find("form").Submit();
        var message = cut.Find("[data-part=error]").TextContent.Trim();
        await cut.Tb().Calendar("Volunteer days").ChooseAsync(June10);

        Assert.Equal("Volunteer days is required.", message);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal([June10], model.Days);
    }

    [Fact]
    public async Task Reset_ShouldBringBackTheDatesItStartedWith_WhenTheFormResets()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbMultiCalendar<DateOnly>>(0);
            builder.AddAttribute(1, nameof(TbMultiCalendar<DateOnly>.Label), "Volunteer days");
            builder.AddAttribute(2, nameof(TbMultiCalendar<DateOnly>.Culture), English);
            builder.AddAttribute(3, nameof(TbMultiCalendar<DateOnly>.Value), (IReadOnlyList<DateOnly>)[June3]);
            builder.CloseComponent();
        })));
        await cut.Find("[data-date='2026-06-10']").ClickAsync(new MouseEventArgs());
        await cut.Find("[data-date='2026-06-03']").ClickAsync(new MouseEventArgs());

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal(["2026-06-03"],
            cut.FindAll("td[aria-selected=true] [data-date]").Select(day => day.GetAttribute("data-date")));
    }

    [Fact]
    public void FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet()
    {
        var cut = RenderCalendar([June3], parameters => parameters.Add(calendar => calendar.FirstDayOfWeek,
            DayOfWeek.Monday));

        Assert.Equal("Monday", cut.FindAll("[role=grid] thead th")[0].GetAttribute("abbr"));
        Assert.Equal("2026-06-01", cut.Find("[role=grid] tbody [data-part=day]").GetAttribute("data-date"));
    }

    private static IElement Day(IRenderedComponent<TbMultiCalendar<DateOnly>> cut, string date) =>
        cut.Find($"[role=grid] [data-date='{date}']");

    private IRenderedComponent<TbMultiCalendar<DateOnly>> RenderCalendar(IReadOnlyList<DateOnly> value,
        Action<ComponentParameterCollectionBuilder<TbMultiCalendar<DateOnly>>>? configure = null) =>
        Render<TbMultiCalendar<DateOnly>>(parameters =>
        {
            parameters.Add(calendar => calendar.Value, value).Add(calendar => calendar.Label, "Volunteer days")
                .Add(calendar => calendar.Culture, English)
                .Add(calendar => calendar.ValueChanged, (IReadOnlyList<DateOnly> dates) => _changes.Add(dates));
            configure?.Invoke(parameters);
        });

    private sealed class Volunteer
    {
        public IReadOnlyList<DateOnly> Days { get; set; } = [];
    }
}
