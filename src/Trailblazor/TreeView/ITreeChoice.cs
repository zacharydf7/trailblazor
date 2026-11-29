namespace Trailblazor;

// The tree select around a tree. It gets each row the user chooses in a single-selection tree, even one already
// selected, so it can close its popup when its current choice is clicked again.
internal interface ITreeChoice
{
    Task ChosenAsync(object key);

    // The tree inside has no TelemetryName, so it counts and traces its lazy loads as the tree select.
    ControlTelemetry Telemetry { get; }

    string? TelemetryName { get; }
}
