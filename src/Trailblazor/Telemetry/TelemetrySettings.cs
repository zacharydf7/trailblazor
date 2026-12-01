namespace Trailblazor;

/// <summary>App-wide telemetry settings, set in <c>AddTrailblazor(options => ...)</c>. Trailblazor's components report
/// through a meter named <c>Trailblazor</c>, which records nothing until the app listens to it, such as with
/// <c>AddMeter("Trailblazor")</c> in its OpenTelemetry setup.</summary>
public sealed class TelemetrySettings
{
    /// <summary>Whether the components report at all. Defaults to true; turn it off for an app that listens to every
    /// meter but doesn't want its UI usage recorded.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Whether the browser times each click on a button, icon button, floating action button, menu item, tab
    /// or chip with a <c>TelemetryName</c>, and each choice in a single-selection list box with one, by a click or a
    /// key, from the click or key to the first paint after the app has handled it, and records the times in
    /// <c>trailblazor.interaction.duration</c>. Defaults to false. When on, <see cref="TbRoot"/> runs a
    /// script that sends the times to .NET in batches of up to 20, about 50 bytes plus the name for each click. It has
    /// no effect while <see cref="Enabled"/> is false. For WebAssembly or Auto, set it in the client's
    /// <c>AddTrailblazor</c> too.</summary>
    public bool TimeInteractions { get; set; }
}
