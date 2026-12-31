using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Trailblazor.Primitives;

namespace Trailblazor;

// Loading events through DataProvider, and what shows while they load or when a load fails.
public partial class TbScheduler<TEvent>
{
    private ElementReference _root;
    private CancellationTokenSource? _loading;
    private bool _busy;
    private Exception? _failure;
    private IEnumerable<TEvent> _loaded = [];
    private SchedulerRequest? _requested;
    private Func<SchedulerRequest, CancellationToken, Task<IEnumerable<TEvent>>>? _provider;

    /// <summary>Loads the events of the period on show, in place of <see cref="Items"/>, each time the period changes,
    /// and in the timeline as other rows scroll into view. A new request cancels the last one. When a load fails,
    /// the scheduler says so and offers to try again. Call <see cref="RefreshAsync"/> to load again, such as after the app
    /// saves an event.</summary>
    [Parameter]
    public Func<SchedulerRequest, CancellationToken, Task<IEnumerable<TEvent>>>? DataProvider { get; set; }

    /// <summary>Shown in place of the message "Couldn't load the events." and its Retry button when the
    /// <see cref="DataProvider"/> fails, given the exception and a way to retry. The failure is still announced with
    /// that message, so set <see cref="SchedulerLabels.LoadFailed"/> to match.</summary>
    [Parameter]
    public RenderFragment<SchedulerLoadFailure>? FailedContent { get; set; }

    /// <summary>Raised when the <see cref="DataProvider"/> fails. The failure is also logged as a warning, and counted
    /// in <c>trailblazor.control.failed</c> as <c>load</c> when the scheduler has a <see cref="TelemetryName"/>.
    /// </summary>
    [Parameter]
    public EventCallback<Exception> OnLoadFailed { get; set; }

    private string LoadFailedText => Labels.LoadFailed ?? Localizer[TbStrings.SchedulerLoadFailed];

    private string RetryText => Labels.Retry ?? Localizer[TbStrings.SchedulerRetry];

    // A quick load shows no progress bar, as a button's quick click shows no spinner.
    private string ProgressStyle
    {
        get
        {
            var busy = Services.GetRequiredService<IOptions<TrailblazorOptions>>().Value.Busy;
            return string.Create(CultureInfo.InvariantCulture, $"animation-delay: {busy.ShowDelay.TotalMilliseconds}ms");
        }
    }

    // Returns whether this load gave the events shown now, rather than failing or being replaced by a newer one.
    private async Task<bool> LoadAsync(bool force)
    {
        if (DataProvider is null)
        {
            // The app went back to Items, so whatever its provider was doing no longer counts.
            _loading?.Cancel();
            (_busy, _failure, _provider) = (false, null, null);
            return false;
        }

        // A lambda that uses a local is a new delegate on each render. After a failure it doesn't load again by itself,
        // or an app that renders in OnLoadFailed would retry without end.
        var request = Request;
        var sameProvider = DataProvider == _provider || _failure is not null && DataProvider.Method == _provider?.Method;
        if (!force && request == _requested && sameProvider)
        {
            return false;
        }

        // While the same period loads again, a failure stays in view, so its Retry button keeps focus.
        if (request != _requested)
        {
            _failure = null;
        }

        _requested = request;
        _provider = DataProvider;
        if (TryTakePrerenderedEvents(request))
        {
            return true;
        }

        _loading?.Cancel();
        var loading = _loading = new CancellationTokenSource();
        _busy = true;
        // Not every caller renders, such as a key that goes to another period.
        StateHasChanged();
        List<TEvent> loaded = [];
        Exception? failure = null;
        var call = Telemetry.StartCall(TelemetryName, "load");
        try
        {
            loaded = [.. await DataProvider(request, loading.Token)];
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        // A newer request took over, or the scheduler is gone, so whatever this one ended with is ignored.
        if (loading.IsCancellationRequested)
        {
            call?.Finish("canceled");
            return false;
        }

        (_busy, _failure) = (false, failure);
        if (failure is null)
        {
            call?.Finish("succeeded", loaded.Count);
            _loaded = loaded;
            return true;
        }

        call?.Finish("failed", failure: failure);
        Telemetry.Failed(TelemetryName, AriaLabel, "load", failure);
        Announcer.Polite(LoadFailedText);
        StateHasChanged();
        await OnLoadFailed.InvokeAsync(failure);
        return false;
    }

    // Once the events load, focus goes to the scheduler, since the button it was on is gone.
    private async Task RetryAsync(string? input)
    {
        Telemetry.Used(TelemetryName, "retry", input);
        var loaded = await LoadAsync(force: true);
        Place();
        StateHasChanged();
        if (loaded && !_disposed)
        {
            await _root.FocusAsync(preventScroll: true);
        }
    }
}
