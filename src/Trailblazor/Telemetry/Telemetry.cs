using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Options;

namespace Trailblazor;

// What components call to report, with the app's own tags added. Scoped, so tags can depend on the user.
internal sealed class Telemetry(TelemetryInstruments instruments, IOptions<TrailblazorOptions> options,
    IEnumerable<ITelemetryTags> appTags, IEnumerable<ITelemetryFilter> filters)
{
    public const string NameTag = "trailblazor.telemetry_name";

    public const string ComponentTag = "trailblazor.component";

    public const string ActionTag = "trailblazor.action";

    public const string InputTag = "trailblazor.input";

    public const string OutcomeTag = "trailblazor.outcome";

    public const string ItemsTag = "trailblazor.items";

    public const string ErrorTypeTag = "error.type";

    public const string RenderModeTag = "trailblazor.render_mode";

    // The browser stops waiting for an answer to a click by then, and a longer time from it is refused.
    public static readonly TimeSpan LongestInteraction = TimeSpan.FromSeconds(10);

    // One source for the whole process, as ActivitySource is meant to be used; an app listens with AddSource.
    internal static readonly ActivitySource Spans = new(TelemetryInstruments.MeterName, TelemetryInstruments.Version);

    // Toasts come from a service, not a component, so they share one component name.
    private const string ToastComponent = "Toast";

    // The source of Blazor's own spans, such as the one around each event it dispatches.
    private const string BlazorSource = "Microsoft.AspNetCore.Components";

    // The labeled controls shown or used in this scope, by name, whose clicks the browser may time. The browser
    // could send any name, so only these are recorded, under the component the name was last seen on.
    private readonly ConcurrentDictionary<string, Type> _timed = new();

    public void ControlShown(string telemetryName, Type component)
    {
        Add(instruments.ControlsShown, 1, telemetryName, component);
        Timed(telemetryName, component);
    }

    public void ToastShown(string telemetryName) =>
        Add(instruments.ControlsShown, 1, telemetryName, ToastComponent);

    // A component with more than one thing to do, such as a grid that sorts and pages, says which it did, and
    // most uses say whether they came from a pointer or the keyboard.
    public void ControlUsed(string telemetryName, Type component, string? action = null, string? input = null)
    {
        Add(instruments.ControlsUsed, 1, telemetryName, component, (ActionTag, action), (InputTag, input));
        TagBlazorSpan(telemetryName, component, action);
        Timed(telemetryName, component);
    }

    // The action says what failed, such as a load or a search, and error.type the exception's type when one was thrown,
    // or the failure's code.
    public void ControlFailed(string telemetryName, Type component, string action, string? errorType) =>
        Add(instruments.ControlsFailed, 1, telemetryName, component, (ActionTag, action),
            (ErrorTypeTag, errorType));

    // A handler that threw is also a failure, unless it was canceled, which Blazor ignores; a timed-out HTTP call
    // still shows in the time. Both carry the exception's type only, since its message may hold the app's data.
    public void HandlerFinished(string telemetryName, Type component, string action, TimeSpan took,
        Exception? exception)
    {
        var errorType = exception?.GetType().FullName;
        Add(instruments.HandlerDuration, took.TotalSeconds, telemetryName, component, (ActionTag, action),
            (ErrorTypeTag, errorType));
        if (exception is not null and not OperationCanceledException)
        {
            Add(instruments.ControlsFailed, 1, telemetryName, component, (ActionTag, action),
                (ErrorTypeTag, errorType));
        }
    }

    // A click the browser timed, from the click to the paint after the app had handled it. The render mode tells a
    // round trip to the server apart from a render in the browser.
    public void InteractionFinished(string telemetryName, bool keyboard, TimeSpan took, string renderMode)
    {
        if (_timed.TryGetValue(telemetryName, out var component) && took >= TimeSpan.Zero && took <= LongestInteraction)
        {
            Add(instruments.InteractionDuration, took.TotalSeconds, telemetryName, component, (ActionTag, "click"),
                (InputTag, keyboard ? "keyboard" : "pointer"), (RenderModeTag, renderMode));
        }
    }

    public void LoadFinished(string telemetryName, Type component, string action, string outcome, TimeSpan took,
        string? errorType) =>
        Add(instruments.LoadDuration, took.TotalSeconds, telemetryName, component, (ActionTag, action),
            (OutcomeTag, outcome), (ErrorTypeTag, errorType));

    public void DialogClosed(string telemetryName, Type component, string outcome, TimeSpan open)
    {
        Add(instruments.DialogsClosed, 1, telemetryName, component, (OutcomeTag, outcome));
        Add(instruments.DialogDuration, open.TotalSeconds, telemetryName, component, (OutcomeTag, outcome));
    }

    public void ToastClosed(string telemetryName, string outcome) =>
        Add(instruments.ToastsClosed, 1, telemetryName, ToastComponent, (OutcomeTag, outcome));

    public void FormSubmitted(string telemetryName, Type component, bool valid) =>
        Add(instruments.FormsSubmitted, 1, telemetryName, component,
            (OutcomeTag, valid ? "valid" : "invalid"));

    public void FormStarted(string telemetryName, Type component) =>
        Add(instruments.FormsStarted, 1, telemetryName, component);

    public void FormAbandoned(string telemetryName, Type component) =>
        Add(instruments.FormsAbandoned, 1, telemetryName, component);

    public void FormFinished(string telemetryName, Type component, TimeSpan took) =>
        Add(instruments.FormDuration, took.TotalSeconds, telemetryName, component);

    public void FieldInvalid(string telemetryName, Type component) =>
        Add(instruments.FieldsInvalid, 1, telemetryName, component);

    // A span around a call to the app's data, such as a grid's DataProvider, so the app's own database or HTTP spans
    // nest under it. Nothing is started when no one listens.
    public Activity? StartSpan(string telemetryName, Type component, string action)
    {
        if (!Spans.HasListeners() || !options.Value.Telemetry.Enabled || !Records(telemetryName, action)
            || Spans.StartActivity($"{NameOf(component)} {action}") is not { } span)
        {
            return null;
        }

        span.SetTag(NameTag, telemetryName).SetTag(ComponentTag, NameOf(component)).SetTag(ActionTag, action);
        foreach (var source in appTags)
        {
            foreach (var tag in source.Tags)
            {
                span.SetTag(tag.Key, tag.Value);
            }
        }

        return span;
    }

    // Blazor names its span for an event after the handler it calls, which is Trailblazor's own, such as
    // TbButton.OnClickAsync; the tags name the feature instead.
    private void TagBlazorSpan(string telemetryName, Type component, string? action)
    {
        if (options.Value.Telemetry.Enabled && Activity.Current is { Source.Name: BlazorSource } span
            && Records(telemetryName, action))
        {
            span.SetTag(NameTag, telemetryName).SetTag(ComponentTag, NameOf(component)).SetTag(ActionTag, action);
        }
    }

    // Nothing is built when no one listens, the component's name included, so an unwatched control costs a check.
    private void Add<T>(Instrument<T> instrument, T value, string telemetryName, Type component,
        params ReadOnlySpan<(string Key, string? Value)> extra) where T : struct
    {
        if (Listens(instrument, telemetryName, extra))
        {
            Record(instrument, value, telemetryName, NameOf(component), extra);
        }
    }

    private void Add<T>(Instrument<T> instrument, T value, string telemetryName, string component,
        params ReadOnlySpan<(string Key, string? Value)> extra) where T : struct
    {
        if (Listens(instrument, telemetryName, extra))
        {
            Record(instrument, value, telemetryName, component, extra);
        }
    }

    private bool Listens(Instrument instrument, string telemetryName, ReadOnlySpan<(string Key, string? Value)> extra) =>
        instrument.Enabled && options.Value.Telemetry.Enabled && Records(telemetryName, ActionOf(extra));

    private void Record<T>(Instrument<T> instrument, T value, string telemetryName, string component,
        ReadOnlySpan<(string Key, string? Value)> extra) where T : struct
    {
        var tags = new TagList { { NameTag, telemetryName }, { ComponentTag, component } };
        foreach (var (key, tagValue) in extra)
        {
            if (tagValue is not null)
            {
                tags.Add(key, tagValue);
            }
        }

        foreach (var source in appTags)
        {
            foreach (var tag in source.Tags)
            {
                tags.Add(tag);
            }
        }

        switch (instrument)
        {
            case Counter<T> counter:
                counter.Add(value, tags);
                break;
            case Histogram<T> histogram:
                histogram.Record(value, tags);
                break;
        }
    }

    private void Timed(string telemetryName, Type component)
    {
        if (options.Value.Telemetry is { Enabled: true, TimeInteractions: true })
        {
            _timed[telemetryName] = component;
        }
    }

    // Every filter the app registers has to agree, and with none registered everything is recorded.
    public bool Records(string telemetryName, string? action)
    {
        foreach (var filter in filters)
        {
            if (!filter.ShouldRecord(telemetryName, action))
            {
                return false;
            }
        }

        return true;
    }

    private static string? ActionOf(ReadOnlySpan<(string Key, string? Value)> tags)
    {
        foreach (var (key, value) in tags)
        {
            if (key == ActionTag)
            {
                return value;
            }
        }

        return null;
    }

    // A generic component's type name ends in its arity, as TbSelect`1 does.
    internal static string NameOf(Type component) => component.Name.Split('`')[0];
}
