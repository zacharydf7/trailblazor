namespace Trailblazor.Testing;

/// <summary>One count or duration a Trailblazor component reported, as a <see cref="TelemetryRecorder"/> read
/// returns it.</summary>
public sealed class TelemetryMeasurement
{
    internal TelemetryMeasurement(double value, IReadOnlyDictionary<string, object?> tags) =>
        (Value, Tags) = (value, tags);

    /// <summary>The value recorded: 1 for a count, and the time in seconds for a duration, such as a load's.</summary>
    public double Value { get; }

    /// <summary>Every tag, by name, including <c>trailblazor.telemetry_name</c> and the app's own tags.</summary>
    public IReadOnlyDictionary<string, object?> Tags { get; }

    /// <summary>The <c>trailblazor.component</c> tag: the component's type, such as <c>TbButton</c>.</summary>
    public string? Component => Tag(Telemetry.ComponentTag);

    /// <summary>The <c>trailblazor.action</c> tag, such as <c>sort</c> or <c>load</c>, or null when the component
    /// gave none.</summary>
    public string? Action => Tag(Telemetry.ActionTag);

    /// <summary>The <c>trailblazor.input</c> tag, <c>pointer</c> or <c>keyboard</c>, or null when the component gave
    /// none.</summary>
    public string? Input => Tag(Telemetry.InputTag);

    /// <summary>The <c>trailblazor.outcome</c> tag, such as <c>succeeded</c>, <c>canceled</c> or <c>valid</c>, or null
    /// when the component gave none.</summary>
    public string? Outcome => Tag(Telemetry.OutcomeTag);

    /// <summary>The <c>error.type</c> tag: the full type name of the exception a failed call or click handler threw,
    /// such as <c>System.TimeoutException</c>, or null when nothing was thrown.</summary>
    public string? ErrorType => Tag(Telemetry.ErrorTypeTag);

    private string? Tag(string name) => Tags.GetValueOrDefault(name) as string;
}
