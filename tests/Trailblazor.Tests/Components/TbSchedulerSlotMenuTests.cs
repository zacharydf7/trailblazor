using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public sealed class TbSchedulerSlotMenuTests : BunitContext
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private readonly List<SchedulerSlot> _booked = [];

    public TbSchedulerSlotMenuTests()
    {
        // Swedish writes a negative number with a minus sign of its own.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
        // Tuesday, March 10, 2026, 10:00 in New York.
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 14, 0, 0,
            TimeSpan.Zero)));
        this.AddTrailblazor();
    }

    private sealed record Booking(string Title, DateTimeOffset Start, DateTimeOffset End, string Room);

    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 3, day, hour, minute, 0, TimeSpan.FromHours(-4));

    private static RenderFragment Item(string text, EventCallback<MouseEventArgs> onClick = default) => builder =>
    {
        builder.OpenComponent<TbMenuItem>(0);
        builder.AddComponentParameter(1, nameof(TbMenuItem.OnClick), onClick);
        builder.AddComponentParameter(2, nameof(TbMenuItem.ChildContent),
            (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
    };

    private IRenderedComponent<TbScheduler<Booking>> RenderScheduler(bool slotMenu = true,
        Action<ComponentParameterCollectionBuilder<TbScheduler<Booking>>>? configure = null) =>
        Render<TbScheduler<Booking>>(parameters =>
        {
            parameters.Add(scheduler => scheduler.AriaLabel, "Room bookings")
                .Add(scheduler => scheduler.Items, [new Booking("Planning", At(10, 9), At(10, 10), "b")])
                .Add(scheduler => scheduler.ItemStart, booking => booking.Start)
                .Add(scheduler => scheduler.ItemEnd, booking => booking.End)
                .Add(scheduler => scheduler.ItemText, booking => booking.Title)
                .Add(scheduler => scheduler.TimeZone, NewYork);
            if (slotMenu)
            {
                parameters.Add(scheduler => scheduler.SlotMenuTemplate, slot => Item("Book",
                    EventCallback.Factory.Create<MouseEventArgs>(this, () => _booked.Add(slot))));
            }

            configure?.Invoke(parameters);
        });

    private static string? KeyOf(IRenderedComponent<TbScheduler<Booking>> cut, string selector) =>
        cut.Find(selector).GetAttribute("data-context-key");

    public static TheoryData<SchedulerView, bool, string, SchedulerSlot> Slots => new()
    {
        { SchedulerView.Week, false, "[data-date='2026-03-12'][data-slot='18']", new(At(12, 9), At(12, 9, 30), false) },
        { SchedulerView.Day, false, "[data-date='2026-03-10'][data-slot='-1']", new(At(10, 0), At(11, 0), true) },
        { SchedulerView.Month, false, "[data-date='2026-03-20'][data-slot='-1']", new(At(20, 0), At(21, 0), true) },
        { SchedulerView.Day, true, "[data-date='2026-03-10'][data-slot='47'][data-resource='1']",
            new(At(10, 23, 30), At(11, 0), false) { ResourceKey = "b" } },
        { SchedulerView.Timeline, true, "[data-date='2026-03-10'][data-slot='18'][data-resource='1']",
            new(At(10, 9), At(10, 9, 30), false) { ResourceKey = "b" } },
    };

    [Theory, MemberData(nameof(Slots))]
    public async Task SlotMenuTemplate_ShouldGetTheSlotTheMenuOpenedOn_WhenGiven(SchedulerView view, bool rooms,
        string cell, SchedulerSlot expected)
    {
        var cut = RenderScheduler(configure: parameters =>
        {
            parameters.Add(scheduler => scheduler.View, view).Add(scheduler => scheduler.Date, new DateOnly(2026, 3, 10));
            if (rooms)
            {
                parameters.Add(scheduler => scheduler.Resources, [new("a", "Aspen"), new("b", "Birch")])
                    .Add(scheduler => scheduler.ItemResource, booking => booking.Room)
                    .Add(scheduler => scheduler.ResourceColumns, true);
            }
        });

        await cut.Tb().ContextMenu("Calendar actions").On(KeyOf(cut, cell)!).ChooseAsync("Book");

        Assert.Equal([expected], _booked);
    }

    [Fact]
    public async Task SlotMenuTemplate_ShouldLeaveEventsTheirOwnMenu_WhenItemMenuTemplateGivesOne()
    {
        var cut = RenderScheduler(configure: parameters => parameters
            .Add(scheduler => scheduler.ItemMenuTemplate, booking => Item($"Delete {booking.Title}")));

        Assert.Equal(["Delete Planning"], await cut.Tb().ContextMenu("Calendar actions")
            .On(KeyOf(cut, "[data-part=event]")!).ItemsAsync());
    }

    [Fact]
    public void SlotMenuTemplate_ShouldNotOpenOnAnEvent_WhenTheEventHasNoMenu()
    {
        var cut = RenderScheduler();

        Assert.Equal("", KeyOf(cut, "[data-part=event]"));
        Assert.Null(cut.Find("[data-part=event]").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(SchedulerView.Week, "On a day or time, Shift+F10 opens its menu.")]
    [InlineData(SchedulerView.Agenda, null)]
    public void Render_ShouldDescribeTheKeysOnTheGrid_WhenItsSlotsHaveAMenu(SchedulerView view, string? expected)
    {
        var cut = RenderScheduler(configure: parameters => parameters.Add(scheduler => scheduler.View, view));

        var hint = cut.Find("[data-part=grid]").GetAttribute("aria-describedby");
        Assert.Equal(expected, hint is null ? null : cut.Find($"[id='{hint}']").TextContent);
    }

    [Fact]
    public void Render_ShouldLeaveSlotsWithoutAKey_WhenTheyHaveNoMenu()
    {
        var cut = RenderScheduler(slotMenu: false);

        Assert.Empty(cut.FindAll("[data-context-key]"));
        Assert.Null(cut.Find("[data-part=grid]").GetAttribute("aria-describedby"));
        Assert.Equal("Event actions", cut.Find("[role=menu]").GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData("slot:2026-03-32:1:1:")]
    [InlineData("slot:2026-03-10:one:1:")]
    [InlineData("slot:2026-03-10")]
    public async Task Menu_ShouldBeEmpty_WhenTheKeyNamesNoSlot(string key)
    {
        var cut = RenderScheduler();

        await cut.Find(".tb-context-menu").TriggerEventAsync("ontbcontextmenuopen",
            new Trailblazor.Internal.Events.ContextMenuOpenEventArgs { Key = key });

        Assert.Empty(cut.FindAll("[role=menuitem]"));
    }
}
