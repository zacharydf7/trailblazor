using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbSchedulerPrerenderTests : BunitContext
{
    private static readonly DateOnly June9 = new(2026, 6, 9);
    private readonly List<SchedulerRequest> _asked = [];
    private readonly FakeLogCollector _logs = new();
    private bool _failing;
    private BunitPersistentComponentState? _state;

    public TbSchedulerPrerenderTests()
    {
        this.AddTrailblazor();
        Services.AddSingleton<ILogger<TbScheduler<Talk>>>(new FakeLogger<TbScheduler<Talk>>(_logs));
    }

    public sealed record Talk(string Title, DateTimeOffset Start);

    private BunitPersistentComponentState State => _state ??= AddBunitPersistentComponentState();

    [Fact]
    public void PrerenderKey_ShouldShowTheKeptEventsAndNotAskAgain_WhenThePageTurnsInteractive()
    {
        Prerender();

        var cut = RenderTalks();

        Assert.Single(_asked);
        Assert.Equal(["Lichens"], Events(cut));
        Assert.Empty(cut.FindAll("[data-part=progress]"));
    }

    [Fact]
    public async Task PrerenderKey_ShouldAskAsUsual_WhenThePeriodChangesOrTheAppRefreshes()
    {
        Prerender();
        var cut = RenderTalks();

        await cut.Tb().Scheduler("Talks").GoToAsync(June9.AddDays(1));

        Assert.Equal([9, 10], _asked.Select(request => request.Start.Day));
        Assert.Empty(Events(cut));

        await cut.InvokeAsync(cut.Instance.RefreshAsync);
        Assert.Equal([9, 10, 10], _asked.Select(request => request.Start.Day));
    }

    [Theory]
    [InlineData("2026-06-10", "oak", "UTC")]
    [InlineData("2026-06-09", "elm", "UTC")]
    [InlineData("2026-06-09", "oak", "Asia/Tokyo")]
    public void PrerenderKey_ShouldAskTheProvider_WhenTheRequestDiffersFromThePrerenderedOne(string date, string room,
        string zone)
    {
        Prerender();

        RenderTalks(DateOnly.Parse(date, CultureInfo.InvariantCulture), room, TimeZoneInfo.FindSystemTimeZoneById(zone));

        Assert.Equal(2, _asked.Count);
    }

    [Fact]
    public void PrerenderKey_ShouldAskTheProvider_WhenAnotherResourcesKeyHasTheSameText()
    {
        Prerender(room: new Room(), roomName: "Oak room");

        RenderTalks(room: new Room(), roomName: "Elm room");

        Assert.Equal(2, _asked.Count);
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNothing_WhenThePrerenderedLoadFailed()
    {
        _failing = true;
        Prerender();
        _failing = false;

        var cut = RenderTalks();

        Assert.Equal(2, _asked.Count);
        Assert.Equal(["Lichens"], Events(cut));
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNothing_WhenTheSchedulerIsInteractiveAlready()
    {
        _ = State;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        RenderTalks();
        State.TriggerOnPersisting();

        RenderTalks();

        Assert.Equal(2, _asked.Count);
    }

    [Fact]
    public void PrerenderKey_ShouldAskAndWarn_WhenWhatWasKeptCannotBeRead()
    {
        State.Persist("talks", "not events");
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderTalks();

        Assert.Single(_asked);
        Assert.Equal(["Lichens"], Events(cut));
        Assert.Contains("couldn't read the events", Assert.Single(_logs.GetSnapshot()).Message);
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNothingAndWarn_WhenAnEventDoesNotComeBackFromJsonAsItWentIn() =>
        Assert.Contains("private setter", WarningFor(Closed.From(At(9)), closed => closed.Start));

    [Fact]
    public void PrerenderKey_ShouldKeepNothingAndWarn_WhenAnEventCannotBeReadFromJson() =>
        Assert.Contains("can't be written to JSON and read back", WarningFor(new Unreadable(At(9)), day => day.Start));

    [Fact]
    public void PrerenderKey_ShouldShowTheKeptSeriesAndNotAskAgain_WhenAnEventHoldsARecurrenceSeries()
    {
        _ = State;
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        RenderSeries();
        State.TriggerOnPersisting();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderSeries();

        Assert.Single(_asked);
        Assert.Equal(["Rounds"], cut.Tb().Scheduler("Rounds").Events);
    }

    // Rounds every day from June 1, shown on June 9.
    private IRenderedComponent<TbScheduler<Repeating>> RenderSeries() =>
        Render<TbScheduler<Repeating>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Rounds")
            .Add(scheduler => scheduler.View, SchedulerView.Day).Add(scheduler => scheduler.Date, June9)
            .Add(scheduler => scheduler.TimeZone, TimeZoneInfo.Utc)
            .Add(scheduler => scheduler.ItemStart, rounds => rounds.Start)
            .Add(scheduler => scheduler.ItemEnd, rounds => rounds.Start.AddHours(1))
            .Add(scheduler => scheduler.ItemText, _ => "Rounds")
            .Add(scheduler => scheduler.ItemRecurrence, rounds => rounds.Series)
            .Add(scheduler => scheduler.ItemOccurrence, (_, start, _) => new(start, null))
            .Add(scheduler => scheduler.PrerenderKey, "rounds")
            .Add(scheduler => scheduler.DataProvider, (request, _) =>
            {
                _asked.Add(request);
                return Task.FromResult<IEnumerable<Repeating>>([new(At(9).AddDays(-8), new(
                    Recurrence.Parse("FREQ=DAILY"), At(9).AddDays(-8), TimeSpan.FromHours(1), TimeZoneInfo.Utc))]);
            }));

    [Fact]
    public void PrerenderJson_ShouldKeepTheEventsThroughTheAppsMetadata_WhenItIsSet()
    {
        Prerender(MarkedJson.Default.Talk);

        var cut = RenderTalks(json: MarkedJson.Default.Talk);

        Assert.Single(_asked);
        Assert.Equal(["Lichens"], Events(cut));
    }

    [Fact]
    public void PrerenderJson_ShouldWriteTheEventsWithTheAppsMetadata_WhenItIsSet()
    {
        Prerender(MarkedJson.Default.Talk);

        Assert.True(State.TryTake<JsonElement>("talks", out var kept));
        Assert.Equal("~Lichens", kept.GetProperty("events")[0].GetProperty("title").GetString());
    }

    // Renders the scheduler as a static pass, keeps what it persists, and leaves the renderer interactive for the next.
    private void Prerender(JsonTypeInfo<Talk>? json = null, object? room = null, string roomName = "Room")
    {
        _ = State;
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        RenderTalks(room: room, json: json, roomName: roomName);
        State.TriggerOnPersisting();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    // Prerenders a page with this event, checks that nothing is kept, and returns the warning logged.
    private string WarningFor<TEvent>(TEvent given, Func<TEvent, DateTimeOffset> start)
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbScheduler<TEvent>>>(new FakeLogger<TbScheduler<TEvent>>(logs));
        _ = State;
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        Render<TbScheduler<TEvent>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Closures")
            .Add(scheduler => scheduler.Date, June9).Add(scheduler => scheduler.ItemStart, start)
            .Add(scheduler => scheduler.ItemEnd, item => start(item).AddHours(1))
            .Add(scheduler => scheduler.ItemText, _ => "Closed").Add(scheduler => scheduler.PrerenderKey, "closures")
            .Add(scheduler => scheduler.DataProvider, (_, _) => Task.FromResult<IEnumerable<TEvent>>([given])));

        State.TriggerOnPersisting();

        Assert.False(State.TryTake<JsonElement>("closures", out _));
        return Assert.Single(logs.GetSnapshot()).Message;
    }

    private static DateTimeOffset At(int hour) => new(June9.ToDateTime(new(hour, 0)), TimeSpan.Zero);

    private static IReadOnlyList<string> Events(IRenderedComponent<TbScheduler<Talk>> cut) =>
        cut.Tb().Scheduler("Talks").Events;

    private Task<IEnumerable<Talk>> LoadAsync(SchedulerRequest request, CancellationToken cancel)
    {
        _asked.Add(request);
        return _failing ? Task.FromException<IEnumerable<Talk>>(new InvalidOperationException("No talks today."))
            : Task.FromResult<IEnumerable<Talk>>([new("Lichens", At(10))]);
    }

    private IRenderedComponent<TbScheduler<Talk>> RenderTalks(DateOnly? date = null, object? room = null,
        TimeZoneInfo? zone = null, JsonTypeInfo<Talk>? json = null, string roomName = "Room") =>
        Render<TbScheduler<Talk>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Talks")
            .Add(scheduler => scheduler.View, SchedulerView.Day).Add(scheduler => scheduler.Date, date ?? June9)
            .Add(scheduler => scheduler.TimeZone, zone ?? TimeZoneInfo.Utc)
            .Add(scheduler => scheduler.Resources, [new(room ?? "oak", roomName)])
            .Add(scheduler => scheduler.ItemStart, talk => talk.Start)
            .Add(scheduler => scheduler.ItemEnd, talk => talk.Start.AddHours(1))
            .Add(scheduler => scheduler.ItemText, talk => talk.Title).Add(scheduler => scheduler.DataProvider, LoadAsync)
            .Add(scheduler => scheduler.PrerenderKey, "talks").Add(scheduler => scheduler.PrerenderJson, json));

    // Its text is only its type's name.
    private sealed class Room;

    private sealed class Closed
    {
        public DateTimeOffset Start { get; private set; }

        public static Closed From(DateTimeOffset start) => new() { Start = start };
    }

    // Its constructor's parameter matches no property, so JSON can't read it back.
    private sealed class Unreadable(DateTimeOffset opens)
    {
        public DateTimeOffset Start => opens;
    }

    private sealed record Repeating(DateTimeOffset Start, RecurrenceSeries? Series);
}
