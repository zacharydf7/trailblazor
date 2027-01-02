using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public sealed class TbSchedulerResourceTests : BunitContext
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly DateOnly Tuesday = new(2026, 3, 10);
    private static readonly SchedulerResource[] Rooms = [new("a", "Room A"), new("b", "Room B"), new("c", "Room C")];
    private readonly List<SchedulerMove<Booking>> _moves = [];
    private readonly List<SchedulerSlot> _slots = [];

    public TbSchedulerResourceTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        // Tuesday, March 10, 2026, 10:00 in New York.
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 14, 0, 0,
            TimeSpan.Zero)));
        this.AddTrailblazor();
    }

    public sealed record Booking(string Title, string Room, DateTimeOffset Start, DateTimeOffset End);

    public sealed class Shift
    {
        public required string Title { get; init; }

        public required string Room { get; init; }

        public DateTimeOffset Start { get; set; }

        public DateTimeOffset End { get; set; }
    }

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    // A time in New York in March after its clocks went forward.
    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 3, day, hour, minute, 0, TimeSpan.FromHours(-4));

    private static SchedulerResource[] ManyRooms(int count) =>
        [.. Enumerable.Range(0, count).Select(room => new SchedulerResource(room, $"Room {room}"))];

    // Rooms keyed "r0", "r1" and so on, for bookings to name.
    private static SchedulerResource[] NamedRooms(int count) =>
        [.. Enumerable.Range(0, count).Select(room => new SchedulerResource($"r{room}", $"Room {room}"))];

    // A scheduler over rooms, by default the three, opening on Tuesday, March 10, with hour slots from 9:00 and a
    // two-day timeline.
    private IRenderedComponent<TbScheduler<Booking>> RenderScheduler(IEnumerable<Booking>? items = null,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null,
        SchedulerView view = SchedulerView.Timeline, IReadOnlyList<SchedulerResource>? rooms = null) =>
        Render<TbScheduler<Booking>>(parameters =>
        {
            parameters.Add(scheduler => scheduler.AriaLabel, "Room bookings")
                .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
                .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
                .Add(scheduler => scheduler.ItemText, booking => booking.Title)
                .Add(scheduler => scheduler.ItemResource, booking => booking.Room)
                .Add(scheduler => scheduler.Resources, rooms ?? Rooms).Add(scheduler => scheduler.TimeZone, NewYork)
                .Add(scheduler => scheduler.View, view).Add(scheduler => scheduler.TimelineDays, 2)
                .Add(scheduler => scheduler.SlotDuration, TimeSpan.FromHours(1))
                .Add(scheduler => scheduler.WorkDayStart, new TimeOnly(9, 0))
                .Add(scheduler => scheduler.OnMove, (SchedulerMove<Booking> move) => _moves.Add(move))
                .Add(scheduler => scheduler.OnSlotSelect, (SchedulerSlot slot) => _slots.Add(slot));
            if (items is not null)
            {
                parameters.Add(scheduler => scheduler.Items, items);
            }

            configure?.Invoke(parameters);
        });

    // What the scheduler handed its script, which calls it back as the keys, the pointer and the scrolling do.
    private SchedulerEvents Script() => JSInterop.Invocations["attachScheduler"].Select(call => call.Arguments[1])
        .OfType<DotNetObjectReference<SchedulerEvents>>().Last().Value;

    private static string KeyOf(IRenderedComponent<TbScheduler<Booking>> cut, string text) =>
        cut.Find($"[data-part=event][data-text='{text}']").GetAttribute("data-key")!;

    private static string? Attribute(IRenderedComponent<TbScheduler<Booking>> cut, string selector, string name) =>
        cut.Find(selector).GetAttribute(name);

    // ICU on Linux writes a narrow no-break space before AM and PM.
    private static string? Plain(string? text) => text?.Replace('\u202F', ' ');

    private static string[] Names(IRenderedComponent<TbScheduler<Booking>> cut) =>
        [.. cut.FindAll("[role=rowheader][data-part=resource]").Select(header => header.TextContent.Trim())];

    [Fact]
    public void Render_ShouldDrawARowPerResourceAndAColumnPerSlot_WhenTheViewIsTimeline()
    {
        var cut = RenderScheduler();

        Assert.Equal(("5", "49"), (Attribute(cut, "[role=grid]", "aria-rowcount"),
            Attribute(cut, "[role=grid]", "aria-colcount")));
        Assert.Equal(["Room A", "Room B", "Room C"], Names(cut));
        Assert.Equal(["3", "4", "5"], cut.FindAll("[role=row][data-resource]").Select(row => row.GetAttribute(
            "aria-rowindex")));
        // Only the slots near the working day's start are drawn, from 3:00 to 21:00 on the first day.
        Assert.Equal([("2", "24")], cut.FindAll("[role=columnheader][data-day]").Select(day =>
            (day.GetAttribute("aria-colindex"), day.GetAttribute("aria-colspan"))));
        Assert.Equal(("3", "21"), (Attribute(cut, "[data-slot-head]", "data-slot-head"),
            cut.FindAll("[data-slot-head]")[^1].GetAttribute("data-slot-head")));
        var cell = cut.Find("[role=row][data-resource='1'] [role=gridcell][aria-colindex='20']");
        Assert.Equal(("2026-03-10", "18", "1"), (cell.GetAttribute("data-date"), cell.GetAttribute("data-slot"),
            cell.GetAttribute("data-resource")));
        Assert.StartsWith("Room B, Tuesday, March 10, 2026, 6:00", cell.GetAttribute("aria-label"));
        Assert.Equal(("0", "9"), (Attribute(cut, "[data-home]", "data-resource"), Attribute(cut, "[data-home]",
            "data-slot")));
        var scheduler = cut.Tb().Scheduler();
        Assert.Equal([Tuesday, Tuesday.AddDays(1)], scheduler.Days);
        Assert.Equal(["Room A", "Room B", "Room C"], scheduler.Resources);
    }

    [Fact]
    public void Render_ShouldPutEachEventInItsResourcesRowAndListTheOverflowUnderPlusNMore_WhenEventsOverlap()
    {
        var cut = RenderScheduler([new("Planning", "a", At(10, 9, 30), At(10, 10, 30)), new("Review", "a",
            At(10, 9), At(10, 11)), new("Standup", "b", At(10, 9), At(10, 9, 30)),
            new("Lost", "z", At(10, 9), At(10, 10))],
            parameters => parameters.Add(scheduler => scheduler.TimelineEventRows, 1));

        var roomA = cut.Find("[role=row][data-resource='0']");
        Assert.Single(roomA.QuerySelectorAll(".tb-scheduler__event--timeline"));
        Assert.Equal([("+1", "+1 more"), ("+1", "+1 more")], roomA.QuerySelectorAll("[data-part=more]").Select(more =>
            (more.TextContent.Trim(), more.GetAttribute("aria-label"))));
        Assert.Equal(["Standup"], cut.FindAll("[role=row][data-resource='1'] .tb-scheduler__event--timeline")
            .Select(item => item.GetAttribute("data-text")));
        Assert.Empty(cut.FindAll("[data-text='Lost']"));
    }

    [Fact]
    public void Render_ShouldNameATimelineSlotByItsContent_WhenItShowsEvents()
    {
        var cut = RenderScheduler([new("Planning", "a", At(10, 9, 30), At(10, 10, 30)), new("Review", "a",
            At(10, 9), At(10, 11))], parameters => parameters.Add(scheduler => scheduler.TimelineEventRows, 1));
        var cells = Enumerable.Range(9, 3).Select(slot =>
            cut.Find($"[role=row][data-resource='0'] [role=gridcell][data-date='2026-03-10'][data-slot='{slot}']"))
            .ToList();

        // Review starts at 9:00, and Planning is hidden under "+1 more" at 9:00 and 10:00; nothing shows at 11:00.
        Assert.Equal([null, null, "Room A, Tuesday, March 10, 2026, 11:00 AM to 12:00 PM"],
            cells.Select(cell => Plain(cell.GetAttribute("aria-label"))));
        Assert.Equal(["Room A, Tuesday, March 10, 2026, 9:00 AM to 10:00 AM, 2 events",
            "Room A, Tuesday, March 10, 2026, 10:00 AM to 11:00 AM", null],
            cells.Select(cell => Plain(cell.FirstElementChild?.ClassList.Contains("tb-visually-hidden") == true
                ? cell.FirstElementChild.TextContent : null)));
    }

    [Fact]
    public async Task Render_ShouldDrawOnlyTheRowsNearTheViewAndAskForTheirResources_WhenTheScriptReportsAScroll()
    {
        var requests = new List<SchedulerRequest>();
        var rooms = ManyRooms(100);
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (request, _) =>
            {
                requests.Add(request);
                return Task.FromResult(Enumerable.Empty<Booking>());
            }), rooms: rooms);
        var first = Names(cut);
        var firstKeys = requests[^1].ResourceKeys;

        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 0, 10));

        Assert.Equal("102", Attribute(cut, "[role=grid]", "aria-rowcount"));
        Assert.Equal(7, first.Length);
        Assert.Equal(Enumerable.Range(0, 7).Cast<object>(), firstKeys);
        Assert.Equal(17, Names(cut).Length);
        Assert.Equal("50", Attribute(cut, "[role=row][data-resource]", "aria-rowindex"));
        Assert.Equal(Enumerable.Range(47, 17).Cast<object>(), requests[^1].ResourceKeys);
    }

    [Fact]
    public async Task Render_ShouldKeepTheDrawnRows_WhenTheViewStaysInsideThem()
    {
        var cut = RenderScheduler(rooms: ManyRooms(100));

        await cut.InvokeAsync(() => Script().OnWindow(1, 5, 0, 10));

        Assert.Equal("0,6", Attribute(cut, "[role=grid]", "data-row-window"));
    }

    [Fact]
    public async Task Render_ShouldMarkTheTimelineReady_WhenTheScriptFirstReportsItsView()
    {
        var cut = RenderScheduler();
        Assert.Null(Attribute(cut, "[role=grid]", "data-ready"));

        await cut.InvokeAsync(() => Script().OnWindow(0, 2, 9, 12));

        Assert.Equal("", Attribute(cut, "[role=grid]", "data-ready"));
    }

    [Fact]
    public void Render_ShouldBeReadyAndShowOnlyItsHeaders_WhenTheTimelineHasNoResources()
    {
        var cut = RenderScheduler(rooms: []);

        Assert.Equal(("", "2"), (Attribute(cut, "[role=grid]", "data-ready"),
            Attribute(cut, "[role=grid]", "aria-rowcount")));
        Assert.Empty(cut.FindAll("[role=row][data-resource]"));
    }

    [Fact]
    public async Task Render_ShouldDrawOnlyTheColumnsNearTheView_WhenTheScriptReportsAScrollAcross()
    {
        var cut = RenderScheduler();

        await cut.InvokeAsync(() => Script().OnWindow(0, 2, 40, 45));

        Assert.Equal("34,47", Attribute(cut, "[role=grid]", "data-column-window"));
        Assert.Equal([("26", "24")], cut.FindAll("[role=columnheader][data-day]").Select(day =>
            (day.GetAttribute("aria-colindex"), day.GetAttribute("aria-colspan"))));
        var cells = cut.FindAll("[role=row][data-resource='0'] [role=gridcell]");
        Assert.Equal((14, "36", "49", "2026-03-11", "10"), (cells.Count, cells[0].GetAttribute("aria-colindex"),
            cells[^1].GetAttribute("aria-colindex"), cells[0].GetAttribute("data-date"),
            cells[0].GetAttribute("data-slot")));
    }

    // Shows the timeline's days from 8:00 to 18:00.
    private static void ShortDay(ComponentParameterCollectionBuilder<TbScheduler<Booking>> parameters) =>
        parameters.Add(scheduler => scheduler.DayStart, new TimeOnly(8, 0))
            .Add(scheduler => scheduler.DayEnd, new TimeOnly(18, 0));

    private static string? FirstSlot(IRenderedComponent<TbScheduler<Booking>> cut) =>
        Attribute(cut, "[role=grid]", "data-first-slot");

    [Fact]
    public void DayStartAndDayEnd_ShouldLeaveOutTheOtherHoursUnlessAnEventNeedsThem_WhenTheViewIsTimeline()
    {
        Booking planning = new("Planning", "a", At(10, 10), At(10, 11));
        var cut = RenderScheduler([planning], ShortDay);

        Assert.Equal("21", Attribute(cut, "[role=grid]", "aria-colcount"));
        Assert.Equal("10", Attribute(cut, "[role=columnheader][data-day]", "aria-colspan"));
        Assert.StartsWith("8:00", cut.Find("[data-slot-head]").TextContent.Trim());
        Assert.Equal(("3", "9"), (Attribute(cut, "[data-home]", "aria-colindex"), Attribute(cut, "[data-home]",
            "data-slot")));

        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items,
            [planning, new("Cleaning", "b", At(11, 6), At(11, 7))]));

        Assert.Equal(("25", "6"), (Attribute(cut, "[role=grid]", "aria-colcount"), FirstSlot(cut)));
    }

    [Fact]
    public async Task Hours_ShouldStayTheWidestShown_WhenTheDataProviderLoadsOtherRowsUntilThePeriodChanges()
    {
        Booking early = new("Cleaning", "r50", At(10, 6), At(10, 7));
        var cut = RenderScheduler(configure: parameters =>
        {
            ShortDay(parameters);
            parameters.Add(scheduler => scheduler.DataProvider, (request, _) => Task.FromResult<IEnumerable<Booking>>(
                request.ResourceKeys.Contains("r50") ? [early] : []));
        }, rooms: NamedRooms(100));
        Assert.Equal("8", FirstSlot(cut));

        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 0, 10));
        Assert.Equal("6", FirstSlot(cut));
        await cut.InvokeAsync(() => Script().OnWindow(0, 5, 0, 10));
        Assert.Equal("6", FirstSlot(cut));

        cut.Render(parameters => parameters.Add(scheduler => scheduler.Date, Tuesday.AddDays(2)));
        Assert.Equal("8", FirstSlot(cut));
    }

    [Fact]
    public async Task Hours_ShouldWaitUntilTheEventIsLetGo_WhenAnotherNeedsMoreOfThemMeanwhile()
    {
        Booking planning = new("Planning", "a", At(10, 10), At(10, 11));
        var cut = RenderScheduler([planning], ShortDay);
        var key = KeyOf(cut, "Planning");

        await cut.InvokeAsync(() => Script().OnPickUp(key));
        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items,
            [planning, new("Cleaning", "b", At(10, 6), At(10, 7))]));
        Assert.Equal("8", FirstSlot(cut));
        await cut.InvokeAsync(() => Script().OnPutBack(key));

        Assert.Equal("6", FirstSlot(cut));
        Assert.Equal("10", cut.Find("[data-text='Planning']").Closest("[role=gridcell]")!.GetAttribute("data-slot"));
    }

    [Fact]
    public async Task Hours_ShouldChangeWithTheEventStillDrawn_WhenTheViewReachesOneLetGoOutsideIt()
    {
        Booking planning = new("Planning", "a", At(11, 12), At(11, 13));
        var cut = RenderScheduler([planning], ShortDay);
        await cut.InvokeAsync(() => Script().OnWindow(0, 2, 12, 16));
        var key = KeyOf(cut, "Planning");
        await cut.InvokeAsync(() => Script().OnPickUp(key));
        await cut.InvokeAsync(() => Script().OnWindow(0, 2, 0, 3));
        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items,
            [planning, new("Cleaning", "b", At(10, 1), At(10, 2))]));
        await cut.InvokeAsync(() => Script().OnPutBack(key));
        Assert.Equal("8", FirstSlot(cut));

        // The script counts these in the hours it still sees: Wednesday from 10:00 to 15:00.
        await cut.InvokeAsync(() => Script().OnWindow(0, 2, 12, 16));

        Assert.Equal("1", FirstSlot(cut));
        Assert.Single(cut.FindAll("[data-text='Planning']"));
    }

    [Fact]
    public async Task Driver_ShouldSayTheTimeIsNotShown_WhenAskedForAnHourTheTimelineLeavesOut()
    {
        var scheduler = RenderScheduler([new("Planning", "a", At(10, 10), At(10, 11))], ShortDay).Tb().Scheduler();

        var evening = new DateTime(2026, 3, 10, 19, 0, 0);

        foreach (var asked in new Func<Task>[]
        {
            () => scheduler.SelectAsync(evening.AddHours(-2), evening, "Room A"),
            () => scheduler.MoveAsync("Planning", new DateTime(2026, 3, 11, 7, 0, 0)),
            () => scheduler.ResizeAsync("Planning", evening),
        })
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(asked);
            Assert.StartsWith("That time isn't shown", exception.Message);
        }

        await scheduler.ResizeAsync("Planning", evening.AddHours(-1));
        Assert.Equal(At(10, 18), Assert.Single(_moves).End);
    }

    [Fact]
    public async Task ResizeAsync_ShouldMoveTheEndToASlotShown_WhenTheEventEndsInsideOne()
    {
        var scheduler = RenderScheduler([new("Planning", "a", At(10, 10), At(10, 10, 50))], ShortDay).Tb().Scheduler();

        await scheduler.ResizeAsync("Planning", new DateTime(2026, 3, 11, 8, 50, 0));
        Assert.Equal(At(11, 8, 50), Assert.Single(_moves).End);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.ResizeAsync("Planning", new DateTime(2026, 3, 10, 18, 0, 0)));
        Assert.StartsWith("That time isn't shown", error.Message);
    }

    [Fact]
    public async Task Render_ShouldKeepAPickedUpEventsRowAndCellDrawn_WhenTheViewScrollsAwayUntilItIsPutBack()
    {
        var cut = RenderScheduler([new("Planning", "r0", At(10, 10), At(10, 11))], rooms: NamedRooms(100));
        var key = KeyOf(cut, "Planning");

        await cut.InvokeAsync(() => Script().OnPickUp(key));
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 30, 40));

        Assert.Equal(("47,63", "24,46"), (Attribute(cut, "[role=grid]", "data-row-window"),
            Attribute(cut, "[role=grid]", "data-column-window")));
        var held = cut.Find("[role=row][data-resource='0'] [data-text='Planning']").Closest("[role=gridcell]")!;
        Assert.Equal(("12", "10"), (held.GetAttribute("aria-colindex"), held.GetAttribute("data-slot")));
        Assert.Equal(18, Names(cut).Length);

        await cut.InvokeAsync(() => Script().OnPutBack(key));
        await cut.InvokeAsync(() => Script().OnWindow(0, 10, 5, 15));
        await cut.InvokeAsync(() => Script().OnWindow(70, 80, 30, 40));

        Assert.Empty(cut.FindAll("[role=row][data-resource='0']"));
    }

    [Fact]
    public async Task Render_ShouldKeepADraggedEventDrawn_WhenTheViewScrollsAwayUntilTheDragEnds()
    {
        var cut = RenderScheduler([new("Planning", "r0", At(10, 10), At(10, 11))], rooms: NamedRooms(100));
        var key = KeyOf(cut, "Planning");

        await cut.InvokeAsync(() => Script().OnHold(key, true));
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 0, 10));

        Assert.Single(cut.FindAll("[role=row][data-resource='0'] [data-text='Planning']"));

        await cut.InvokeAsync(() => Script().OnHold(key, false));
        await cut.InvokeAsync(() => Script().OnWindow(70, 80, 0, 10));

        Assert.Empty(cut.FindAll("[data-text='Planning']"));
    }

    [Fact]
    public async Task OnMove_ShouldKeepTheEventDrawnUntilTheViewReachesIt_WhenAKeyboardDropFarFromItIsRefused()
    {
        var cut = RenderScheduler([new("Planning", "r0", At(10, 10), At(10, 11))], parameters => parameters.Add(
            scheduler => scheduler.CanMove, _ => Task.FromResult(MoveCheck.Refuse("Room 55 is closed"))),
            rooms: NamedRooms(100));
        var key = KeyOf(cut, "Planning");
        await cut.InvokeAsync(() => Script().OnPickUp(key));
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 30, 40));

        await cut.InvokeAsync(() => Script().OnMove(key, Tuesday, 10, 0, 55, "keyboard"));
        await cut.InvokeAsync(() => Script().OnWindow(52, 62, 5, 15));

        Assert.Empty(_moves);
        Assert.Single(cut.FindAll("[role=row][data-resource='0'] [data-text='Planning']"));

        await cut.InvokeAsync(() => Script().OnWindow(0, 10, 5, 15));
        await cut.InvokeAsync(() => Script().OnWindow(70, 80, 30, 40));

        Assert.Empty(cut.FindAll("[data-text='Planning']"));
    }

    [Fact]
    public async Task OnMove_ShouldLetGoAtOnce_WhenAKeyboardDropMovesAnEventThatKeepsItsKeyEarlierInItsRow()
    {
        // The app changes the event in place, so it keeps its key, and its new hours still cover the cell it was in.
        var shift = new Shift { Title = "Planning", Room = "r0", Start = At(10, 8), End = At(10, 20) };
        var cut = Render<TbScheduler<Shift>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Shifts")
            .Add(scheduler => scheduler.Items, [shift]).Add(scheduler => scheduler.ItemStart, each => each.Start)
            .Add(scheduler => scheduler.ItemEnd, each => each.End)
            .Add(scheduler => scheduler.ItemText, each => each.Title)
            .Add(scheduler => scheduler.ItemResource, each => each.Room)
            .Add(scheduler => scheduler.Resources, NamedRooms(100)).Add(scheduler => scheduler.TimeZone, NewYork)
            .Add(scheduler => scheduler.View, SchedulerView.Timeline).Add(scheduler => scheduler.TimelineDays, 2)
            .Add(scheduler => scheduler.SlotDuration, TimeSpan.FromHours(1))
            .Add(scheduler => scheduler.WorkDayStart, new TimeOnly(9, 0))
            .Add(scheduler => scheduler.OnMove, (SchedulerMove<Shift> move) =>
                (shift.Start, shift.End) = (move.Start, move.End)));
        var key = cut.Find("[data-part=event][data-text='Planning']").GetAttribute("data-key")!;
        await cut.InvokeAsync(() => Script().OnPickUp(key));
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 30, 40));

        await cut.InvokeAsync(() => Script().OnMove(key, Tuesday, 4, 0, 0, "keyboard"));

        Assert.Equal(At(10, 4), shift.Start);
        Assert.Empty(cut.FindAll("[role=row][data-resource='0']"));
    }

    [Fact]
    public async Task Render_ShouldLetGoOfAHeldEvent_WhenItLeavesTheItemsOrTheViewChanges()
    {
        Booking[] planning = [new("Planning", "r0", At(10, 10), At(10, 11))];
        var cut = RenderScheduler(planning, rooms: NamedRooms(100));
        await cut.InvokeAsync(() => Script().OnPickUp(KeyOf(cut, "Planning")));
        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items, Array.Empty<Booking>()));
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 30, 40));

        Assert.Empty(cut.FindAll("[role=row][data-resource='0']"));

        cut.Render(parameters => parameters.Add(scheduler => scheduler.Items, planning));
        await cut.InvokeAsync(() => Script().OnWindow(0, 10, 5, 15));
        await cut.InvokeAsync(() => Script().OnPickUp(KeyOf(cut, "Planning")));
        cut.Render(parameters => parameters.Add(scheduler => scheduler.View, SchedulerView.Week));
        cut.Render(parameters => parameters.Add(scheduler => scheduler.View, SchedulerView.Timeline));
        await cut.InvokeAsync(() => Script().OnWindow(50, 60, 30, 40));

        Assert.Empty(cut.FindAll("[role=row][data-resource='0']"));
    }

    [Fact]
    public async Task DataProvider_ShouldNotAskAgain_WhenOnlyTheColumnsChangeOrTheKeysStayTheSame()
    {
        var requests = new List<SchedulerRequest>();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (request, _) =>
            {
                requests.Add(request);
                return Task.FromResult(Enumerable.Empty<Booking>());
            }), rooms: ManyRooms(100));
        var asked = requests.Count;

        await cut.InvokeAsync(() => Script().OnWindow(0, 2, 30, 40));
        cut.Render(parameters => parameters.Add(scheduler => scheduler.TimelineEventRows, 1));

        Assert.Equal(asked, requests.Count);
    }

    [Fact]
    public void SchedulerRequest_ShouldEqualOneForTheSameKeysInAnotherList_WhenTheyAreInTheSameOrder()
    {
        var request = new SchedulerRequest(At(10, 0), At(11, 0)) { ResourceKeys = new List<object> { "a", "b" } };
        var same = new SchedulerRequest(At(10, 0), At(11, 0)) { ResourceKeys = new object[] { "a", "b" } };

        Assert.Equal(request, same);
        Assert.Equal(request.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(request, same with { ResourceKeys = ["b", "a"] });
    }

    [Fact]
    public void Render_ShouldLayAnAllDayEventInItsResourcesColumnOnEachDay_WhenResourceColumnsAreOn()
    {
        var cut = RenderScheduler([new("Offsite", "b", At(10, 0), At(12, 0))], parameters => parameters
            .Add(scheduler => scheduler.ResourceColumns, true)
            .Add(scheduler => scheduler.ItemAllDay, booking => booking.Title == "Offsite"), SchedulerView.Week);

        Assert.Equal([("2026-03-10", "1"), ("2026-03-11", "1")], cut.FindAll("[data-part=all-day]")
            .Where(cell => cell.QuerySelector("[data-text='Offsite']") is not null)
            .Select(cell => (cell.GetAttribute("data-date"), cell.GetAttribute("data-resource"))));
    }

    [Fact]
    public void Render_ShouldDrawAnAllDayEventAsABarOverItsDays_WhenTheViewIsTimeline()
    {
        var cut = RenderScheduler([new("Offsite", "b", At(10, 0), At(11, 0))], parameters => parameters
            .Add(scheduler => scheduler.ItemAllDay, booking => booking.Title == "Offsite"));

        var bar = cut.Find("[role=row][data-resource='1'] [data-text='Offsite']");
        Assert.Contains("--_tb-offset: -3; --_tb-span: 24", bar.GetAttribute("style"));
        Assert.Equal("3", bar.Closest("[role=gridcell]")!.GetAttribute("data-slot"));
    }

    [Fact]
    public void Render_ShouldNameThePagingButtonsByPeriod_WhenTheTimelineShowsOtherThanOneOrSevenDays()
    {
        var cut = RenderScheduler();

        Assert.Equal(("Previous period", "Next period"), (Attribute(cut, "[data-part=previous]", "aria-label"),
            Attribute(cut, "[data-part=next]", "aria-label")));
    }

    [Fact]
    public async Task PickUp_ShouldSayShiftWithLeftOrRightMovesTheEnd_WhenAResizableEventIsPickedUpInTheTimeline()
    {
        var cut = RenderScheduler([new("Planning", "a", At(10, 10), At(10, 11))]);

        await cut.InvokeAsync(() => Script().OnPickUp(KeyOf(cut, "Planning")));

        Assert.EndsWith("Shift with Left or Right Arrow moves its end.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldOpenAnEventFromASlotsPlusNMoreList_WhenItIsHiddenInTheTimeline()
    {
        var opened = new List<Booking>();
        var cut = RenderScheduler([new("Review", "a", At(10, 9), At(10, 11)), new("Planning", "a", At(10, 9, 30),
            At(10, 10, 30))], parameters => parameters.Add(scheduler => scheduler.TimelineEventRows, 1)
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)));

        await cut.Tb().Scheduler().OpenEventAsync("Planning");

        Assert.Equal(["Planning"], opened.Select(booking => booking.Title));
    }

    // On Room 90 of a hundred, far below the rows first drawn, and on Wednesday afternoon, past the columns first
    // drawn, which run from 3:00 to 21:00 on Tuesday.
    private static readonly Booking Far = new("Planning", "r90", At(11, 13), At(11, 14));

    [Fact]
    public async Task OpenEventAsync_ShouldReportTheViewAtTheEventsRowAndStartAndClickIt_WhenItIsNotDrawn()
    {
        var opened = new List<Booking>();
        var cut = RenderScheduler([Far], parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)), rooms: NamedRooms(100));
        Assert.Empty(cut.FindAll("[data-text='Planning']"));

        await cut.Tb().Scheduler().OpenEventAsync("Planning");

        Assert.Equal([Far], opened);
        Assert.Equal(("87,93", "31,43"), (Attribute(cut, "[role=grid]", "data-row-window"),
            Attribute(cut, "[role=grid]", "data-column-window")));
    }

    [Fact]
    public async Task MoveAsync_ShouldDrawTheEventAndMoveIt_WhenItIsNotDrawn()
    {
        var cut = RenderScheduler([Far], rooms: NamedRooms(100));

        await cut.Tb().Scheduler().MoveAsync("Planning", new DateTime(2026, 3, 11, 15, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((At(11, 15), At(11, 16)), (move.Start, move.End));
    }

    [Fact]
    public async Task DragAsync_ShouldDrawTheEventAndDropIt_WhenItIsNotDrawn()
    {
        var cut = RenderScheduler([Far], rooms: NamedRooms(100));

        await cut.Tb().Scheduler().DragAsync("Planning", new DateTime(2026, 3, 11, 10, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((At(11, 10), At(11, 11)), (move.Start, move.End));
    }

    [Fact]
    public async Task ResizeAsync_ShouldDrawTheEventAndMoveItsEnd_WhenItIsNotDrawn()
    {
        var cut = RenderScheduler([Far], rooms: NamedRooms(100));

        await cut.Tb().Scheduler().ResizeAsync("Planning", new DateTime(2026, 3, 11, 17, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((At(11, 13), At(11, 17), true), (move.Start, move.End, move.Resized));
    }

    [Fact]
    public async Task MoveToResourceAsync_ShouldDrawTheEventAndMoveItToTheResource_WhenItIsNotDrawn()
    {
        var cut = RenderScheduler([Far], rooms: NamedRooms(100));

        await cut.Tb().Scheduler().MoveToResourceAsync("Planning", "Room 91");

        var move = Assert.Single(_moves);
        Assert.Equal(("r91", At(11, 13), At(11, 14)), (move.ResourceKey, move.Start, move.End));
    }

    [Fact]
    public async Task OpenEventAsync_ShouldClickTheEventOnTheFirstRow_WhenEventsOnRowsNotDrawnShareItsText()
    {
        var opened = new List<Booking>();
        // Later than Far, so only the row order picks it.
        var upper = new Booking("Planning", "r20", At(11, 17), At(11, 18));
        var cut = RenderScheduler([Far, upper], parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)), rooms: NamedRooms(100));

        await cut.Tb().Scheduler().OpenEventAsync("Planning");

        Assert.Equal([upper], opened);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldDrawTheEventThatStartsOnTheDate_WhenARowAboveHasTheTextOnAnotherDay()
    {
        var opened = new List<Booking>();
        var tuesday = new Booking("Planning", "r20", At(10, 22), At(10, 23));
        var cut = RenderScheduler([Far, tuesday], parameters => parameters
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)), rooms: NamedRooms(100));

        await cut.Tb().Scheduler().OpenEventAsync(SchedulerEventMatch.On("Planning", new(2026, 3, 11)));

        Assert.Equal([Far], opened);
    }

    // A scheduler over 300 rooms whose events load through a data provider, for the rooms drawn only.
    private IRenderedComponent<TbScheduler<Booking>> RenderProvided(params Booking[] bookings) =>
        RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (request, _) => Task.FromResult(bookings.Where(booking => request.ResourceKeys.Contains(booking.Room)))),
            rooms: NamedRooms(300));

    // On Room 250, past the first walk step's hundred rows, which a data provider hasn't loaded.
    private static readonly Booking Unloaded = Far with { Room = "r250" };

    [Fact]
    public async Task OpenEventAsync_ShouldClickTheEventOnTheFirstRowItLoads_WhenADataProviderHasNotLoadedIt()
    {
        var opened = new List<Booking>();
        // Later than Unloaded, so only the row order picks it.
        var upper = new Booking("Planning", "r180", At(11, 17), At(11, 18));
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.DataProvider, (request, _) => Task.FromResult(new[] { Unloaded, upper }
                .Where(booking => request.ResourceKeys.Contains(booking.Room))))
            .Add(scheduler => scheduler.OnItemClick, (Booking booking) => opened.Add(booking)), rooms: NamedRooms(300));

        await cut.Tb().Scheduler().OpenEventAsync("Planning");

        Assert.Equal([upper], opened);
    }

    [Fact]
    public async Task MoveAsync_ShouldLoadTheEventsRowAndMoveIt_WhenADataProviderHasNotLoadedIt()
    {
        var cut = RenderProvided(Unloaded);

        await cut.Tb().Scheduler().MoveAsync("Planning", new DateTime(2026, 3, 11, 15, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal(("r250", At(11, 15), At(11, 16)), (move.ResourceKey, move.Start, move.End));
    }

    [Fact]
    public async Task DragAsync_ShouldLoadTheEventsRowAndDropIt_WhenADataProviderHasNotLoadedIt()
    {
        var cut = RenderProvided(Unloaded);

        await cut.Tb().Scheduler().DragAsync("Planning", new DateTime(2026, 3, 11, 10, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((At(11, 10), At(11, 11)), (move.Start, move.End));
    }

    [Fact]
    public async Task ResizeAsync_ShouldLoadTheEventsRowAndMoveItsEnd_WhenADataProviderHasNotLoadedIt()
    {
        var cut = RenderProvided(Unloaded);

        await cut.Tb().Scheduler().ResizeAsync("Planning", new DateTime(2026, 3, 11, 17, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((At(11, 13), At(11, 17), true), (move.Start, move.End, move.Resized));
    }

    [Fact]
    public async Task MoveToResourceAsync_ShouldLoadTheEventsRowAndMoveItToTheResource_WhenADataProviderHasNotLoadedIt()
    {
        var cut = RenderProvided(Unloaded);

        await cut.Tb().Scheduler().MoveToResourceAsync("Planning", "Room 251");

        var move = Assert.Single(_moves);
        Assert.Equal(("r251", At(11, 13), At(11, 14)), (move.ResourceKey, move.Start, move.End));
    }

    [Fact]
    public async Task MoveAsync_ShouldWalkPastTheTextOnAnotherDay_WhenTheMatchNamesADateADataProviderHasNotLoaded()
    {
        var cut = RenderProvided(Unloaded, new Booking("Planning", "r20", At(10, 22), At(10, 23)),
            new Booking("Planning", "r180", At(10, 17), At(10, 18)));

        await cut.Tb().Scheduler().MoveAsync(SchedulerEventMatch.On("Planning", new(2026, 3, 11)),
            new DateTime(2026, 3, 11, 15, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal(("r250", At(11, 15)), (move.ResourceKey, move.Start));
    }

    [Fact]
    public async Task OpenEventAsync_ShouldSayWhenTheEventsWithTheTextStart_WhenNoRowADataProviderLoadsHasTheMatch()
    {
        var scheduler = RenderProvided(Unloaded, new Booking("Planning", "r180", At(10, 17), At(10, 18))).Tb()
            .Scheduler();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.OpenEventAsync(SchedulerEventMatch.At("Planning", new(2026, 3, 11, 17, 0, 0))));

        Assert.Equal("No event reads \"Planning\" and starts at 2026-03-11 17:00 in any of the timeline's 300 rows, "
            + "with each row's events loaded from its DataProvider. Events with that text start 2026-03-10 17:00, "
            + "2026-03-11 13:00.", error.Message);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldNameTheRowsSearched_WhenNoRowADataProviderLoadsHasTheText()
    {
        var scheduler = RenderProvided(Unloaded).Tb().Scheduler();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OpenEventAsync("Review"));

        Assert.Equal("No event reads \"Review\" in any of the timeline's 300 rows, with each row's events loaded from "
            + "its DataProvider.", error.Message);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldThrowThePlainMessage_WhenATimelineWithADataProviderHasNoResources()
    {
        var scheduler = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) => Task.FromResult(Enumerable.Empty<Booking>())), rooms: []).Tb().Scheduler();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OpenEventAsync("Review"));

        Assert.Equal("No event shown reads \"Review\".", error.Message);
    }

    [Fact]
    public async Task Window_ShouldMarkTheGridBusyUntilTheNewRowsEventsLoad_WhenADataProviderLoadsThem()
    {
        var answers = new List<TaskCompletionSource<IEnumerable<Booking>>>();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) =>
            {
                answers.Add(new());
                return answers[^1].Task;
            }), rooms: NamedRooms(100));
        await cut.InvokeAsync(() => answers[0].SetResult([]));
        Assert.Null(Attribute(cut, "[role=grid]", "aria-busy"));

        var window = cut.InvokeAsync(() => Script().OnWindow(50, 60, 0, 10));

        Assert.Equal("true", Attribute(cut, "[role=grid]", "aria-busy"));
        Assert.Single(cut.FindAll("[role=row][data-resource='50']"));
        await cut.InvokeAsync(() => answers[^1].SetResult([new("Planning", "r50", At(10, 9), At(10, 10))]));
        await window;
        Assert.Null(Attribute(cut, "[role=grid]", "aria-busy"));
        Assert.Single(cut.FindAll("[data-text='Planning']"));
    }

    [Fact]
    public async Task Window_ShouldClearTheBusyMarkAndOfferToTryAgain_WhenTheNewRowsFailToLoad()
    {
        var answers = new List<TaskCompletionSource<IEnumerable<Booking>>>();
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider,
            (_, _) =>
            {
                answers.Add(new());
                return answers[^1].Task;
            }), rooms: NamedRooms(100));
        await cut.InvokeAsync(() => answers[0].SetResult([]));
        var window = cut.InvokeAsync(() => Script().OnWindow(50, 60, 0, 10));

        await cut.InvokeAsync(() => answers[^1].SetException(new HttpRequestException("Offline.")));
        await window;

        Assert.Null(Attribute(cut, "[role=grid]", "aria-busy"));
        var retry = cut.Find("[data-part=failed] [data-part=retry]").ClickAsync(new());
        await cut.InvokeAsync(() => answers[^1].SetResult([new("Planning", "r50", At(10, 9), At(10, 10))]));
        await retry;
        Assert.Single(cut.FindAll("[data-text='Planning']"));
    }

    [Fact]
    public async Task OpenEventAsync_ShouldThrowThePlainMessage_WhenNoEventInATimelineOfManyRowsHasTheText()
    {
        var scheduler = RenderScheduler([Far], rooms: NamedRooms(100)).Tb().Scheduler();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OpenEventAsync("Review"));

        Assert.Equal("No event shown reads \"Review\".", error.Message);
    }

    [Fact]
    public async Task OpenEventAsync_ShouldThrow_WhenNoEventInTheTimelineHasTheText()
    {
        var scheduler = RenderScheduler([new("Planning", "b", At(11, 13), At(11, 14))]).Tb().Scheduler();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OpenEventAsync("Review"));

        Assert.Equal("No event shown reads \"Review\".", error.Message);
    }

    [Fact]
    public void DataProvider_ShouldAskForEveryResource_WhenTheViewIsNotTheTimeline()
    {
        var requests = new List<SchedulerRequest>();
        RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.DataProvider, (request, _) =>
        {
            requests.Add(request);
            return Task.FromResult(Enumerable.Empty<Booking>());
        }), view: SchedulerView.Week);

        Assert.Equal(["a", "b", "c"], requests[^1].ResourceKeys);
    }

    [Fact]
    public void Render_ShouldSplitEachDayIntoAColumnPerResource_WhenResourceColumnsAreOn()
    {
        var cut = RenderScheduler([new("Planning", "a", At(10, 9), At(10, 10)), new("Review", "b", At(10, 9),
            At(10, 10))], parameters => parameters.Add(scheduler => scheduler.ResourceColumns, true),
            SchedulerView.Week);

        Assert.Equal("22", Attribute(cut, "[role=grid]", "aria-colcount"));
        Assert.Equal(("5", "3"), (Attribute(cut, "[role=columnheader][data-day='2026-03-09']", "aria-colindex"),
            Attribute(cut, "[role=columnheader][data-day='2026-03-09']", "aria-colspan")));
        var heads = cut.FindAll("[role=columnheader][data-part=resource][data-date='2026-03-10']");
        Assert.Equal([("Room A", "0", "8"), ("Room B", "1", "9"), ("Room C", "2", "10")], heads.Select(head =>
            (head.TextContent.Trim(), head.GetAttribute("data-resource"), head.GetAttribute("aria-colindex"))));
        Assert.Equal(["0", "1"], new[] { "Planning", "Review" }.Select(text =>
            cut.Find($"[data-text='{text}']").Closest("[role=gridcell]")!.GetAttribute("data-resource")));
        Assert.Equal(["Room A", "Room B", "Room C"], cut.Tb().Scheduler().Resources);
    }

    [Fact]
    public async Task MoveToResourceAsync_ShouldRaiseOnMoveWithTheNewResourceAndTheSameTimes_WhenInTheTimeline()
    {
        var cut = RenderScheduler([new("Planning", "a", At(10, 9), At(10, 10))]);

        await cut.Tb().Scheduler().MoveToResourceAsync("Planning", "Room C");

        var move = Assert.Single(_moves);
        Assert.Equal(("c", "a", At(10, 9), At(10, 10), false), (move.ResourceKey, move.OldResourceKey, move.Start,
            move.End, move.Resized));
        Assert.Contains("Room C", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task OnMove_ShouldMoveTheEventToTheColumnsResourceAndTime_WhenResourceColumnsAreOn()
    {
        var cut = RenderScheduler([new("Planning", "a", At(10, 9), At(10, 10))], parameters => parameters
            .Add(scheduler => scheduler.ResourceColumns, true), SchedulerView.Day);

        await cut.InvokeAsync(() => Script().OnMove(KeyOf(cut, "Planning"), Tuesday, 11, 0, 1, "pointer"));

        var move = Assert.Single(_moves);
        Assert.Equal(("b", "a", At(10, 11), At(10, 12)), (move.ResourceKey, move.OldResourceKey, move.Start, move.End));
    }

    [Fact]
    public async Task MoveToResourceAsync_ShouldThrow_WhenTheEventIsOnThatResourceOrNoneIsNamedSo()
    {
        var scheduler = RenderScheduler([new("Planning", "a", At(10, 9), At(10, 10))]).Tb().Scheduler();

        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.MoveToResourceAsync("Planning", "Room A"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.DragToResourceAsync("Planning", "Hall"));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task SelectAsync_ShouldGiveTheSlotTheResourcesKey_WhenAResourceIsNamed()
    {
        var scheduler = RenderScheduler().Tb().Scheduler();

        await scheduler.SelectAsync(new DateTime(2026, 3, 11, 13, 0, 0), new DateTime(2026, 3, 11, 15, 0, 0), "Room B");

        var slot = Assert.Single(_slots);
        Assert.Equal((At(11, 13), At(11, 15), "b"), (slot.Start, slot.End, slot.ResourceKey));
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.SelectAsync(
            new DateTime(2026, 3, 11, 13, 0, 0), new DateTime(2026, 3, 11, 14, 0, 0)));
    }

    [Fact]
    public async Task SelectAllDayAsync_ShouldGiveTheSlotTheResourcesKey_WhenAResourceIsNamed()
    {
        var scheduler = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.ResourceColumns,
            true), view: SchedulerView.Week).Tb().Scheduler();

        await scheduler.SelectAllDayAsync(Tuesday, "Room C");

        var slot = Assert.Single(_slots);
        Assert.Equal((true, "c"), (slot.AllDay, slot.ResourceKey));
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.SelectAllDayAsync(Tuesday));
    }

    [Fact]
    public async Task ChangeTime_ShouldMoveTheEventToTheResourceChosen_WhenSaved()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([new("Planning", "a", At(10, 9), At(10, 10))]);

        var choosing = cut.Tb().ContextMenu("Event actions").On(KeyOf(cut, "Planning")).ChooseAsync("Change time…");
        await host.Tb().Dialog("Change the time of Planning").WaitForAsync();
        await host.Tb().Select("Resource").ChooseAsync("Room B");
        await host.Tb().Button("Save").ClickAsync();
        await choosing;

        var move = Assert.Single(_moves);
        Assert.Equal(("b", "a", At(10, 9), At(10, 10)), (move.ResourceKey, move.OldResourceKey, move.Start, move.End));
    }
}
