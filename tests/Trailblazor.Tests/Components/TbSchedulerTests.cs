using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public sealed class TbSchedulerTests : BunitContext
{
    // New York's clocks went forward from 2:00 to 3:00 on Sunday, March 8, 2026, and back on Sunday, November 1.
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly DateOnly Tuesday = new(2026, 3, 10);
    // Tuesday, March 10, 2026, 10:00 in New York.
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 10, 14, 0, 0, TimeSpan.Zero));

    public TbSchedulerTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
    }

    public sealed record Booking(string Title, DateTimeOffset Start, DateTimeOffset End, bool AllDay = false);

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    // A time in New York in March after its clocks went forward.
    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 3, day, hour, minute, 0, TimeSpan.FromHours(-4));

    private IRenderedComponent<TbScheduler<Booking>> RenderScheduler(IEnumerable<Booking>? items = null,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null) =>
        Render<TbScheduler<Booking>>(parameters =>
        {
            parameters.Add(scheduler => scheduler.AriaLabel, "Room bookings")
                .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
                .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
                .Add(scheduler => scheduler.ItemText, booking => booking.Title)
                .Add(scheduler => scheduler.ItemAllDay, booking => booking.AllDay)
                .Add(scheduler => scheduler.TimeZone, NewYork);
            if (items is not null)
            {
                parameters.Add(scheduler => scheduler.Items, items);
            }

            configure?.Invoke(parameters);
        });

    private static string[] Days(IRenderedComponent<IComponent> cut) =>
        [.. cut.FindAll("[role=columnheader][data-date]").Select(header => header.GetAttribute("data-date")!)];

    private static AngleSharp.Dom.IElement Slot(IRenderedComponent<IComponent> cut, string date, int slot) =>
        cut.Find($"[role=gridcell][data-date='{date}'][data-slot='{slot}']");

    // A cell is named by its content, which starts with hidden text for its day and times.
    private static string NameOf(AngleSharp.Dom.IElement cell) =>
        Plain(cell.QuerySelector(".tb-visually-hidden")!.TextContent);

    // ICU on Linux writes a narrow no-break space before AM and PM.
    private static string Plain(string? text) => text?.Replace('\u202F', ' ') ?? "";

    // What the scheduler handed its script, which calls it back as the keys and the pointer select and move.
    private SchedulerEvents Script() => JSInterop.Invocations["attachScheduler"].Select(call => call.Arguments[1])
        .OfType<DotNetObjectReference<SchedulerEvents>>().Last().Value;

    [Fact]
    public void Render_ShouldShowTheWeekFromTheCulturesFirstDayWithTodayMarked_WhenTheViewIsWeek()
    {
        var cut = RenderScheduler();

        Assert.Equal(["2026-03-08", "2026-03-09", "2026-03-10", "2026-03-11", "2026-03-12", "2026-03-13", "2026-03-14"],
            Days(cut));
        Assert.Equal("2026-03-10", cut.Find("[aria-current=date]").GetAttribute("data-date"));
        Assert.Equal("March 2026", cut.Find("[data-part=title]").TextContent);
        Assert.Equal("Sunday, March 8, 2026 to Saturday, March 14, 2026",
            cut.Find("[role=grid]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldMirrorThePreviousAndNextChevrons_WhenCalled()
    {
        var cut = RenderScheduler();

        Assert.All((string[])["previous", "next"],
            part => Assert.Contains("tb-icon--mirrored", cut.Find($"[data-part={part}] .tb-icon").ClassList));
    }

    [Fact]
    public void Render_ShouldShowMondayToFriday_WhenTheViewIsWorkWeek()
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.View,
            SchedulerView.WorkWeek));

        Assert.Equal(["2026-03-09", "2026-03-10", "2026-03-11", "2026-03-12", "2026-03-13"], Days(cut));
    }

    [Fact]
    public void WorkDays_ShouldBeTheDaysOfTheWorkWeek_WhenGiven()
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.View,
            SchedulerView.WorkWeek).Add(scheduler => scheduler.WorkDays, [DayOfWeek.Thursday, DayOfWeek.Sunday]));

        Assert.Equal(["2026-03-08", "2026-03-12"], Days(cut));
        Assert.Equal("4 0", cut.Find("[role=grid]").GetAttribute("data-work-days"));
    }

    // The slots a day shows, by their row's time of day in half hours.
    private static IEnumerable<int> ShownSlots(IRenderedComponent<IComponent> cut) =>
        cut.FindAll("[role=row][data-row-slot]").Select(row => int.Parse(row.GetAttribute("data-row-slot")!,
            CultureInfo.InvariantCulture));

    [Theory]
    [InlineData(9, 16, 16, 35)]
    [InlineData(6, 16, 12, 35)]
    [InlineData(9, 19, 16, 37)]
    public void DayStartAndDayEnd_ShouldLeaveOutTheOtherHoursUnlessAnEventNeedsThem_WhenGiven(int start, int end,
        int first, int last)
    {
        var cut = RenderScheduler([new("Talk", At(10, start), At(10, end))], ShortDay);

        Assert.Equal(Enumerable.Range(first, last - first + 1), ShownSlots(cut));
        Assert.Equal((last - first + 3).ToString(CultureInfo.InvariantCulture),
            cut.Find("[role=grid]").GetAttribute("aria-rowcount"));
        Assert.Equal("3", cut.Find("[data-row-slot]").GetAttribute("aria-rowindex"));
    }

    private static void ShortDay(ComponentParameterCollectionBuilder<TbScheduler<Booking>> parameters) => parameters
        .Add(scheduler => scheduler.DayStart, new TimeOnly(8, 0)).Add(scheduler => scheduler.DayEnd, new TimeOnly(18, 0));

    [Fact]
    public void Render_ShouldGiveTheTabStopToTheFirstSlotShown_WhenTheWorkingDayStartsBeforeIt()
    {
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.DayStart, new TimeOnly(10, 0)));

        Assert.Equal("20", Assert.Single(cut.FindAll("[role=gridcell][tabindex='0']")).GetAttribute("data-slot"));
        Assert.Equal(47, ShownSlots(cut).Last());
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheDayEndsBeforeItStartsOrTheWorkWeekHasNoDays()
    {
        Assert.Throws<ArgumentException>(() => RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.DayStart, new TimeOnly(9, 0))
            .Add(scheduler => scheduler.DayEnd, new TimeOnly(9, 0))));
        Assert.Throws<ArgumentException>(() => RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.WorkDays, [])));
    }

    [Fact]
    public async Task Driver_ShouldSayTheTimeIsNotShown_WhenAskedToSelectOrMoveToAnHourLeftOut()
    {
        var slots = new List<SchedulerSlot>();
        var scheduler = RenderScheduler([new("Talk", At(10, 9), At(10, 10))], parameters =>
        {
            ShortDay(parameters);
            parameters.Add(scheduler => scheduler.OnSlotSelect, (SchedulerSlot slot) => slots.Add(slot))
                .Add(scheduler => scheduler.OnMove, (SchedulerMove<Booking> _) => { });
        }).Tb().Scheduler();

        await scheduler.SelectAsync(new DateTime(2026, 3, 10, 17, 30, 0), new DateTime(2026, 3, 10, 18, 0, 0));
        var selecting = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.SelectAsync(new DateTime(2026, 3, 10, 17, 30, 0), new DateTime(2026, 3, 10, 18, 30, 0)));
        var moving = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.MoveAsync("Talk", new DateTime(2026, 3, 10, 7, 30, 0)));

        Assert.Equal(At(10, 17, 30), Assert.Single(slots).Start);
        Assert.StartsWith("That time isn't shown", selecting.Message);
        Assert.StartsWith("That time isn't shown", moving.Message);
    }

    [Fact]
    public async Task Driver_ShouldSayTheDayNeverShows_WhenAskedToGoToADayOff()
    {
        var scheduler = RenderScheduler([], parameters => parameters
            .Add(scheduler => scheduler.View, SchedulerView.WorkWeek)
            .Add(scheduler => scheduler.WorkDays, [DayOfWeek.Monday, DayOfWeek.Tuesday])).Tb().Scheduler();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.GoToAsync(new DateOnly(2026, 3, 27)));

        Assert.StartsWith("2026-03-27 never shows in this view", exception.Message);
    }

    [Fact]
    public void Render_ShouldShowTheDateAlone_WhenTheViewIsDay()
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.View,
            SchedulerView.Day).Add(scheduler => scheduler.Date, new DateOnly(2026, 3, 12)));

        Assert.Equal(["2026-03-12"], Days(cut));
        Assert.Equal("Thursday, March 12, 2026", cut.Find("[data-part=title]").TextContent);
    }

    [Theory]
    [InlineData(1, ", 1 event")]
    [InlineData(2, ", 2 events")]
    [InlineData(0, "")]
    public void Render_ShouldNameEachSlotByItsDayAndTimes_WhenGivenEventsThatStartInIt(int count, string events)
    {
        var bookings = Enumerable.Range(0, count).Select(index => new Booking($"Talk {index}", At(10, 9, 30),
            At(10, 10)));

        var cut = RenderScheduler(bookings);

        Assert.Equal($"Tuesday, March 10, 2026, 9:30 AM to 10:00 AM{events}",
            NameOf(Slot(cut, "2026-03-10", 19)));
        Assert.Equal("Tuesday, March 10, 2026, 10:00 AM to 10:30 AM",
            NameOf(Slot(cut, "2026-03-10", 20)));
    }

    [Fact]
    public void Render_ShouldPutAnEventInTheCellWhereItStartsStretchedOverItsLength_WhenGivenATimedEvent()
    {
        var cut = RenderScheduler([new("Standup", At(10, 9, 15), At(10, 10, 45))]);

        var standup = Slot(cut, "2026-03-10", 18).QuerySelector("[data-part=event]")!;
        Assert.Equal("Standup, 9:15 AM to 10:45 AM", Plain(standup.GetAttribute("aria-label")));
        Assert.Contains("--_tb-offset: 0.5; --_tb-span: 3;", standup.GetAttribute("style"));
        Assert.Contains("--_tb-left: 0; --_tb-width: 100", standup.GetAttribute("style"));
    }

    [Fact]
    public void Render_ShouldWidenAnEventIntoTheFreeLanesBesideIt_WhenEventsOverlap()
    {
        var cut = RenderScheduler([new("Long", At(10, 9), At(10, 12)), new("First", At(10, 9), At(10, 10)),
            new("Second", At(10, 9), At(10, 10)), new("After", At(10, 10), At(10, 11))]);

        var after = cut.Find("[data-part=event][aria-label^='After']");
        Assert.Contains("--_tb-left: 33.3333; --_tb-width: 66.6667", after.GetAttribute("style"));
    }

    [Fact]
    public void Render_ShouldLayAnAllDayEventAcrossTheDatesItGivesAsWritten_WhenItLastsAllDay()
    {
        var tokyo = TimeSpan.FromHours(9);
        var cut = RenderScheduler([new("Conference", new(2026, 3, 11, 0, 0, 0, tokyo), new(2026, 3, 13, 0, 0, 0, tokyo),
            AllDay: true)]);

        var cell = Slot(cut, "2026-03-11", -1);
        var conference = cell.QuerySelector("[data-part=event]")!;
        Assert.Equal("Conference, all day", conference.GetAttribute("aria-label"));
        Assert.Contains("--_tb-days: 2;", conference.GetAttribute("style"));
        Assert.Equal("Wednesday, March 11, 2026, All day, 1 event", NameOf(cell));
    }

    [Fact]
    public void Render_ShouldShadeAndNameTheSlotsOfTheSkippedHour_WhenTheClocksGoForward()
    {
        var cut = RenderScheduler();

        Assert.All([4, 5], slot =>
        {
            Assert.EndsWith(", no such time", NameOf(Slot(cut, "2026-03-08", slot)));
            Assert.Contains("tb-scheduler__slot--skipped", Slot(cut, "2026-03-08", slot).ClassName);
        });
        Assert.DoesNotContain("no such time", NameOf(Slot(cut, "2026-03-08", 6)));
        Assert.DoesNotContain("no such time", NameOf(Slot(cut, "2026-03-09", 4)));
    }

    [Fact]
    public void Render_ShouldSetTheRepeatedHoursEventsSideBySideWithTheirZones_WhenTheClocksGoBack()
    {
        var early = new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero);
        var late = early.AddHours(1);

        var cut = RenderScheduler([new("Early", early, early.AddMinutes(15)), new("Late", late, late.AddMinutes(15))],
            parameters => parameters.Add(scheduler => scheduler.View, SchedulerView.Day)
                .Add(scheduler => scheduler.Date, new DateOnly(2026, 11, 1)));

        var events = Slot(cut, "2026-11-01", 3).QuerySelectorAll("[data-part=event]");
        Assert.Equal(["Early, 1:30 AM UTC−4 to 1:45 AM UTC−4", "Late, 1:30 AM UTC−5 to 1:45 AM UTC−5"],
            events.Select(item => Plain(item.GetAttribute("aria-label"))));
        Assert.All(events, item => Assert.Contains("--_tb-width: 50", item.GetAttribute("style")));
    }

    [Fact]
    public async Task Next_ShouldShowTheNextWeekAndReadItOut_WhenPressed()
    {
        var dates = new List<DateOnly?>();
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DateChanged,
            (DateOnly? date) => dates.Add(date)).Add(scheduler => scheduler.TelemetryName, "bookings"));

        await cut.Find("[data-part=next]").ClickAsync(new());

        Assert.Equal("2026-03-15", Days(cut)[0]);
        Assert.Equal([new DateOnly(2026, 3, 17)], dates);
        Assert.Single(Announcer.Polite, text => text == "Sunday, March 15, 2026 to Saturday, March 21, 2026");
        Assert.Single(telemetry.Used("bookings", "page"));
    }

    [Fact]
    public async Task Today_ShouldShowThePeriodWithToday_WhenPressed()
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.Date,
            new DateOnly(2026, 4, 20)));

        await cut.Find("[data-part=today]").ClickAsync(new());

        Assert.Contains("2026-03-10", Days(cut));
    }

    [Fact]
    public async Task Views_ShouldSwitchTheView_WhenAViewButtonIsPressed()
    {
        var views = new List<SchedulerView>();
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.ViewChanged,
            (SchedulerView view) => views.Add(view)).Add(scheduler => scheduler.TelemetryName, "bookings"));

        await cut.Find("[data-view=day]").ClickAsync(new());

        Assert.Equal(["2026-03-10"], Days(cut));
        Assert.Equal([SchedulerView.Day], views);
        Assert.Single(telemetry.Used("bookings", "change_view"));
    }

    [Fact]
    public void DataProvider_ShouldAskForThePeriodAsAHalfOpenRangeOfInstants_WhenTheSchedulerShows()
    {
        var requests = new List<SchedulerRequest>();

        RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.DataProvider, (request, _) =>
            {
                requests.Add(request);
                return Task.FromResult<IEnumerable<Booking>>([]);
            }));

        // The week starts before the clocks went forward and ends after.
        Assert.Equal([new SchedulerRequest(new(2026, 3, 8, 0, 0, 0, TimeSpan.FromHours(-5)),
            new(2026, 3, 15, 0, 0, 0, TimeSpan.FromHours(-4)))], requests);
    }

    [Fact]
    public async Task DataProvider_ShouldCancelTheLastRequestAndShowTheNewPeriodsEvents_WhenThePeriodChangesFirst()
    {
        var tokens = new List<CancellationToken>();
        var answers = new List<TaskCompletionSource<IEnumerable<Booking>>>();
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.DataProvider, (_, token) =>
            {
                tokens.Add(token);
                answers.Add(new());
                return answers[^1].Task;
            }));
        Assert.Equal("true", cut.Find("[role=grid]").GetAttribute("aria-busy"));

        var next = cut.Find("[data-part=next]").ClickAsync(new());
        answers[1].SetResult([new("Hike", At(17, 9), At(17, 10))]);
        await next;

        Assert.True(tokens[0].IsCancellationRequested);
        Assert.Single(cut.FindAll("[data-part=event]"));
        Assert.Null(cut.Find("[role=grid]").GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task DataProvider_ShouldOfferToTryAgainAndLoadThePeriodThen_WhenTheNextPeriodFailsToLoad()
    {
        using var telemetry = this.CollectTelemetry();
        var failures = new List<Exception>();
        var fails = false;
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.TelemetryName, "hikes")
            .Add(scheduler => scheduler.OnLoadFailed, (Exception failure) => failures.Add(failure))
            .Add(scheduler => scheduler.DataProvider, (_, _) => fails ? throw new HttpRequestException("Offline.")
                : Task.FromResult<IEnumerable<Booking>>([new("Hike", At(17, 9), At(17, 10))])));

        fails = true;
        await cut.Find("[data-part=next]").ClickAsync(new());

        Assert.Equal("Offline.", Assert.Single(failures).Message);
        Assert.Equal("Couldn't load the events.", cut.Find("[data-part=failed] > span").TextContent);
        Assert.Contains("Couldn't load the events.", Announcer.Polite);
        Assert.Null(cut.Find("[role=grid]").GetAttribute("aria-busy"));
        Assert.Single(telemetry.Failed("hikes", "load"));

        fails = false;
        await cut.Find("[data-part=retry]").ClickAsync(new());

        Assert.Empty(cut.FindAll("[data-part=failed]"));
        Assert.Single(cut.FindAll("[data-part=event]"));
        Assert.Equal(["succeeded", "failed", "succeeded"],
            telemetry.Loads("hikes", "load").Select(load => load.Outcome));
        Assert.Single(telemetry.Used("hikes", "retry"));
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public async Task DataProvider_ShouldDropTheFailureAndShowItsLoading_WhenAKeyGoesToAnotherPeriod()
    {
        var answer = new TaskCompletionSource<IEnumerable<Booking>>();
        var loads = 0;
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) => ++loads == 1 ? throw new HttpRequestException("Offline.") : answer.Task));
        Assert.Single(cut.FindAll("[data-part=failed]"));
        Assert.Empty(cut.FindAll("[data-part=progress]"));

        var next = cut.InvokeAsync(() => Script().OnShowDate(new DateOnly(2026, 3, 17)));

        Assert.Empty(cut.FindAll("[data-part=failed]"));
        Assert.Equal("true", cut.Find("[role=grid]").GetAttribute("aria-busy"));
        Assert.Equal("animation-delay: 200ms", cut.Find("[data-part=progress]").GetAttribute("style"));
        await cut.InvokeAsync(() => answer.SetResult([]));
        await next;
        Assert.Empty(cut.FindAll("[data-part=progress]"));
    }

    [Fact]
    public async Task Retry_ShouldLeaveFocusAlone_WhenTheUserGoesToAnotherPeriodMeanwhile()
    {
        var answers = new List<TaskCompletionSource<IEnumerable<Booking>>>();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider, (_, _) =>
        {
            answers.Add(new());
            return answers[^1].Task;
        }));
        await cut.InvokeAsync(() => answers[0].SetException(new HttpRequestException("Offline.")));

        var retry = cut.Find("[data-part=retry]").ClickAsync(new());
        var next = cut.Find("[data-part=next]").ClickAsync(new());
        await cut.InvokeAsync(() => answers[1].SetResult([]));
        await retry;

        JSInterop.VerifyNotInvoke("Blazor._internal.domWrapper.focus");
        await cut.InvokeAsync(() => answers[2].SetResult([]));
        await next;
    }

    [Fact]
    public void DataProvider_ShouldNotLoadAgainByItself_WhenTheAppPassesANewLambdaAfterAFailure()
    {
        var rooms = new List<string>();
        Func<SchedulerRequest, CancellationToken, Task<IEnumerable<Booking>>> Load(string room) => (_, _) =>
        {
            rooms.Add(room);
            throw new HttpRequestException("Offline.");
        };
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider, Load("A")));

        cut.Render(parameters => parameters.Add(scheduler => scheduler.DataProvider, Load("B")));

        Assert.Equal(["A"], rooms);
        cut.Render(parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) => Task.FromResult<IEnumerable<Booking>>([new("Saved copy", At(10, 9), At(10, 10))])));
        Assert.Empty(cut.FindAll("[data-part=failed]"));
        Assert.Single(cut.FindAll("[data-part=event]"));
    }

    [Fact]
    public void Items_ShouldDropTheFailure_WhenTheAppStopsUsingItsProvider()
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) => throw new HttpRequestException("Offline.")));

        cut.Render(parameters => parameters.Add(scheduler => scheduler.DataProvider, null)
            .Add(scheduler => scheduler.Items, [new("Saved copy", At(10, 9), At(10, 10))]));

        Assert.Empty(cut.FindAll("[data-part=failed]"));
        Assert.Single(cut.FindAll("[data-part=event]"));
    }

    [Fact]
    public async Task FailedContent_ShouldTakeThePlaceOfTheMessageAndRetry_WhenGiven()
    {
        var fails = true;
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.FailedContent, failure => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "id", "again");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, failure.RetryAsync));
                builder.AddContent(3, failure.Exception.Message);
                builder.CloseElement();
            })
            .Add(scheduler => scheduler.DataProvider, (_, _) => fails ? throw new HttpRequestException("Offline.")
                : Task.FromResult<IEnumerable<Booking>>([])));
        Assert.Equal("Offline.", cut.Find("[data-part=failed]").TextContent);

        fails = false;
        await cut.Find("#again").ClickAsync(new());

        Assert.Empty(cut.FindAll("[data-part=failed]"));
    }

    [Fact]
    public async Task Select_ShouldRaiseOnSlotSelectWithTheSlotsInstants_WhenTheScriptSelectsSlots()
    {
        var slots = new List<SchedulerSlot>();
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.OnSlotSelect,
            (SchedulerSlot slot) => slots.Add(slot)).Add(scheduler => scheduler.TelemetryName, "bookings"));
        var script = Script();

        await cut.InvokeAsync(() => script.OnSelect(Tuesday, 19, 18, -1));
        await cut.InvokeAsync(() => script.OnSelect(Tuesday, -1, -1, -1));
        await cut.InvokeAsync(() => script.OnSelect(new DateOnly(2026, 3, 8), 4, 4, -1));

        Assert.Equal([new SchedulerSlot(At(10, 9), At(10, 10), false),
            new SchedulerSlot(At(10, 0), At(11, 0), true),
            new SchedulerSlot(At(8, 3), At(8, 3, 30), false)], slots);
        Assert.Equal(3, telemetry.Used("bookings", "select").Count);
        Assert.Equal("3", cut.Find(".tb-scheduler").GetAttribute("data-commits"));
    }

    [Fact]
    public async Task ShowDate_ShouldShowThePeriodWithTheDate_WhenTheKeysMovePastTheShownDays()
    {
        var cut = RenderScheduler();

        await cut.InvokeAsync(() => Script().OnShowDate(new DateOnly(2026, 3, 15)));

        Assert.Equal("2026-03-15", Days(cut)[0]);
    }

    [Fact]
    public async Task Event_ShouldRaiseOnItemClick_WhenClicked()
    {
        var opened = new List<Booking>();
        var standup = new Booking("Standup", At(10, 9), At(10, 9, 30));
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler([standup], parameters => parameters.Add(scheduler => scheduler.OnItemClick,
            (Booking booking) => opened.Add(booking)).Add(scheduler => scheduler.TelemetryName, "bookings"));

        await cut.Find("[data-part=event]").ClickAsync(new());

        Assert.Equal([standup], opened);
        Assert.Single(telemetry.Used("bookings", "activate"));
    }

    [Fact]
    public async Task Event_ShouldCountNothing_WhenClickedWithoutAnOnItemClick()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler([new Booking("Standup", At(10, 9), At(10, 9, 30))],
            parameters => parameters.Add(scheduler => scheduler.TelemetryName, "bookings"));

        await cut.Find("[data-part=event]").ClickAsync(new());

        Assert.Empty(telemetry.Used("bookings", "activate"));
    }

    [Fact]
    public void Now_ShouldMarkTheTimeInTodaysColumnAndMoveOn_WhenTheClockMoves()
    {
        var cut = RenderScheduler();
        Assert.Contains("--_tb-offset: 0", Slot(cut, "2026-03-10", 20).QuerySelector("[data-part=now]")!
            .GetAttribute("style"));

        _time.Advance(TimeSpan.FromMinutes(15));

        cut.WaitForAssertion(() => Assert.Contains("--_tb-offset: 0.5", Slot(cut, "2026-03-10", 20)
            .QuerySelector("[data-part=now]")!.GetAttribute("style")));
    }

    [Fact]
    public void Render_ShouldGiveTheTabStopToTheWorkingDaysFirstSlotOnTheDate_WhenFocusHasntBeenInside()
    {
        var cut = RenderScheduler();

        var stop = Assert.Single(cut.FindAll("[role=gridcell][tabindex='0']"));
        Assert.Equal(("2026-03-10", "16"), (stop.GetAttribute("data-date"), stop.GetAttribute("data-slot")));
    }

    [Fact]
    public void Render_ShouldShowAReadOnlyScheduleWithItsEvents_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", false));

        var cut = RenderScheduler([new("Standup", At(10, 9), At(10, 9, 30))]);

        Assert.Single(cut.FindAll("[data-part=event]"));
        Assert.Empty(JSInterop.Invocations["attachScheduler"]);
    }

    [Fact]
    public void Corner_ShouldNameTheZoneAsItIsInThePeriodShown_WhenTodayIsOnTheOtherSideOfAClockChange()
    {
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 3, 14, 0, 0, TimeSpan.Zero));

        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.Date,
            new DateOnly(2026, 6, 16)));

        Assert.Equal("UTC−4", cut.Find("[data-part=zone]").TextContent.Trim());
    }

    [Fact]
    public void Labels_ShouldWordTheToolbarAndNames_WhenGiven()
    {
        Booking[] bookings =
        [
            new("Standup", At(10, 9), At(10, 9, 30)), new("Review", At(10, 10), At(10, 11)),
            new("Demo", At(10, 10), At(10, 11)),
        ];
        var cut = RenderScheduler(bookings, parameters => parameters
            .Add(scheduler => scheduler.Labels, new SchedulerLabels { Today = "Now", Range = "{0} – {1}",
                NextWeek = "Later", Events = "{0} bookings", EventsOne = "one booking" }));

        Assert.Equal("Now", cut.Find("[data-part=today]").TextContent.Trim());
        Assert.Equal("Later", cut.Find("[data-part=next]").GetAttribute("aria-label"));
        Assert.Equal("Standup, 9:00 AM – 9:30 AM", Plain(cut.Find("[data-part=event]").GetAttribute("aria-label")));
        Assert.EndsWith(", one booking", NameOf(Slot(cut, "2026-03-10", 18)));
        Assert.EndsWith(", 2 bookings", NameOf(Slot(cut, "2026-03-10", 20)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(4)]
    public void Render_ShouldThrow_WhenTheSlotDurationDoesntDivideADayOrIsUnderFiveMinutes(int minutes)
    {
        var thrown = Assert.Throws<ArgumentException>(() => RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.SlotDuration, TimeSpan.FromMinutes(minutes))));

        Assert.Contains("SlotDuration", thrown.Message);
    }

    [Fact]
    public void Render_ShouldStartTheWeekOnTheGivenDay_WhenFirstDayOfWeekIsSet()
    {
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.FirstDayOfWeek, DayOfWeek.Monday));

        Assert.Equal(["2026-03-09", "2026-03-15"], new[] { Days(cut)[0], Days(cut)[^1] });
    }

    [Fact]
    public void Driver_ShouldReadTheViewDaysAndEvents_WhenCalled()
    {
        var cut = RenderScheduler([new("Offsite", At(9, 0), At(10, 0), AllDay: true), new("Standup", At(10, 9),
            At(10, 9, 30)), new("Review", At(11, 22), At(12, 1))]);

        var scheduler = cut.Tb().Scheduler("Room bookings");

        Assert.Equal(SchedulerView.Week, scheduler.View);
        Assert.Equal(new DateOnly(2026, 3, 8), scheduler.Days[0]);
        Assert.Equal(["Offsite", "Standup", "Review"], scheduler.Events);
        // In the scheduler's zone, and the midnight after the last day for the one that lasts all day.
        Assert.Equal([new("Offsite", new(2026, 3, 9), new(2026, 3, 10), true),
            new("Standup", new(2026, 3, 10, 9, 0, 0), new(2026, 3, 10, 9, 30, 0), false),
            new("Review", new(2026, 3, 11, 22, 0, 0), new(2026, 3, 12, 1, 0, 0), false)], scheduler.EventDetails);
    }

    [Fact]
    public void EventDetails_ShouldEndADayAfterTheLastDayDrawn_WhenAnAllDayEventDoesNotEndAtTheNextMidnight()
    {
        var cut = RenderScheduler([new("Inside", At(9, 0), At(10, 23, 59), AllDay: true),
            new("Same", At(11, 0), At(11, 0), AllDay: true),
            new("Open-ended", At(12, 0), DateTimeOffset.MaxValue, AllDay: true)]);

        Assert.Equal([new("Inside", new(2026, 3, 9), new(2026, 3, 11), true),
            new("Same", new(2026, 3, 11), new(2026, 3, 12), true),
            new("Open-ended", new(2026, 3, 12), DateTime.MaxValue.Date, true)], cut.Tb().Scheduler().EventDetails);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldFindAnAllDayEventByItsDateOnly_WhenTheMatchNamesAStart()
    {
        var opened = new List<string>();
        var scheduler = RenderScheduler([new("Offsite", At(9, 0), At(10, 0), AllDay: true)], parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking.Title))).Tb().Scheduler();

        await scheduler.OpenEventAsync(SchedulerEventMatch.On("Offsite", new(2026, 3, 9)));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.OpenEventAsync(SchedulerEventMatch.At("Offsite", new(2026, 3, 9))));

        Assert.Equal(["Offsite"], opened);
        Assert.Equal("No event shown reads \"Offsite\" and starts at 2026-03-09 00:00. Events with that text start "
            + "2026-03-09 (all day).", error.Message);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldListTenStartsToTheSecond_WhenMoreEventsHaveTheText()
    {
        var scheduler = RenderScheduler(Enumerable.Range(8, 12).Select(hour =>
            new Booking("Review", At(10, hour).AddSeconds(hour == 8 ? 30 : 0), At(10, hour, 45)))).Tb().Scheduler();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.OpenEventAsync(SchedulerEventMatch.At("Review", new(2026, 3, 10, 8, 0, 0))));

        Assert.Equal("No event shown reads \"Review\" and starts at 2026-03-10 08:00. Events with that text start "
            + "2026-03-10 08:00:30, 2026-03-10 09:00, 2026-03-10 10:00, 2026-03-10 11:00, 2026-03-10 12:00, "
            + "2026-03-10 13:00, 2026-03-10 14:00, 2026-03-10 15:00, 2026-03-10 16:00, 2026-03-10 17:00 and 2 more.",
            error.Message);
    }

    [Fact]
    public async Task Driver_ShouldSayWhenAnEventStarts_WhenItBeganBeforeTheDayShown()
    {
        var scheduler = RenderScheduler([new("Night watch", At(10, 22), At(11, 6))], parameters => parameters
            .Add(scheduler => scheduler.View, SchedulerView.Day)
            .Add(scheduler => scheduler.Date, new DateOnly(2026, 3, 11))
            .Add(scheduler => scheduler.OnMove, (SchedulerMove<Booking> _) => { })).Tb().Scheduler();

        var opened = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.OpenEventAsync(SchedulerEventMatch.On("Night watch", new(2026, 3, 11))));
        var moved = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.MoveAsync(
            SchedulerEventMatch.On("Night watch", new(2026, 3, 10)), new DateTime(2026, 3, 11, 20, 0, 0)));

        Assert.Equal("No event shown reads \"Night watch\" and starts on 2026-03-11. Events with that text start "
            + "2026-03-10 22:00.", opened.Message);
        Assert.StartsWith("\"Night watch\" starts before the days shown", moved.Message);
    }

    [Fact]
    public async Task Driver_ShouldRaiseOnSlotSelectWithTheTime_WhenSelectAsyncIsGivenWallTimesInAnotherWeek()
    {
        var selected = new List<SchedulerSlot>();
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.OnSlotSelect, (SchedulerSlot slot) => selected.Add(slot)));
        var scheduler = cut.Tb().Scheduler();

        await scheduler.SelectAsync(new DateTime(2026, 3, 18, 9, 0, 0), new DateTime(2026, 3, 18, 10, 30, 0));
        await scheduler.SelectAllDayAsync(new DateOnly(2026, 3, 19));

        Assert.Contains(new DateOnly(2026, 3, 18), scheduler.Days);
        Assert.Equal([new SchedulerSlot(At(18, 9), At(18, 10, 30), false),
            new SchedulerSlot(At(19, 0), At(20, 0), true)], selected);
    }

    [Theory]
    [InlineData(9, 10, 10, 0)]
    [InlineData(10, 0, 9, 0)]
    [InlineData(9, 0, 9, 0)]
    public async Task Driver_ShouldThrow_WhenSelectAsyncIsGivenATimeOffTheSlotsOrBackward(int startHour,
        int startMinute, int endHour, int endMinute)
    {
        var scheduler = RenderScheduler().Tb().Scheduler();

        await Assert.ThrowsAsync<ArgumentException>(() => scheduler.SelectAsync(
            new DateTime(2026, 3, 10, startHour, startMinute, 0), new DateTime(2026, 3, 10, endHour, endMinute, 0)));
    }

    [Fact]
    public async Task Driver_ShouldPressPreviousUntilTheDateShowsAndSwitchViews_WhenAskedTo()
    {
        var views = new List<SchedulerView>();
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.ViewChanged, (SchedulerView view) => views.Add(view)));
        var scheduler = cut.Tb().Scheduler();

        await scheduler.ShowViewAsync(SchedulerView.Day);
        await scheduler.GoToAsync(new DateOnly(2026, 2, 20));

        Assert.Equal([new DateOnly(2026, 2, 20)], scheduler.Days);
        Assert.Equal(SchedulerView.Day, scheduler.View);
        Assert.Equal([SchedulerView.Day], views);
    }

    [Fact]
    public async Task Driver_ShouldThrow_WhenShowViewAsyncIsGivenAViewNotOffered()
    {
        var scheduler = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.Views, [SchedulerView.Day, SchedulerView.Week])).Tb().Scheduler();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => scheduler.ShowViewAsync(SchedulerView.WorkWeek));

        Assert.Contains("WorkWeek", thrown.Message);
    }

    [Fact]
    public async Task Driver_ShouldRaiseOnItemClick_WhenOpenEventAsyncIsGivenAnEventsText()
    {
        var opened = new List<Booking>();
        var standup = new Booking("Standup", At(10, 9), At(10, 9, 30));
        var scheduler = RenderScheduler([standup], parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking))).Tb().Scheduler();

        await scheduler.OpenEventAsync("Standup");

        Assert.Equal([standup], opened);
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OpenEventAsync("Retro"));
    }

    [Fact]
    public void Render_ShouldNameATemplatedEventByWhatItShowsAndItsHiddenTimes_WhenGivenAnItemTemplate()
    {
        var cut = RenderScheduler([new("Standup", At(10, 9), At(10, 9, 15)), new("Offsite", At(11, 0), At(12, 0),
            AllDay: true)], parameters => parameters.Add(scheduler => scheduler.ItemTemplate,
            booking => builder => builder.AddContent(0, $"Room 4: {booking.Title}")));

        var events = cut.FindAll("[data-part=event]");

        Assert.All(events, item => Assert.False(item.HasAttribute("aria-label")));
        Assert.Equal(["Room 4: Offsite All day", "Room 4: Standup 9:00 AM to 9:15 AM"],
            events.Select(item => Plain(item.TextContent)));
        Assert.Contains("tb-scheduler__event--short", events[1].ClassList);
    }

    private IRenderedComponent<TbScheduler<Booking>> RenderMonth(IEnumerable<Booking>? items = null,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null) =>
        RenderScheduler(items, parameters =>
        {
            parameters.Add(scheduler => scheduler.View, SchedulerView.Month);
            configure?.Invoke(parameters);
        });

    private static AngleSharp.Dom.IElement Day(IRenderedComponent<IComponent> cut, string date) =>
        cut.Find($"[data-part=day][data-date='{date}']");

    // The bars a month day's cell holds itself, outside its "+N more" list.
    private static AngleSharp.Dom.IElement[] Bars(AngleSharp.Dom.IElement day) =>
        [.. day.Children.Where(child => child.GetAttribute("data-part") == "event")];

    [Fact]
    public void Render_ShouldShowTheMonthsWeeksFromTheCulturesFirstDayWithTodayMarked_WhenTheViewIsMonth()
    {
        var cut = RenderMonth();

        var days = cut.FindAll("[data-part=day]");
        Assert.Equal(35, days.Count);
        Assert.Equal(["2026-03-01", "2026-04-04"], new[] { days[0].GetAttribute("data-date"),
            days[^1].GetAttribute("data-date") });
        Assert.Equal(["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"],
            cut.FindAll("[role=columnheader] .tb-visually-hidden").Select(header => header.TextContent));
        Assert.Equal("2026-03-10", cut.Find("[role=gridcell][aria-current=date]").GetAttribute("data-date"));
        Assert.Equal("0", Day(cut, "2026-03-10").GetAttribute("tabindex"));
        Assert.Contains("tb-scheduler__cell--outside", Day(cut, "2026-04-01").ClassList);
        Assert.Equal("March 2026", cut.Find("[data-part=title]").TextContent);
        Assert.Equal("March 2026", cut.Find("[role=grid]").GetAttribute("aria-label"));
        Assert.Equal("6", cut.Find("[role=grid]").GetAttribute("aria-rowcount"));
        Assert.Equal("Tuesday, March 10, 2026", NameOf(Day(cut, "2026-03-10")));
    }

    [Fact]
    public void Render_ShouldStackEachWeeksBarsInLanes_WhenTheMonthHasEventsOverSeveralDays()
    {
        Booking[] bookings =
        [
            new("Trip", At(13, 0), At(18, 0), AllDay: true), new("Standup", At(10, 9), At(10, 9, 30)),
            new("Night watch", At(10, 22), At(11, 6)), new("Conference", At(9, 0), At(12, 0), AllDay: true),
        ];

        var cut = RenderMonth(bookings);

        Assert.Equal(["--_tb-days: 3; --_tb-lane: 0"],
            Bars(Day(cut, "2026-03-09")).Select(bar => bar.GetAttribute("style")));
        Assert.Equal(["Night watch", "Standup"],
            Bars(Day(cut, "2026-03-10")).Select(bar => bar.GetAttribute("data-text")));
        Assert.Equal(["--_tb-days: 2; --_tb-lane: 1", "--_tb-days: 1; --_tb-lane: 2"],
            Bars(Day(cut, "2026-03-10")).Select(bar => bar.GetAttribute("style")));
        // A timed event on one day shows its start; one past midnight lies across both days and shows its text alone.
        Assert.Equal("9:00 AM", Plain(Bars(Day(cut, "2026-03-10"))[1].QuerySelector(".tb-scheduler__event-time")!
            .TextContent));
        Assert.Equal("Standup, 9:00 AM to 9:30 AM", Plain(Bars(Day(cut, "2026-03-10"))[1].GetAttribute("aria-label")));
        Assert.Null(Bars(Day(cut, "2026-03-10"))[0].QuerySelector(".tb-scheduler__event-time"));
        Assert.Equal("Conference, all day", Bars(Day(cut, "2026-03-09"))[0].GetAttribute("aria-label"));
        // The trip carries on into the next week, as a second bar.
        var (saturday, sunday) = (Bars(Day(cut, "2026-03-13")).Single(), Bars(Day(cut, "2026-03-15")).Single());
        Assert.Equal("--_tb-days: 2; --_tb-lane: 0", saturday.GetAttribute("style"));
        Assert.Contains("tb-scheduler__event--goes-on", saturday.ClassList);
        Assert.Equal("--_tb-days: 3; --_tb-lane: 0", sunday.GetAttribute("style"));
        Assert.Contains("tb-scheduler__event--continues", sunday.ClassList);
        Assert.Equal(["Conference", "Night watch", "Standup", "Trip"], cut.Tb().Scheduler().Events);
        Assert.Empty(cut.FindAll("[data-part=more]"));
    }

    [Fact]
    public void Render_ShouldListEveryEventOfADayBehindPlusNMore_WhenItHasMoreThanTheRowsShow()
    {
        Booking[] bookings =
        [
            new("Dawn patrol", At(12, 6), At(12, 7)), new("Alpha", At(12, 0), At(14, 0), AllDay: true),
            new("Bravo", At(12, 0), At(14, 0), AllDay: true), new("Charlie", At(12, 0), At(14, 0), AllDay: true),
        ];

        var cut = RenderMonth(bookings, parameters => parameters.Add(scheduler => scheduler.MonthEventRows, 2));

        var (thursday, friday) = (Day(cut, "2026-03-12"), Day(cut, "2026-03-13"));
        Assert.Equal(["Alpha", "Bravo"], Bars(thursday).Select(bar => bar.GetAttribute("data-text")));
        Assert.Equal("+2 more", thursday.QuerySelector("[data-part=more]")!.TextContent.Trim());
        Assert.Equal("+1 more", friday.QuerySelector("[data-part=more]")!.TextContent.Trim());
        Assert.Equal("Thursday, March 12, 2026", thursday.QuerySelector("[data-part=title]")!.TextContent);
        Assert.Equal("Thursday, March 12, 2026, 4 events", NameOf(thursday));
        var listed = thursday.QuerySelectorAll("[data-part=panel] [data-part=event]");
        Assert.Equal(["Alpha", "Bravo", "Charlie", "Dawn patrol"],
            listed.Select(item => item.GetAttribute("data-text")));
        // Each event is read once: from its bar, or from the first list it's hidden in.
        Assert.Equal([true, true, false, false], listed.Select(item => item.HasAttribute("data-copy")));
        Assert.True(friday.QuerySelector("[data-part=panel] [data-text=Charlie]")!.HasAttribute("data-copy"));
        Assert.Equal(["Alpha", "Bravo", "Charlie", "Dawn patrol"], cut.Tb().Scheduler().Events);
    }

    [Fact]
    public async Task Driver_ShouldOpenAnEventFromPlusNMore_WhenItShowsOnlyInTheDaysList()
    {
        var opened = new List<Booking>();
        Booking[] bookings = [.. Enumerable.Range(0, 4).Select(index => new Booking($"Tour {index}",
            At(12, 9 + index), At(12, 10 + index)))];
        var cut = RenderMonth(bookings, parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)));

        await cut.Tb().Scheduler().OpenEventAsync("Tour 3");

        Assert.Equal([bookings[3]], opened);
        Assert.Equal(SchedulerView.Month, cut.Tb().Scheduler().View);
    }

    [Fact]
    public async Task Driver_ShouldShowTheNextMonth_WhenGoToAsyncIsGivenAShadedDayOfIt()
    {
        var scheduler = RenderMonth().Tb().Scheduler();

        await scheduler.GoToAsync(new DateOnly(2026, 4, 1));

        Assert.Equal(new DateOnly(2026, 3, 29), scheduler.Days[0]);
        Assert.Contains(new DateOnly(2026, 4, 30), scheduler.Days);
    }

    [Fact]
    public async Task Driver_ShouldThrow_WhenSelectAsyncIsGivenTimesInTheMonthView()
    {
        var scheduler = RenderMonth().Tb().Scheduler();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.SelectAsync(
            new DateTime(2026, 3, 10, 9, 0, 0), new DateTime(2026, 3, 10, 10, 0, 0)));

        Assert.Contains("SelectAllDayAsync", thrown.Message);
    }

    [Fact]
    public async Task Next_ShouldShowTheNextMonthAndReadItOut_WhenPressedInTheMonthView()
    {
        var cut = RenderScheduler();
        await cut.Find("[data-part=views] [data-view=month]").ClickAsync(new());

        await cut.Find("[data-part=next]").ClickAsync(new());

        Assert.Equal(new DateOnly(2026, 3, 29), cut.Tb().Scheduler().Days[0]);
        Assert.Equal("April 2026", cut.Find("[data-part=title]").TextContent);
        Assert.Equal("Next month", cut.Find("[data-part=next]").GetAttribute("aria-label"));
        Assert.Equal("Previous month", cut.Find("[data-part=previous]").GetAttribute("aria-label"));
        Assert.Equal(["March 2026", "April 2026"], Announcer.Polite);
    }

    [Fact]
    public void DataProvider_ShouldAskForTheWeeksShown_WhenTheViewIsMonth()
    {
        var requests = new List<SchedulerRequest>();

        RenderMonth(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider, (request, _) =>
        {
            requests.Add(request);
            return Task.FromResult<IEnumerable<Booking>>([]);
        }));

        Assert.Equal([new SchedulerRequest(new(2026, 3, 1, 0, 0, 0, TimeSpan.FromHours(-5)),
            new(2026, 4, 5, 0, 0, 0, TimeSpan.FromHours(-4)))], requests);
    }

    [Fact]
    public async Task Select_ShouldRaiseOnSlotSelectWithTheWholeDay_WhenTheScriptSelectsAMonthsDay()
    {
        var slots = new List<SchedulerSlot>();
        RenderMonth(configure: parameters => parameters
            .Add(scheduler => scheduler.OnSlotSelect, (SchedulerSlot slot) => slots.Add(slot)));

        await Script().OnSelect(new DateOnly(2026, 3, 20), -1, -1, -1);

        Assert.Equal([new SchedulerSlot(At(20, 0), At(21, 0), true)], slots);
    }

    [Fact]
    public void Labels_ShouldWordTheMonthViewsButtons_WhenGiven()
    {
        var cut = RenderMonth([.. Enumerable.Range(0, 4).Select(index => new Booking($"Tour {index}",
            At(12, 9 + index), At(12, 10 + index)))], parameters => parameters.Add(scheduler => scheduler.Labels,
            new SchedulerLabels { Month = "Calendar", PreviousMonth = "Earlier", More = "{0} others" }));

        Assert.Equal("Calendar", cut.Find("[data-part=views] [data-view=month]").TextContent.Trim());
        Assert.Equal("Earlier", cut.Find("[data-part=previous]").GetAttribute("aria-label"));
        Assert.Equal("1 others", cut.Find("[data-part=more]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldThrow_WhenMonthEventRowsIsUnderOne()
    {
        var thrown = Assert.Throws<ArgumentException>(() => RenderMonth(configure: parameters => parameters
            .Add(scheduler => scheduler.MonthEventRows, 0)));

        Assert.Contains("MonthEventRows", thrown.Message);
    }

    private IRenderedComponent<TbScheduler<Booking>> RenderAgenda(IEnumerable<Booking>? items = null,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null) =>
        RenderScheduler(items, parameters =>
        {
            parameters.Add(scheduler => scheduler.View, SchedulerView.Agenda);
            configure?.Invoke(parameters);
        });

    [Fact]
    public void Render_ShouldListEachDaysEventsUnderItsHeading_WhenTheViewIsAgenda()
    {
        Booking[] bookings =
        [
            new("Standup", At(10, 9), At(10, 9, 30)), new("Night watch", At(10, 22), At(11, 6)),
            new("Conference", At(9, 0), At(12, 0), AllDay: true), new("Review", At(13, 14), At(13, 15)),
            new("Earlier", At(2, 9), At(2, 10)),
        ];

        var cut = RenderAgenda(bookings);

        var agenda = cut.Find("[data-part=agenda]");
        Assert.Equal("group", agenda.GetAttribute("role"));
        Assert.Equal("Tuesday, March 10, 2026 to Monday, March 16, 2026", agenda.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[role=grid]"));
        Assert.Equal(["Tuesday, March 10, 2026", "Wednesday, March 11, 2026", "Friday, March 13, 2026"],
            cut.FindAll("h3").Select(heading => heading.TextContent));
        Assert.Equal("2026-03-10", cut.Find("h3[aria-current=date]").GetAttribute("data-date"));
        var tuesday = cut.FindAll(".tb-scheduler__agenda-day")[0].QuerySelectorAll("ul > li > [data-part=event]");
        Assert.Equal(["Conference", "Standup", "Night watch"], tuesday.Select(item => item.GetAttribute("data-text")));
        Assert.Equal(["All day", "9:00 AM to 9:30 AM", "March 10, 10:00 PM to March 11, 6:00 AM"],
            tuesday.Select(item => Plain(item.QuerySelector(".tb-scheduler__event-time")!.TextContent)));
        Assert.Equal(["Conference, all day", "Standup, 9:00 AM to 9:30 AM"],
            tuesday.Take(2).Select(item => Plain(item.GetAttribute("aria-label"))));
        // An event over several days is listed on each, and read once.
        var wednesday = cut.FindAll(".tb-scheduler__agenda-day")[1].QuerySelectorAll("[data-part=event]");
        Assert.Equal(["Conference", "Night watch"], wednesday.Select(item => item.GetAttribute("data-text")));
        Assert.All(wednesday, item => Assert.True(item.HasAttribute("data-copy")));
        Assert.All(tuesday, item => Assert.False(item.HasAttribute("data-copy")));
        Assert.Equal(["Conference", "Standup", "Night watch", "Review"], cut.Tb().Scheduler().Events);
        Assert.Equal([.. Enumerable.Range(0, 7).Select(Tuesday.AddDays)], cut.Tb().Scheduler().Days);
        Assert.Empty(cut.FindAll("[data-part=empty]"));
    }

    [Fact]
    public void Render_ShouldSayThereAreNoEvents_WhenTheAgendasPeriodHasNone()
    {
        var cut = RenderAgenda([new("Earlier", At(2, 9), At(2, 10))]);

        Assert.Equal("No events", cut.Find("[data-part=empty]").TextContent);
        Assert.Empty(cut.FindAll(".tb-scheduler__agenda-day"));
    }

    [Fact]
    public async Task Render_ShouldNotSayThereAreNoEvents_WhenTheAppsDateChangedIsStillRunning()
    {
        var saving = new TaskCompletionSource();
        var cut = RenderAgenda(configure: parameters => parameters
            .Add(scheduler => scheduler.DataProvider, (request, _) => Task.FromResult<IEnumerable<Booking>>(
                [new("Standup", request.Start.AddHours(9), request.Start.AddHours(10))]))
            .Add(scheduler => scheduler.DateChanged, async (DateOnly? _) => await saving.Task));

        var paging = cut.Find("[data-part=next]").ClickAsync(new());

        Assert.Empty(cut.FindAll("[data-part=empty]"));
        saving.SetResult();
        await paging;
        Assert.Single(cut.FindAll(".tb-scheduler__agenda-day"));
    }

    [Fact]
    public void Render_ShouldNotSayThereAreNoEvents_WhenTheAgendasProviderIsStillLoading()
    {
        var loading = new TaskCompletionSource<IEnumerable<Booking>>();

        var cut = RenderAgenda(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) => loading.Task));

        Assert.Empty(cut.FindAll("[data-part=empty]"));
        loading.SetResult([]);
        cut.WaitForAssertion(() => Assert.Equal("No events", cut.Find("[data-part=empty]").TextContent));
    }

    [Fact]
    public void Render_ShouldWriteTheDayHeadingsAtTheLevelGiven_WhenAgendaHeadingLevelIsSet()
    {
        var cut = RenderAgenda([new("Standup", At(10, 9), At(10, 9, 30))], parameters => parameters
            .Add(scheduler => scheduler.AgendaHeadingLevel, 2));

        Assert.Equal("Tuesday, March 10, 2026", cut.Find("h2[data-part=heading]").TextContent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Render_ShouldThrow_WhenGivenAnAgendaHeadingLevelOutsideOneToSix(int level)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => RenderAgenda(configure: parameters => parameters
            .Add(scheduler => scheduler.AgendaHeadingLevel, level)));

        Assert.Equal("AgendaHeadingLevel", thrown.ParamName);
    }

    [Fact]
    public async Task Next_ShouldShowTheNextSevenDaysAndReadThemOut_WhenPressedInTheAgendaView()
    {
        var cut = RenderAgenda();

        await cut.Find("[data-part=next]").ClickAsync(new());

        Assert.Equal(new DateOnly(2026, 3, 17), cut.Tb().Scheduler().Days[0]);
        Assert.Equal("March 2026", cut.Find("[data-part=title]").TextContent);
        Assert.Equal(["Tuesday, March 17, 2026 to Monday, March 23, 2026"], Announcer.Polite);
    }

    [Fact]
    public void DataProvider_ShouldAskForTheSevenDaysFromTheDate_WhenTheViewIsAgenda()
    {
        var requests = new List<SchedulerRequest>();

        RenderAgenda(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider, (request, _) =>
        {
            requests.Add(request);
            return Task.FromResult<IEnumerable<Booking>>([]);
        }));

        Assert.Equal([new SchedulerRequest(At(10, 0), At(17, 0))], requests);
    }

    [Fact]
    public async Task ShowAgenda_ShouldSwitchToTheAgenda_WhenPressedInTheWeekView()
    {
        var views = new List<SchedulerView>();
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.ViewChanged, (SchedulerView view) => views.Add(view)));

        await cut.Find("[data-part=show-agenda]").ClickAsync(new());

        Assert.Equal([SchedulerView.Agenda], views);
        Assert.Equal(SchedulerView.Agenda, cut.Tb().Scheduler().View);
        Assert.Empty(cut.FindAll("[data-part=show-agenda]"));
        Assert.Empty(Announcer.Polite);
    }

    [Theory]
    [InlineData(SchedulerView.Week, "tb-scheduler--week")]
    [InlineData(SchedulerView.WorkWeek, "tb-scheduler--workweek")]
    [InlineData(SchedulerView.Month, "tb-scheduler--month")]
    public void ShowAgenda_ShouldBeOffered_WhenGivenAViewOfDays(SchedulerView view, string modifier)
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.View, view));

        Assert.Single(cut.FindAll("[data-part=show-agenda]"));
        Assert.Contains(modifier, cut.Find(".tb-scheduler").ClassList);
    }

    [Theory]
    [InlineData(SchedulerView.Day, true)]
    [InlineData(SchedulerView.Week, false)]
    public void ShowAgenda_ShouldNotShow_WhenGivenTheDayViewOrViewsWithoutTheAgenda(SchedulerView view, bool agenda)
    {
        IReadOnlyList<SchedulerView> views = agenda ? [SchedulerView.Day, SchedulerView.Agenda]
            : [SchedulerView.Week, SchedulerView.Month];

        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.View, view)
            .Add(scheduler => scheduler.Views, views));

        Assert.Empty(cut.FindAll("[data-part=show-agenda]"));
    }

    [Fact]
    public async Task Driver_ShouldGoToADateAndOpenAnEvent_WhenTheViewIsAgenda()
    {
        var opened = new List<Booking>();
        Booking[] bookings = [new("Planning", At(25, 9), At(25, 10))];
        var scheduler = RenderAgenda(bookings, parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking))).Tb().Scheduler();

        await scheduler.GoToAsync(new DateOnly(2026, 3, 27));
        await scheduler.OpenEventAsync("Planning");

        Assert.Equal(new DateOnly(2026, 3, 24), scheduler.Days[0]);
        Assert.Equal(["Planning"], scheduler.Events);
        Assert.Equal(bookings, opened);
    }

    [Fact]
    public async Task Driver_ShouldThrow_WhenSelectingInTheAgendaView()
    {
        var scheduler = RenderAgenda().Tb().Scheduler();

        var timed = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.SelectAsync(
            new DateTime(2026, 3, 10, 9, 0, 0), new DateTime(2026, 3, 10, 10, 0, 0)));
        var allDay = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.SelectAllDayAsync(new DateOnly(2026, 3, 10)));

        Assert.Contains("agenda", timed.Message);
        Assert.Contains("agenda", allDay.Message);
    }

    [Fact]
    public async Task Labels_ShouldWordTheAgendaAndItsOffer_WhenGiven()
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.Labels,
            new SchedulerLabels { Agenda = "List", ShowAgenda = "As a list", NoEvents = "Nothing planned" }));

        Assert.Equal("List", cut.Find("[data-part=views] [data-view=agenda]").TextContent.Trim());
        Assert.Equal("As a list", cut.Find("[data-part=show-agenda]").TextContent.Trim());
        await cut.Find("[data-part=show-agenda]").ClickAsync(new());
        Assert.Equal("Nothing planned", cut.Find("[data-part=empty]").TextContent);
    }

    [Fact]
    public void Render_ShouldLeaveOutOfPrintTheSlotsBeyondTheWorkingDayAndItsEvents_WhenAWeekHasEventsOutsideIt()
    {
        // The working day is 8:00 to 17:00, slots 16 to 33; the events widen it to 6:45 and 19:00.
        Booking[] bookings = [new("Early run", At(10, 6, 45), At(10, 7, 45)), new("Dinner", At(12, 18), At(12, 19))];

        var cut = RenderScheduler(bookings);

        var rows = cut.FindAll("[role=row]").Skip(2).ToList();
        Assert.Equal([.. Enumerable.Range(0, 13), .. Enumerable.Range(38, 10)], Enumerable.Range(0, rows.Count)
            .Where(slot => rows[slot].ClassList.Contains("tb-scheduler__row--unprinted")));
    }

    [Theory]
    [InlineData(SchedulerView.Week, 3)]
    [InlineData(SchedulerView.Month, 5)]
    [InlineData(SchedulerView.Agenda, 3)]
    [InlineData(SchedulerView.Timeline, 8)]
    public void Render_ShouldGiveEveryButtonOfAnEventItsToneClassAndAttributes_WhenGivenThem(SchedulerView view,
        int buttons)
    {
        var cut = RenderScheduler([new("Ranger day", At(10, 0), At(11, 0), AllDay: true),
            new("Walk", At(10, 9), At(10, 10)), new("Talk", At(10, 9), At(10, 10))], parameters => parameters
                .Add(scheduler => scheduler.View, view).Add(scheduler => scheduler.MonthEventRows, 2)
                .Add(scheduler => scheduler.Resources, [new("hall", "Hall")])
                .Add(scheduler => scheduler.ItemResource, _ => "hall").Add(scheduler => scheduler.TimelineDays, 1)
                .Add(scheduler => scheduler.ItemTone, _ => Tone.Success)
                .Add(scheduler => scheduler.ItemClass, _ => "public-event")
                .Add(scheduler => scheduler.ItemAttributes, _ => new Dictionary<string, object>
                {
                    ["data-kind"] = "public", ["data-context-key"] = "mine", ["class"] = "lost",
                }));

        var events = cut.FindAll("[data-part=event]");

        Assert.Equal(buttons, events.Count);
        Assert.All(events, item =>
        {
            Assert.Contains("tb-scheduler__event--success", item.ClassList);
            Assert.Contains("public-event", item.ClassList);
            Assert.DoesNotContain("lost", item.ClassList);
            Assert.Equal("public", item.GetAttribute("data-kind"));
            // The scheduler's own menu would open for it, with nothing in it.
            Assert.False(item.HasAttribute("data-context-key"));
        });
    }
}
