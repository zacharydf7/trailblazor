using System.Diagnostics;

namespace Trailblazor;

// A call to the app's code by a control with a TelemetryName, such as a grid's DataProvider or a search: a span while
// it runs, then how long it took in trailblazor.load.duration.
internal sealed class TelemetryCall(Telemetry service, string telemetryName, Type component, string action,
    TimeProvider time, Activity? span)
{
    private readonly long _started = time.GetTimestamp();

    // The outcome is succeeded, failed or canceled. A canceled call was replaced or left behind, so it isn't timed.
    public void Finish(string outcome, int? items = null, Exception? failure = null)
    {
        span.Finish(outcome, items, failure);
        if (outcome != "canceled")
        {
            service.LoadFinished(telemetryName, component, action, outcome == "failed" ? "failed" : "loaded",
                time.GetElapsedTime(_started));
        }
    }
}
