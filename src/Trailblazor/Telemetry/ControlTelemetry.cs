using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Trailblazor;

// What a control with a TelemetryName reports. The service is looked up only once a control has a name, so an unnamed
// control renders without AddTrailblazor, as controls always have.
internal sealed class ControlTelemetry(IServiceProvider services, Type component)
{
    private string? _shownAs;
    private Telemetry? _telemetry;
    private bool _lookedUp;

    // A control counts as shown once per name it takes, from its first interactive render; a static page never reports.
    public void Rendered(string? telemetryName)
    {
        if (telemetryName is not null && telemetryName != _shownAs)
        {
            _shownAs = telemetryName;
            Service?.ControlShown(telemetryName, component);
        }
    }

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
    public void Failed(string? telemetryName, string? label, string action, Exception exception)
    {
        services.GetService<ILoggerFactory>()?.CreateLogger(component).CallFailed(exception,
            Telemetry.NameOf(component), telemetryName ?? label ?? "(unnamed)", action);
        if (telemetryName is not null)
        {
            Service?.ControlFailed(telemetryName, component, action, exception);
        }
    }

    // A failure that throws nothing for the app to fix, such as a copy the browser refused, is counted but not logged,
    // and so is one that is logged elsewhere, such as an exception that still reaches the renderer.
    public void Failed(string? telemetryName, string action, Exception? exception = null)
    {
        if (telemetryName is not null)
        {
            Service?.ControlFailed(telemetryName, component, action, exception);
        }
    }

    // A call to the app's code, traced and timed for a control with a TelemetryName; Finish ends it.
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
    public Task InvokeAsync<T>(string? telemetryName, string action, EventCallback<T> handler, T arg) =>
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
    public string? Timed(string? telemetryName) =>
        telemetryName is not null && services.GetService<IOptions<TrailblazorOptions>>()?.Value.Telemetry is
            { Enabled: true, TimeInteractions: true } ? telemetryName : null;

    public void Invalid(string? telemetryName)
    {
        if (telemetryName is not null)
        {
            Service?.FieldInvalid(telemetryName, component);
        }
    }

    public void Submitted(string? telemetryName, bool valid)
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
