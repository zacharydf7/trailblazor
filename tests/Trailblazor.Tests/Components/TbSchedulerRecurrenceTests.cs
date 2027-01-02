using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public sealed class TbSchedulerRecurrenceTests : BunitContext
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private readonly List<SchedulerMove<Booking>> _moves = [];
    private readonly List<RecurrenceScope?> _checked = [];

    public TbSchedulerRecurrenceTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        // Tuesday, March 10, 2026, 10:00 in New York; the week shown runs from Sunday, March 8.
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 14, 0, 0,
            TimeSpan.Zero)));
        this.AddTrailblazor();
    }

    public sealed record Booking(string Title, DateTimeOffset Start, DateTimeOffset End,
        RecurrenceSeries? Series = null);

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    // A time in New York in March 2026, after its clocks went forward on the 8th.
    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 3, day, hour, minute, 0, TimeSpan.FromHours(-4));

    // A stand-up every day at 9:00 for 15 minutes, from Monday, March 2, before the clocks went forward.
    private static readonly DateTimeOffset FirstStandup = new(2026, 3, 2, 9, 0, 0, TimeSpan.FromHours(-5));

    private static Booking Standup() => new("Standup", FirstStandup, FirstStandup.AddMinutes(15),
        new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY"), FirstStandup, TimeSpan.FromMinutes(15), NewYork));

    private IRenderedComponent<TbScheduler<Booking>> RenderScheduler(IEnumerable<Booking>? items,
        Action<SchedulerMove<Booking>>? onMove = null,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null) =>
        Render<TbScheduler<Booking>>(parameters =>
        {
            if (items is not null)
            {
                parameters.Add(scheduler => scheduler.Items, items);
            }

            parameters.Add(scheduler => scheduler.AriaLabel, "Team")
                .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
                .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
                .Add(scheduler => scheduler.ItemText, booking => booking.Title)
                .Add(scheduler => scheduler.TimeZone, NewYork)
                .Add(scheduler => scheduler.TelemetryName, "team")
                .Add(scheduler => scheduler.CanMove, move =>
                {
                    _checked.Add(move.Scope);
                    return Task.FromResult(MoveCheck.Allow);
                })
                .Add(scheduler => scheduler.OnMove, onMove ?? _moves.Add);
            if (configure is null)
            {
                Expanding(parameters);
            }
            else
            {
                configure(parameters);
            }
        });

    private SchedulerEvents Script() => JSInterop.Invocations["attachScheduler"].Select(call => call.Arguments[1])
        .OfType<DotNetObjectReference<SchedulerEvents>>().Last().Value;

    [Fact]
    public void ItemRecurrence_ShouldShowEachOccurrenceInThePeriodNamedAsRepeating_WhenItGivesASeries()
    {
        var cut = RenderScheduler([Standup(), new Booking("Review", At(10, 13), At(10, 14))]);

        var standups = cut.FindAll("[data-part=event][data-text=Standup]");
        Assert.Equal(7, standups.Count);
        Assert.All(standups, standup => Assert.EndsWith(", repeats", standup.GetAttribute("aria-label")));
        Assert.All(standups, standup => Assert.NotNull(standup.QuerySelector("[data-part=repeat]")));
        var review = cut.Find("[data-part=event][data-text=Review]");
        Assert.DoesNotContain("repeats", review.GetAttribute("aria-label"));
        Assert.Null(review.QuerySelector("[data-part=repeat]"));
    }

    [Fact]
    public void ItemRecurring_ShouldNameTheEventAsRepeating_WhenTheAppExpandsItsOwnSeries()
    {
        var cut = RenderScheduler([new Booking("Standup", At(10, 9), At(10, 9, 15))],
            configure: parameters => parameters.Add(scheduler => scheduler.ItemRecurring, _ => true)
                .Add(scheduler => scheduler.ItemTemplate, booking => builder => builder.AddContent(0, booking.Title)));

        var standup = cut.Find("[data-part=event]");

        Assert.Equal("Standup 9:00 AM to 9:15 AM, repeats",
            System.Text.RegularExpressions.Regex.Replace(standup.TextContent, @"\s+", " ").Trim());
        Assert.True(standup.HasAttribute("data-recurring"));
    }

    [Fact]
    public void ItemRecurrence_ShouldThrow_WhenItemOccurrenceIsMissing()
    {
        var error = Assert.Throws<ArgumentException>(() => RenderScheduler([Standup()],
            configure: parameters => parameters.Add(scheduler => scheduler.ItemRecurrence, booking => booking.Series)));

        Assert.Contains("ItemOccurrence", error.Message);
    }

    [Fact]
    public async Task DragAsync_ShouldAskTheScopeBeforeCanMoveAndPassItOn_WhenTheEventRepeats()
    {
        using var telemetry = this.CollectTelemetry();
        Render<DialogHost>();
        var standup = Standup();
        var cut = RenderScheduler([standup]);

        await cut.Tb().Scheduler("Team").DragAsync("Standup", new DateTime(2026, 3, 8, 10, 0, 0),
            RecurrenceScope.ThisAndFollowing);

        Assert.Equal([RecurrenceScope.ThisAndFollowing], _checked);
        var move = Assert.Single(_moves);
        Assert.Equal((RecurrenceScope.ThisAndFollowing, standup, At(8, 9)),
            (move.Scope, move.Series, move.OriginalStart));
        Assert.Equal((At(8, 10), At(8, 10, 15)), (move.Start, move.End));
        Assert.Equal([("move", "pointer")], telemetry.Used("team").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task MoveAsync_ShouldAnswerTheScopeAndMoveByKeys_WhenGivenAScope()
    {
        using var telemetry = this.CollectTelemetry();
        Render<DialogHost>();
        var cut = RenderScheduler([Standup()]);

        await cut.Tb().Scheduler("Team").MoveAsync("Standup", new DateOnly(2026, 3, 9), RecurrenceScope.AllEvents);

        var move = Assert.Single(_moves);
        Assert.Equal((RecurrenceScope.AllEvents, At(9, 9)), (move.Scope, move.Start));
        Assert.Equal([("move", "keyboard")], telemetry.Used("team").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task Drop_ShouldPutTheEventBackWithoutAskingCanMove_WhenTheScopeIsCanceled()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([Standup()]);
        var key = cut.Find("[data-part=event][data-text=Standup]").GetAttribute("data-key")!;

        var dropping = cut.InvokeAsync(() => Script().OnMove(key, new DateOnly(2026, 3, 8), 20, 0, -1, "keyboard"));
        var question = host.Tb().Dialog("Change Standup");
        await question.WaitForAsync();
        Assert.Equal("This event", host.Tb().RadioGroup("Events to change").Checked);
        await host.Tb().Button("Cancel").ClickAsync();
        await dropping;

        Assert.Empty(_checked);
        Assert.Empty(_moves);
        Assert.Equal("Standup put back.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldOpenTheOccurrenceOnTheDate_WhenTheMatchNamesADate()
    {
        var opened = new List<Booking>();
        var cut = RenderScheduler([Standup()], configure: parameters => Expanding(parameters)
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)));

        await cut.Tb().Scheduler("Team").OpenEventAsync(SchedulerEventMatch.On("Standup", new(2026, 3, 11)));

        Assert.Equal([At(11, 9)], opened.Select(booking => booking.Start));
    }

    [Fact]
    public async Task MoveAsync_ShouldMoveTheOccurrenceOnTheDate_WhenTheMatchNamesADate()
    {
        Render<DialogHost>();
        var cut = RenderScheduler([Standup()]);

        await cut.Tb().Scheduler("Team").MoveAsync(SchedulerEventMatch.On("Standup", new(2026, 3, 11)),
            new DateTime(2026, 3, 12, 15, 0, 0), RecurrenceScope.ThisEvent);

        var move = Assert.Single(_moves);
        Assert.Equal((RecurrenceScope.ThisEvent, At(11, 9), At(12, 15)), (move.Scope, move.OriginalStart, move.Start));
    }

    [Fact]
    public async Task OpenEventAsync_ShouldOpenTheEventThatStartsThen_WhenADayHasTwoWithTheText()
    {
        var opened = new List<Booking>();
        var cut = RenderScheduler([new("Review", At(10, 9), At(10, 10)), new("Review", At(10, 13, 30), At(10, 14))],
            configure: parameters => parameters
                .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)));

        await cut.Tb().Scheduler("Team").OpenEventAsync(
            SchedulerEventMatch.At("Review", new(2026, 3, 10, 13, 30, 0)));

        Assert.Equal([At(10, 13, 30)], opened.Select(booking => booking.Start));
    }

    [Fact]
    public async Task OpenEventAsync_ShouldSayWhenTheEventsWithTheTextStart_WhenNoneStartsThen()
    {
        var scheduler = RenderScheduler([Standup(), new Booking("Review", At(10, 13), At(10, 14))]).Tb()
            .Scheduler("Team");

        var date = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.OpenEventAsync(SchedulerEventMatch.On("Review", new(2026, 3, 11))));
        var time = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.MoveAsync(
            SchedulerEventMatch.At("Review", new(2026, 3, 10, 14, 0, 0)), new DateOnly(2026, 3, 12)));
        var text = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OpenEventAsync("Retro"));

        Assert.Equal("No event shown reads \"Review\" and starts on 2026-03-11. Events with that text start "
            + "2026-03-10 13:00.", date.Message);
        Assert.Equal("No event shown reads \"Review\" and starts at 2026-03-10 14:00. Events with that text start "
            + "2026-03-10 13:00.", time.Message);
        Assert.Equal("No event shown reads \"Retro\".", text.Message);
    }

    [Fact]
    public async Task MoveAsync_ShouldThrowAskingForAScope_WhenTheEventRepeatsAndNoneIsGiven()
    {
        var cut = RenderScheduler([Standup(), new Booking("Review", At(10, 13), At(10, 14))]);
        var scheduler = cut.Tb().Scheduler("Team");

        var repeating = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.MoveAsync("Standup", new DateTime(2026, 3, 8, 10, 0, 0)));
        var once = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.MoveAsync("Review", new DateTime(2026, 3, 10, 15, 0, 0), RecurrenceScope.ThisEvent));

        Assert.Contains("pass a RecurrenceScope", repeating.Message);
        Assert.Contains("doesn't repeat", once.Message);
    }

    [Fact]
    public async Task ChangeTime_ShouldAskTheScopeFirstAndPassItOn_WhenTheEventRepeats()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([Standup()]);
        var key = cut.Find("[data-part=event][data-text=Standup]").GetAttribute("data-key")!;

        var choosing = cut.Tb().ContextMenu("Event actions").On(key).ChooseAsync("Change time…");
        await host.Tb().Dialog("Change Standup").WaitForAsync();
        await host.Tb().RadioGroup("Events to change").ChooseAsync("All events");
        await host.Tb().Button("OK").ClickAsync();
        await host.Tb().Dialog("Change the time of Standup").WaitForAsync();
        await host.Tb().DateTimePicker("Start").ChooseAsync(new DateTime(2026, 3, 8, 8, 0, 0));
        await host.Tb().DateTimePicker("End").ChooseAsync(new DateTime(2026, 3, 8, 8, 15, 0));
        await host.Tb().Button("Save").ClickAsync();
        await choosing;

        Assert.Contains(RecurrenceScope.AllEvents, _checked);
        var move = Assert.Single(_moves);
        Assert.Equal((RecurrenceScope.AllEvents, At(8, 8)), (move.Scope, move.Start));
    }

    [Fact]
    public async Task ChangeTime_ShouldPassOnTheSeriesItWasOpenedFor_WhenTheAppGivesACopyOfTheSeriesWhileItAsks()
    {
        var host = Render<DialogHost>();
        var standup = Standup();
        var cut = RenderScheduler([standup]);
        var tuesday = cut.FindAll("[data-part=event][data-text=Standup]")
            .Single(each => each.GetAttribute("data-start") == "2026-03-10").GetAttribute("data-key")!;

        var choosing = cut.Tb().ContextMenu("Event actions").On(tuesday).ChooseAsync("Change time…");
        await host.Tb().Dialog("Change Standup").WaitForAsync();
        // The copy's occurrences are the same, so Tuesday's keeps its key, but the series isn't equal to the first.
        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items,
            [standup with { End = standup.End.AddMinutes(5) }]));
        await host.Tb().RadioGroup("Events to change").ChooseAsync("All events");
        await host.Tb().Button("OK").ClickAsync();
        await host.Tb().Dialog("Change the time of Standup").WaitForAsync();
        await host.Tb().DateTimePicker("Start").ChooseAsync(new DateTime(2026, 3, 10, 8, 0, 0));
        await host.Tb().DateTimePicker("End").ChooseAsync(new DateTime(2026, 3, 10, 8, 15, 0));
        await host.Tb().Button("Save").ClickAsync();
        await choosing;

        var move = Assert.Single(_moves);
        Assert.Equal((RecurrenceScope.AllEvents, standup, At(10, 9)), (move.Scope, move.Series, move.OriginalStart));
    }

    [Fact]
    public async Task ChangeTime_ShouldStopWithoutAskingTheTimes_WhenTheSeriesIsRemovedWhileItAsks()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([Standup()]);
        var key = cut.Find("[data-part=event][data-text=Standup]").GetAttribute("data-key")!;

        var choosing = cut.Tb().ContextMenu("Event actions").On(key).ChooseAsync("Change time…");
        await host.Tb().Dialog("Change Standup").WaitForAsync();
        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items, []));
        await host.Tb().Button("OK").ClickAsync();
        await choosing;

        Assert.DoesNotContain("Change the time of", host.Markup);
        Assert.Empty(_checked);
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task OnMove_ShouldShowTheSeriesAsTheAppSplitIt_WhenTheUserChangesThisAndFollowingEvents()
    {
        var host = Render<DialogHost>();
        List<Booking> items = [Standup()];
        var cut = RenderScheduler(items, move =>
        {
            var split = move.Series!.Series!.SplitAt(move.OriginalStart!.Value, move.Start, move.End);
            items.Remove(move.Series);
            items.Add(move.Series with { Series = split.Before });
            items.Add(move.Series with { Start = split.Following.Start, Series = split.Following });
        });

        // Tuesday's stand-up moves an hour later, so Sunday's and Monday's stay where they were.
        var tuesday = cut.FindAll("[data-part=event][data-text=Standup]")
            .Single(standup => standup.GetAttribute("data-start") == "2026-03-10").GetAttribute("data-key")!;
        var dropping = cut.InvokeAsync(() => Script().OnMove(tuesday, new DateOnly(2026, 3, 10), 20, 0, -1, "pointer"));
        await host.Tb().Dialog("Change Standup").WaitForAsync();
        await host.Tb().RadioGroup("Events to change").ChooseAsync("This and following events");
        await host.Tb().Button("OK").ClickAsync();
        await dropping;

        var starts = cut.FindAll("[data-part=event][data-text=Standup]")
            .Select(standup => (standup.GetAttribute("data-start"), standup.GetAttribute("data-start-slot")));
        Assert.Equal([("2026-03-08", "18"), ("2026-03-09", "18"), ("2026-03-10", "20"), ("2026-03-11", "20"),
            ("2026-03-12", "20"), ("2026-03-13", "20"), ("2026-03-14", "20")], starts.Order());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Drop_ShouldLetGoOfTheEvent_WhenTheScopeOfAMoveToAnotherResourceIsCanceledOrAnswered(bool answer)
    {
        var host = Render<DialogHost>();
        SchedulerResource[] rooms = [.. Enumerable.Range(0, 100).Select(room => new SchedulerResource($"r{room}",
            $"Room {room}"))];
        var cut = RenderScheduler([Standup()], configure: parameters => Expanding(parameters)
            .Add(scheduler => scheduler.View, SchedulerView.Timeline).Add(scheduler => scheduler.Resources, rooms)
            .Add(scheduler => scheduler.ItemResource, _ => "r0"));
        var key = cut.FindAll("[data-part=event][data-text=Standup]")[0].GetAttribute("data-key")!;

        await cut.InvokeAsync(() => Script().OnHold(key, true));
        var dropping = cut.InvokeAsync(() => Script().OnMove(key, new DateOnly(2026, 3, 10), 20, 0, 1, "pointer"));
        await host.Tb().Dialog("Change Standup").WaitForAsync();
        await host.Tb().Button(answer ? "OK" : "Cancel").ClickAsync();
        await dropping;
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 0, 40));

        // A held event stays drawn when its row scrolls away, so none drawn means the hold ended.
        Assert.Empty(cut.FindAll("[data-text=Standup]"));
        Assert.Equal(answer ? [(RecurrenceScope.ThisEvent, "r1")] : [],
            _moves.Select(move => (move.Scope, move.ResourceKey)));
    }

    [Fact]
    public async Task OnMove_ShouldShowWhatTheAppChangedOnTheSeries_WhenItsEventsAreClassesChangedInPlace()
    {
        Render<DialogHost>();
        var series = new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY"), FirstStandup, TimeSpan.FromMinutes(15),
            NewYork);
        var yoga = new Lesson("Yoga", FirstStandup, series);
        var cut = Render<TbScheduler<Lesson>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Team")
            .Add(scheduler => scheduler.ItemStart, lesson => lesson.Start)
            .Add(scheduler => scheduler.ItemEnd, lesson => lesson.Start.AddMinutes(15))
            .Add(scheduler => scheduler.ItemText, lesson => lesson.Title).Add(scheduler => scheduler.TimeZone, NewYork)
            .Add(scheduler => scheduler.Items, [yoga]).Add(scheduler => scheduler.ItemRecurrence, lesson => lesson.Series)
            .Add(scheduler => scheduler.ItemOccurrence, (lesson, start, _) => new Lesson(lesson.Title, start, null))
            // The app renames the series in place and leaves its times.
            .Add(scheduler => scheduler.OnMove, (SchedulerMove<Lesson> _) => yoga.Title = "Pilates"));

        await cut.Tb().Scheduler("Team").MoveAsync("Yoga", new DateOnly(2026, 3, 9), RecurrenceScope.AllEvents);

        Assert.Equal(7, cut.FindAll("[data-part=event][data-text=Pilates]").Count);
    }

    [Fact]
    public async Task ItemRecurrence_ShouldExpandTheSeriesTheDataProviderLoads_WhenUsedWithADataProvider()
    {
        Render<DialogHost>();
        var standup = Standup();
        var cut = RenderScheduler(null, configure: parameters => Expanding(parameters)
            .Add(scheduler => scheduler.DataProvider, (_, _) => Task.FromResult<IEnumerable<Booking>>([standup])));

        await cut.Tb().Scheduler("Team").MoveAsync("Standup", new DateOnly(2026, 3, 9), RecurrenceScope.ThisEvent);

        Assert.Equal(7, cut.FindAll("[data-part=event][data-text=Standup][data-recurring]").Count);
        var move = Assert.Single(_moves);
        Assert.Equal((RecurrenceScope.ThisEvent, standup), (move.Scope, move.Series));
    }

    private static ComponentParameterCollectionBuilder<TbScheduler<Booking>> Expanding(
        ComponentParameterCollectionBuilder<TbScheduler<Booking>> parameters) =>
        parameters.Add(scheduler => scheduler.ItemRecurrence, booking => booking.Series)
            .Add(scheduler => scheduler.ItemOccurrence,
                (booking, start, end) => booking with { Start = start, End = end, Series = null });

    // An event the app changes in place, unlike the records the other tests use.
    public sealed class Lesson(string title, DateTimeOffset start, RecurrenceSeries? series)
    {
        public string Title { get; set; } = title;

        public DateTimeOffset Start { get; } = start;

        public RecurrenceSeries? Series { get; } = series;
    }
}
