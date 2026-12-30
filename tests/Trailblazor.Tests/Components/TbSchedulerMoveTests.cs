using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public sealed class TbSchedulerMoveTests : BunitContext
{
    // New York's clocks went forward from 2:00 to 3:00 on Sunday, March 8, 2026.
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private readonly List<SchedulerMove<Booking>> _moves = [];

    public TbSchedulerMoveTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        // Tuesday, March 10, 2026, 10:00 in New York.
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 14, 0, 0,
            TimeSpan.Zero)));
        this.AddTrailblazor();
    }

    public sealed record Booking(string Title, DateTimeOffset Start, DateTimeOffset End, bool AllDay = false);

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    // A time in New York in March after its clocks went forward.
    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 3, day, hour, minute, 0, TimeSpan.FromHours(-4));

    private IRenderedComponent<TbScheduler<Booking>> RenderScheduler(IEnumerable<Booking> items,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null) =>
        Render<TbScheduler<Booking>>(parameters =>
        {
            parameters.Add(scheduler => scheduler.AriaLabel, "Room bookings")
                .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
                .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
                .Add(scheduler => scheduler.ItemText, booking => booking.Title)
                .Add(scheduler => scheduler.ItemAllDay, booking => booking.AllDay)
                .Add(scheduler => scheduler.TimeZone, NewYork).Add(scheduler => scheduler.Items, items)
                .Add(scheduler => scheduler.TelemetryName, "bookings")
                .Add(scheduler => scheduler.OnMove, (SchedulerMove<Booking> move) => _moves.Add(move));
            configure?.Invoke(parameters);
        });

    // What the scheduler handed its script, which calls it back as the keys and the pointer move events.
    private SchedulerEvents Script() => JSInterop.Invocations["attachScheduler"].Select(call => call.Arguments[1])
        .OfType<DotNetObjectReference<SchedulerEvents>>().Last().Value;

    private static string DescriptionOf(IRenderedComponent<TbScheduler<Booking>> cut, IElement item) =>
        cut.Find($"[id='{item.GetAttribute("aria-describedby")}']").TextContent;

    private static string KeyOf(IRenderedComponent<TbScheduler<Booking>> cut, string text) =>
        cut.Find($"[data-part=event][data-text='{text}']").GetAttribute("data-key")!;

    [Fact]
    public async Task MoveAsync_ShouldRaiseOnMoveKeepingTheOffsetInItsSlotAndItsLength_WhenAnEventMovesToAnotherDay()
    {
        using var telemetry = this.CollectTelemetry();
        var planning = new Booking("Planning", At(10, 9, 10), At(10, 10, 40));
        var cut = RenderScheduler([planning]);

        await cut.Tb().Scheduler().MoveAsync("Planning", new DateTime(2026, 3, 12, 14, 0, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((planning, At(12, 14, 10), At(12, 15, 40)), (move.Item, move.Start, move.End));
        Assert.Equal((At(10, 9, 10), At(10, 10, 40), false), (move.OldStart, move.OldEnd, move.Resized));
        Assert.Equal([("move", "keyboard")], telemetry.Used("bookings").Select(use => (use.Action, use.Input)));
        Assert.StartsWith("Planning moved to Thursday, March 12, 2026", Announcer.Polite[^1].Replace(' ', ' '));
    }

    [Fact]
    public async Task ResizeAsync_ShouldMoveOnlyTheEnd_WhenTheEndMovesToALaterSlot()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))]);

        await cut.Tb().Scheduler().ResizeAsync("Planning", new DateTime(2026, 3, 10, 11, 30, 0));

        var move = Assert.Single(_moves);
        Assert.Equal((At(10, 9), At(10, 11, 30), true), (move.Start, move.End, move.Resized));
        Assert.Equal([("resize", "keyboard")], telemetry.Used("bookings").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task ResizeAsync_ShouldEndAtTheTimeGiven_WhenTheEventIsNotAWholeNumberOfSlotsLong()
    {
        var cut = RenderScheduler([new Booking("Standup", At(10, 9), At(10, 9, 45))]);

        await cut.Tb().Scheduler().ResizeAsync("Standup", new DateTime(2026, 3, 10, 10, 45, 0));

        Assert.Equal(At(10, 10, 45), Assert.Single(_moves).End);
    }

    [Fact]
    public async Task DragAsync_ShouldCountThePointerAsTheInput_WhenAnEventIsDragged()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))]);

        await cut.Tb().Scheduler().DragAsync("Planning", new DateOnly(2026, 3, 11));

        Assert.Equal(At(11, 9), Assert.Single(_moves).Start);
        Assert.Equal([("move", "pointer")], telemetry.Used("bookings").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task MoveAsync_ShouldShiftTheDatesAsWritten_WhenAnAllDayEventMovesToAnotherDay()
    {
        var offsite = new Booking("Offsite", new(2026, 3, 10, 0, 0, 0, TimeSpan.Zero),
            new(2026, 3, 12, 0, 0, 0, TimeSpan.Zero), AllDay: true);
        var cut = RenderScheduler([offsite]);

        await cut.Tb().Scheduler().MoveAsync("Offsite", new DateOnly(2026, 3, 13));

        var move = Assert.Single(_moves);
        Assert.Equal((new DateTimeOffset(2026, 3, 13, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero)), (move.Start, move.End));
    }

    [Fact]
    public async Task MoveAsync_ShouldKeepTheTimeOfDay_WhenAnEventMovesToAnotherDayInTheMonthView()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9, 10), At(10, 10))],
            parameters => parameters.Add(scheduler => scheduler.View, SchedulerView.Month));

        await cut.Tb().Scheduler().MoveAsync("Planning", new DateOnly(2026, 3, 19));

        Assert.Equal((At(19, 9, 10), At(19, 10)), (_moves[0].Start, _moves[0].End));
    }

    [Fact]
    public async Task MoveAsync_ShouldLandAfterTheGapKeepingItsLength_WhenTheNewStartIsInAnHourTheClocksSkip()
    {
        var cut = RenderScheduler([new Booking("Backup", At(9, 2, 15), At(9, 3, 15))]);

        await cut.Tb().Scheduler().MoveAsync("Backup", new DateTime(2026, 3, 8, 2, 0, 0));

        Assert.Equal((At(8, 3, 15), At(8, 4, 15)), (_moves[0].Start, _moves[0].End));
    }

    [Fact]
    public async Task Drop_ShouldReadOutTheReasonAndCountARefusal_WhenCanMoveRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        var asked = new List<SchedulerMove<Booking>>();
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))], parameters => parameters
            .Add(scheduler => scheduler.CanMove, move =>
            {
                asked.Add(move);
                return Task.FromResult(MoveCheck.Refuse("Room 4 is booked then."));
            }));

        await cut.Tb().Scheduler().MoveAsync("Planning", new DateTime(2026, 3, 10, 13, 0, 0));

        Assert.Empty(_moves);
        Assert.Equal(At(10, 13), Assert.Single(asked).Start);
        Assert.Equal("Room 4 is booked then.", Announcer.Polite[^1]);
        Assert.Equal(["refuse"], telemetry.Used("bookings").Select(use => use.Action));
        Assert.Equal("", cut.Find("[role=grid]").GetAttribute("data-checks"));
    }

    [Fact]
    public async Task KeyboardPickUp_ShouldReadOutTheKeysEachPlaceAndThePutBack_WhenAnEventIsPickedUpMovedAndPutBack()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))]);
        var key = KeyOf(cut, "Planning");

        await cut.InvokeAsync(() => Script().OnPickUp(key));
        var check = await cut.InvokeAsync(() => Script().OnMoveStep(key, new DateOnly(2026, 3, 11), 18, 0, -1));
        await cut.InvokeAsync(() => Script().OnPutBack(key));

        Assert.True(check.Allowed);
        Assert.Equal(["Planning picked up. The arrow keys move it, Enter drops it and Escape puts it back. Shift with "
            + "Up or Down Arrow moves its end.", "Planning, Wednesday, March 11, 2026, 9:00 AM to 10:00 AM",
            "Planning put back."], Announcer.Polite.Select(text => text.Replace(' ', ' ')));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task MoveAsync_ShouldThrowAndMarkNothing_WhenItemMovableLeavesTheEventOut()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10)),
            new Booking("Holiday", At(11, 9), At(11, 10))], parameters => parameters
            .Add(scheduler => scheduler.ItemMovable, booking => booking.Title != "Holiday"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Scheduler().MoveAsync("Holiday", new DateTime(2026, 3, 12, 9, 0, 0)));

        Assert.Contains("can't move", error.Message);
        var holiday = cut.Find("[data-part=event][data-text='Holiday']");
        Assert.Equal((null, null), (holiday.GetAttribute("data-movable"), holiday.GetAttribute("data-context-key")));
        Assert.NotNull(cut.Find("[data-part=event][data-text='Planning']").GetAttribute("data-movable"));
    }

    [Fact]
    public async Task ResizeAsync_ShouldThrowAndDrawNoHandle_WhenResizableIsOff()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))],
            parameters => parameters.Add(scheduler => scheduler.Resizable, false));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Scheduler().ResizeAsync("Planning", new DateTime(2026, 3, 10, 11, 0, 0)));

        Assert.Contains("can't be resized", error.Message);
        Assert.Empty(cut.FindAll("[data-part=resize]"));
        Assert.Null(cut.Find("[data-part=event]").GetAttribute("data-resizable"));
    }

    [Fact]
    public void Render_ShouldDrawAHandleOnlyOnTheLastPieceOfATimedEvent_WhenItRunsPastMidnight()
    {
        var cut = RenderScheduler([new Booking("Night shift", At(10, 22), At(11, 6)),
            new Booking("Offsite", At(12, 0), At(13, 0), AllDay: true)]);

        var handles = cut.FindAll("[data-part=resize]");

        Assert.Equal(["2026-03-11"], handles.Select(handle => handle.Closest("[role=gridcell]")!.GetAttribute("data-date")));
    }

    [Fact]
    public void Render_ShouldMarkNothingMovable_WhenTheSchedulerHasNoOnMove()
    {
        var cut = Render<TbScheduler<Booking>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Rooms")
            .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
            .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
            .Add(scheduler => scheduler.ItemText, booking => booking.Title).Add(scheduler => scheduler.TimeZone, NewYork)
            .Add(scheduler => scheduler.Items, [new Booking("Planning", At(10, 9), At(10, 10))]));

        Assert.Empty(cut.FindAll("[data-movable], [data-context-key], [data-part=resize], [data-part=drop-reason]"));
        Assert.Null(cut.Find("[data-part=event]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Render_ShouldDescribeTheKeysOfEachMovableEvent_WhenItCanMove()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))]);

        Assert.Equal("Space picks it up to move it, and Shift+F10 opens its menu.",
            DescriptionOf(cut, cut.Find("[data-part=event]")));
    }

    [Fact]
    public async Task MoveAsync_ShouldThrow_WhenTheDayIsNotShownOrTheViewHasNoTimes()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))]);
        var scheduler = cut.Tb().Scheduler();

        var hidden = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.MoveAsync("Planning", new DateTime(2026, 3, 20, 9, 0, 0)));
        await scheduler.ShowViewAsync(SchedulerView.Month);
        var month = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.MoveAsync("Planning", new DateTime(2026, 3, 11, 9, 0, 0)));

        Assert.Contains("2026-03-20 isn't shown", hidden.Message);
        Assert.Contains("whole days", month.Message);
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task OnMove_ShouldLoadThePeriodAgain_WhenTheEventsComeFromADataProvider()
    {
        var saved = new Booking("Planning", At(10, 9), At(10, 10));
        var requests = 0;
        var cut = Render<TbScheduler<Booking>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Rooms")
            .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
            .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
            .Add(scheduler => scheduler.ItemText, booking => booking.Title).Add(scheduler => scheduler.TimeZone, NewYork)
            .Add(scheduler => scheduler.DataProvider, (_, _) =>
            {
                requests++;
                return Task.FromResult<IEnumerable<Booking>>([saved]);
            })
            .Add(scheduler => scheduler.OnMove, (SchedulerMove<Booking> move) =>
                saved = move.Item with { Start = move.Start, End = move.End }));

        await cut.Tb().Scheduler().MoveAsync("Planning", new DateTime(2026, 3, 12, 13, 0, 0));

        Assert.Equal(2, requests);
        Assert.Equal("2026-03-12", cut.Find("[data-part=event]").Closest("[role=gridcell]")!.GetAttribute("data-date"));
    }

    [Fact]
    public async Task ChangeTime_ShouldMoveTheEventToTheTimesTyped_WhenSaved()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))]);

        // The menu item's handler waits for the dialog's answer.
        var choosing = cut.Tb().ContextMenu("Event actions").On(KeyOf(cut, "Planning")).ChooseAsync("Change time…");
        var dialog = host.Tb().Dialog("Change the time of Planning");
        await dialog.WaitForAsync();
        await host.Tb().DateTimePicker("Start").ChooseAsync(new DateTime(2026, 3, 20, 13, 0, 0));
        await host.Tb().DateTimePicker("End").ChooseAsync(new DateTime(2026, 3, 20, 14, 30, 0));
        await host.Tb().Button("Save").ClickAsync();
        await choosing;

        var move = Assert.Single(_moves);
        Assert.Equal((At(20, 13), At(20, 14, 30), false), (move.Start, move.End, move.Resized));
    }

    [Fact]
    public async Task ChangeTime_ShouldStayOpenSayingWhy_WhenTheEndIsNotAfterTheStartOrCanMoveRefuses()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))], parameters => parameters
            .Add(scheduler => scheduler.CanMove, move => Task.FromResult(move.Start.Hour == 13
                ? MoveCheck.Refuse("Room 4 is booked then.") : MoveCheck.Allow)));
        _ = cut.Tb().ContextMenu("Event actions").On(KeyOf(cut, "Planning")).ChooseAsync("Change time…");
        var dialog = host.Tb().Dialog("Change the time of Planning");
        await dialog.WaitForAsync();

        await host.Tb().DateTimePicker("End").ChooseAsync(new DateTime(2026, 3, 10, 8, 0, 0));
        await host.Tb().Button("Save").ClickAsync();
        var order = host.Find("[data-part=error]").TextContent;
        await host.Tb().DateTimePicker("Start").ChooseAsync(new DateTime(2026, 3, 10, 13, 0, 0));
        await host.Tb().DateTimePicker("End").ChooseAsync(new DateTime(2026, 3, 10, 14, 0, 0));
        await host.Tb().Button("Save").ClickAsync();

        Assert.Contains("The end must come after the start.", order);
        Assert.Contains("Room 4 is booked then.", host.Find("[data-part=error]").TextContent);
        Assert.True(dialog.IsOpen);
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task Drop_ShouldPutTheEventBackWithoutAskingCanMove_WhenAnotherMoveIsStillRunning()
    {
        var (checking, asked) = (new TaskCompletionSource(), new List<string>());
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10)),
            new Booking("Review", At(10, 13), At(10, 14))], parameters => parameters
            .Add(scheduler => scheduler.CanMove, async move =>
            {
                asked.Add(move.Item.Title);
                await checking.Task;
                return MoveCheck.Allow;
            }));
        var (planning, review) = (KeyOf(cut, "Planning"), KeyOf(cut, "Review"));

        var first = cut.InvokeAsync(() => Script().OnMove(planning, new DateOnly(2026, 3, 11), 18, 0, -1, "pointer"));
        var second = cut.InvokeAsync(() => Script().OnMove(review, new DateOnly(2026, 3, 11), 26, 0, -1, "pointer"));
        checking.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(["Planning"], asked);
        Assert.Contains("Review put back.", Announcer.Polite);
    }

    [Fact]
    public void Render_ShouldGiveAnAgendaEventItsMenuAndNoPickUp_WhenItCanMove()
    {
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10))],
            parameters => parameters.Add(scheduler => scheduler.View, SchedulerView.Agenda));

        var planning = cut.Find("[data-part=event][data-text='Planning']");

        Assert.NotNull(planning.GetAttribute("data-context-key"));
        Assert.Null(planning.GetAttribute("data-movable"));
        Assert.Equal("Shift+F10 opens its menu.", DescriptionOf(cut, planning));
    }

    [Fact]
    public async Task ItemMenuTemplate_ShouldAddItsItemsToEveryEventsMenu_WhenGiven()
    {
        List<string> copied = [];
        var cut = RenderScheduler([new Booking("Planning", At(10, 9), At(10, 10)),
            new Booking("Locked", At(11, 9), At(11, 10))], parameters => parameters
                .Add(scheduler => scheduler.ItemMovable, booking => booking.Title != "Locked")
                .Add(scheduler => scheduler.ItemAttributes, booking => new Dictionary<string, object>
                {
                    ["data-kind"] = booking.Title, ["aria-describedby"] = "mine", ["data-key"] = "mine",
                })
                .Add(scheduler => scheduler.ItemMenuTemplate, booking => builder =>
                {
                    builder.OpenComponent<TbMenuItem>(0);
                    builder.AddComponentParameter(1, nameof(TbMenuItem.OnClick),
                        EventCallback.Factory.Create<MouseEventArgs>(this, () => copied.Add(booking.Title)));
                    builder.AddComponentParameter(2, nameof(TbMenuItem.ChildContent),
                        (RenderFragment)(content => content.AddContent(0, "Copy")));
                    builder.CloseComponent();
                }));
        var locked = cut.Find("[data-part=event][data-text=Locked]");
        var menu = cut.Tb().ContextMenu("Event actions");

        var movableItems = await menu.On(KeyOf(cut, "Planning")).ItemsAsync();
        var lockedItems = await menu.On(locked.GetAttribute("data-context-key")!).ItemsAsync();
        await menu.On(locked.GetAttribute("data-context-key")!).ChooseAsync("Copy");

        Assert.Equal(["Change time…", "Copy"], movableItems);
        Assert.Equal(["Copy"], lockedItems);
        Assert.Equal(["Locked"], copied);
        Assert.Equal("Shift+F10 opens its menu.", DescriptionOf(cut, locked));
        Assert.Equal("Locked", locked.GetAttribute("data-kind"));
        var planning = cut.Find("[data-part=event][data-text=Planning]");
        Assert.Equal("Space picks it up to move it, and Shift+F10 opens its menu.", DescriptionOf(cut, planning));
        Assert.Equal("Planning", planning.GetAttribute("data-kind"));
        Assert.Equal(planning.GetAttribute("data-context-key"), planning.GetAttribute("data-key"));
    }

    [Fact]
    public async Task ChangeTime_ShouldTakeTheFirstAndLastDay_WhenTheEventLastsAllDay()
    {
        var host = Render<DialogHost>();
        var cut = RenderScheduler([new Booking("Offsite", new(2026, 3, 10, 0, 0, 0, TimeSpan.Zero),
            new(2026, 3, 12, 0, 0, 0, TimeSpan.Zero), AllDay: true)]);
        var choosing = cut.Tb().ContextMenu("Event actions").On(KeyOf(cut, "Offsite")).ChooseAsync("Change time…");
        await host.Tb().Dialog("Change the time of Offsite").WaitForAsync();
        var (first, last) = (host.Tb().DatePicker("First day"), host.Tb().DatePicker("Last day"));
        var shown = (first.Value, last.Value);

        await last.ChooseAsync(new DateOnly(2026, 3, 9));
        await host.Tb().Button("Save").ClickAsync();
        var order = host.Find("[data-part=error]").TextContent;
        await first.ChooseAsync(new DateOnly(2026, 3, 16));
        await last.ChooseAsync(new DateOnly(2026, 3, 18));
        await host.Tb().Button("Save").ClickAsync();
        await choosing;

        Assert.Equal<(DateOnly?, DateOnly?)>((new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 11)), shown);
        Assert.Contains("The end must come after the start.", order);
        var move = Assert.Single(_moves);
        Assert.Equal((new DateTimeOffset(2026, 3, 16, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 19, 0, 0, 0, TimeSpan.Zero)), (move.Start, move.End));
    }
}
