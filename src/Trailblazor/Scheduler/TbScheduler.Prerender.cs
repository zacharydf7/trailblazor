using System.Globalization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Trailblazor;

// Keeping the events that loaded while the page prerendered, to show once it's interactive.
public partial class TbScheduler<TEvent>
{
    private PersistingComponentStateSubscription? _keepsPrerendered;
    private bool _lookedForPrerendered;

    /// <summary>Keeps the events a <see cref="DataProvider"/> gave while the page prerendered, under this key, and
    /// shows them when the page turns interactive, so the provider isn't asked a second time and the events don't go
    /// away and come back. They're used only when the interactive scheduler's first request is for the same period and
    /// resources, so give it the same <see cref="Date"/>, <see cref="View"/> and <see cref="Resources"/> from its first
    /// interactive render, and set a <see cref="TimeZone"/> where the server's zone may differ from the browser's. The
    /// key must differ from every other key the page persists. The events must serialize to JSON and back: events that don't come back as
    /// they went in, as when a property has a private setter, aren't kept, and the scheduler logs a warning and asks
    /// the provider again. What is kept holds every public property of each event, and with WebAssembly or Auto
    /// rendering it is readable in the page. It does nothing for <see cref="Items"/>. The events go to JSON by
    /// reflection unless <see cref="PrerenderJson"/> is set. On Blazor Server, everything the page keeps, under all its
    /// keys together, has to fit in about 16 KB of JSON, or the page never turns interactive. To keep more, raise
    /// <c>HubOptions.MaximumReceiveMessageSize</c>.</summary>
    [Parameter]
    public string? PrerenderKey { get; set; }

    /// <summary>The JSON metadata the app's <c>JsonSerializerContext</c> generates for the event type, such as
    /// <c>AppJson.Default.Booking</c>. With it, the events kept under <see cref="PrerenderKey"/> are written and read
    /// without reflection, so trimming keeps what they need. They go to JSON with the context's options, such as its
    /// naming policy. It does nothing without a <see cref="PrerenderKey"/>.</summary>
    [Parameter]
    public JsonTypeInfo<TEvent>? PrerenderJson { get; set; }

    private PersistentComponentState? Persisted => Services.GetService<PersistentComponentState>();

    private ILogger? Logger => Services.GetService<ILogger<TbScheduler<TEvent>>>();

    // While the page prerenders, signs up to keep what this load gives. As the interactive scheduler starts, takes what
    // was kept, once, and says whether it answers the request.
    private bool TryTakePrerenderedEvents(SchedulerRequest request)
    {
        if (PrerenderKey is null || Persisted is not { } persisted)
        {
            return false;
        }

        if (!RendererInfo.IsInteractive)
        {
            _keepsPrerendered ??= persisted.RegisterOnPersisting(PersistEventsAsync);
            return false;
        }

        if (_lookedForPrerendered)
        {
            return false;
        }

        _lookedForPrerendered = true;
        try
        {
            if (!PrerenderedState.TryTake(persisted, PrerenderKey, PrerenderedJson.Default.PrerenderedEvents,
                out var kept) || kept.Asked != Written(request))
            {
                return false;
            }

            _loaded = [.. kept.Events.Select(item => PrerenderedState.Read(item, PrerenderJson))];
            return true;
        }
        catch (Exception exception) when (PrerenderedState.IsJsonFailure(exception))
        {
            Logger?.SchedulerKeptEventsUnreadable(exception, AriaLabel, PrerenderKey);
            return false;
        }
    }

    // The framework reads the callback's target to decide which render mode gets the state, so it must be this
    // component's own method.
    private Task PersistEventsAsync()
    {
        if (PrerenderKey is null || DataProvider is null || _requested is null || _busy || _failure is not null
            || Persisted is not { } persisted)
        {
            return Task.CompletedTask;
        }

        if (PrerenderedState.TryWrite(_loaded, PrerenderJson, out var events, out var failure))
        {
            PrerenderedState.Persist(persisted, PrerenderKey, new PrerenderedEvents(Written(_requested), events),
                PrerenderedJson.Default.PrerenderedEvents);
        }
        else
        {
            Logger?.SchedulerEventsNotKept(failure, AriaLabel, PrerenderKey, typeof(TEvent),
                PrerenderedState.Why(failure));
        }

        return Task.CompletedTask;
    }

    // The request as text. A resource's key may be any object, even one whose text is only its type's name, so the
    // resource's own name goes with it.
    private string Written(SchedulerRequest request) => string.Join('\n',
        [$"{request.Start.UtcDateTime:O}", $"{request.End.UtcDateTime:O}", .. request.ResourceKeys.Select(key =>
            string.Create(CultureInfo.InvariantCulture, $"{key} {ResourceName(key)}"))]);
}
