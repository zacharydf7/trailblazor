using System.Diagnostics;

namespace Trailblazor;

/// <summary>Times a call that a control with a <c>TelemetryName</c> makes, such as a load or a search.
/// <see cref="ControlTelemetry.StartCall"/> starts it: a span from the <c>Trailblazor</c> source while it runs, then
/// how long it took in <c>trailblazor.load.duration</c>. Finish it once, with how it went.</summary>
public sealed class TelemetryCall
{
    private readonly Telemetry _service;
    private readonly string _telemetryName;
    private readonly Type _component;
    private readonly string _action;
    private readonly TimeProvider _time;
    private readonly Activity? _span;
    private readonly long _started;

    internal TelemetryCall(Telemetry service, string telemetryName, Type component, string action, TimeProvider time,
        Activity? span)
    {
        (_service, _telemetryName, _component, _action, _time, _span) =
            (service, telemetryName, component, action, time, span);
        _started = time.GetTimestamp();
    }

    /// <summary>Ends the call. <paramref name="outcome"/> is <c>succeeded</c>, <c>failed</c> or <c>canceled</c>;
    /// <paramref name="items"/> is how many items came back, when that means something; and
    /// <paramref name="failure"/> is what a failed call threw, of which only the type is recorded, as
    /// <c>error.type</c>. A canceled call was replaced or left behind, so its time isn't recorded.</summary>
    public void Finish(string outcome, int? items = null, Exception? failure = null) =>
        Finish(outcome, items, failure?.GetType().FullName);

    /// <summary>Ends a call that failed without an exception, such as a load the browser refused.
    /// <paramref name="errorType"/> says why, in a short code such as <c>network</c>, recorded as
    /// <c>error.type</c>.</summary>
    public void FailedWithCode(string errorType) => Finish("failed", null, errorType);

    private void Finish(string outcome, int? items, string? errorType)
    {
        _span.Finish(outcome, items, errorType);
        if (outcome != "canceled")
        {
            _service.LoadFinished(_telemetryName, _component, _action, outcome, _time.GetElapsedTime(_started),
                errorType);
        }
    }
}
