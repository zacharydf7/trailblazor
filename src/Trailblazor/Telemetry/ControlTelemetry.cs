using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Trailblazor;

/// <summary>Counts a control of your own, or of a package built on Trailblazor, through the <c>Trailblazor</c> meter,
/// as Trailblazor's components count themselves, under the <c>TelemetryName</c> the app gives it. Create one per
/// component instance, with the component's services and its type, whose name becomes <c>trailblazor.component</c>.
/// Every method does nothing for a null name, and nothing is recorded without <c>AddTrailblazor</c>, so a component
/// that uses it still renders in an app that never calls it. The app's <see cref="ITelemetryFilter"/>, its <see cref="ITelemetryTags"/> and
/// <see cref="TelemetrySettings.Enabled"/> apply as they do to Trailblazor's own.</summary>
/// <param name="services">The component's services, from <c>[Inject] IServiceProvider</c>.</param>
/// <param name="component">The component's type, usually <c>GetType()</c>.</param>
public sealed class ControlTelemetry(IServiceProvider services, Type component)
{
    private string? _shownAs;
    private Telemetry? _telemetry;
    private bool _lookedUp;

    /// <summary>Counts the control in <c>trailblazor.control.shown</c>, once per name it takes. Call it from
    /// <c>OnAfterRender</c>, which runs only on an interactive page, so a static page never counts.</summary>
    public void Rendered(string? telemetryName)
    {
        if (telemetryName is not null && telemetryName != _shownAs)
        {
            _shownAs = telemetryName;
            Service?.ControlShown(telemetryName, component);
        }
    }

    /// <summary>Counts a use in <c>trailblazor.control.used</c>, such as a click or a choice. A control with more than
    /// one thing to do says which in <paramref name="action"/>, such as <c>sort</c> or <c>page</c>, and
    /// <paramref name="input"/> can say whether a <c>pointer</c> or the <c>keyboard</c> made it.</summary>
    public void Used(string? telemetryName, string? action = null, string? input = null)
    {
        if (telemetryName is not null)
        {
            Service?.ControlUsed(telemetryName, component, action, input);
        }
    }

    // A failed load or search is logged for every control, since an app that binds no failure callback would never
    // hear of it otherwise, and counted for a control with a TelemetryName. The label names an unnamed control. The
    // app's filter applies only to the count: a user who opted out of analytics still has their failures logged.
    internal void Failed(string? telemetryName, string? label, string action, Exception exception)
    {
        services.GetService<ILoggerFactory>()?.CreateLogger(component).CallFailed(exception,
            Telemetry.NameOf(component), telemetryName ?? label ?? "(unnamed)", action);
        Failed(telemetryName, action, exception);
    }

    /// <summary>Counts a failure in <c>trailblazor.control.failed</c>, such as a load or a copy that failed, under
    /// <paramref name="action"/>. Only the type of <paramref name="exception"/> is recorded, as <c>error.type</c>,
    /// since its message may hold the app's data. Nothing is logged.</summary>
    public void Failed(string? telemetryName, string action, Exception? exception = null)
    {
        if (telemetryName is not null)
        {
            Service?.ControlFailed(telemetryName, component, action, exception?.GetType().FullName);
        }
    }

    /// <summary>Counts a failure that has a code instead of an exception, such as a document the browser couldn't
    /// open. <paramref name="errorType"/> is the code, such as <c>network</c>, recorded as <c>error.type</c>.</summary>
    public void FailedWithCode(string? telemetryName, string action, string errorType)
    {
        if (telemetryName is not null)
        {
            Service?.ControlFailed(telemetryName, component, action, errorType);
        }
    }

    /// <summary>Starts timing a call, such as a load or a search, under <paramref name="action"/>, in a span from the
    /// <c>Trailblazor</c> source when something listens. Returns null for a null name or without
    /// <c>AddTrailblazor</c>; <see cref="TelemetryCall.Finish(string, int?, Exception?)"/> ends it.</summary>
    public TelemetryCall? StartCall(string? telemetryName, string action)
    {
        if (telemetryName is null || Service is not { } service)
        {
            return null;
        }

        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var span = service.StartSpan(telemetryName, component, action);
        return new(service, telemetryName, component, action, time, span);
    }

    // The app's handler for a use, such as a button's OnClick, timed for a control with a TelemetryName. One that
    // throws still throws.
    internal Task InvokeAsync<T>(string? telemetryName, string action, EventCallback<T> handler, T arg) =>
        telemetryName is null || !handler.HasDelegate || Service is not { } service
            ? handler.InvokeAsync(arg) : TimeAsync(service, telemetryName, action, () => handler.InvokeAsync(arg));

    private async Task TimeAsync(Telemetry service, string telemetryName, string action, Func<Task> handler)
    {
        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var started = time.GetTimestamp();
        try
        {
            await handler();
        }
        catch (Exception exception)
        {
            service.HandlerFinished(telemetryName, component, action, time.GetElapsedTime(started), exception);
            throw;
        }

        service.HandlerFinished(telemetryName, component, action, time.GetElapsedTime(started), null);
    }

    // The data-tb-telemetry mark the browser times a labeled control's clicks by; null unless TimeInteractions is on.
    internal string? Timed(string? telemetryName) =>
        telemetryName is not null && services.GetService<IOptions<TrailblazorOptions>>()?.Value.Telemetry is
            { Enabled: true, TimeInteractions: true } ? telemetryName : null;

    internal void Invalid(string? telemetryName)
    {
        if (telemetryName is not null)
        {
            Service?.FieldInvalid(telemetryName, component);
        }
    }

    internal void Submitted(string? telemetryName, bool valid)
    {
        if (telemetryName is not null)
        {
            Service?.FormSubmitted(telemetryName, component, valid);
        }
    }

    private Telemetry? Service
    {
        get
        {
            if (!_lookedUp)
            {
                _lookedUp = true;
                _telemetry = services.GetService<Telemetry>();
            }

            return _telemetry;
        }
    }
}
