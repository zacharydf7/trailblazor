using System.Diagnostics;

namespace Trailblazor;

// Ends a span Telemetry.StartSpan started; safe on null, which StartSpan returns when it starts none.
internal static class TelemetrySpans
{
    // How the call went: succeeded, failed or canceled, and how many items came back. A failure records its type or
    // code only, since an exception's message may hold the app's data.
    public static void Finish(this Activity? span, string outcome, int? items, string? errorType)
    {
        if (span is null)
        {
            return;
        }

        span.SetTag(Telemetry.OutcomeTag, outcome);
        if (items is not null)
        {
            span.SetTag(Telemetry.ItemsTag, items);
        }

        if (errorType is not null)
        {
            span.SetTag(Telemetry.ErrorTypeTag, errorType).SetStatus(ActivityStatusCode.Error);
        }

        span.Dispose();
    }
}
