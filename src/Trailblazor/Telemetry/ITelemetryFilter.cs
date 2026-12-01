namespace Trailblazor;

/// <summary>Decides, each time a component reports, whether Trailblazor records it, such as to stop counting for a user
/// or customer who turned analytics off. Register one or more, scoped when the answer depends on the user, before or
/// after <c>AddTrailblazor</c>. Everything is recorded when none is registered, and nothing when any one says no.
/// </summary>
public interface ITelemetryFilter
{
    /// <summary>Whether to record this report: its counts, its time and its span. It never affects the app's log, so
    /// a failed load or search is still logged. It's asked only while something listens, and runs on every report
    /// then, so keep it fast.</summary>
    /// <param name="telemetryName">The reporting control's <c>TelemetryName</c>.</param>
    /// <param name="action">The report's <c>trailblazor.action</c>, such as <c>sort</c> or <c>load</c>, or null for
    /// a report without one, such as a control shown or a dialog closed.</param>
    bool ShouldRecord(string telemetryName, string? action);
}
