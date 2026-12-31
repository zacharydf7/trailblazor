using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.Reflection;
using Microsoft.Extensions.Options;

namespace Trailblazor;

// The Trailblazor meter and its instruments, one set per app. The factory owns the meter, so the app's container
// disposes it, and each test's container gets its own.
internal sealed class TelemetryInstruments
{
    public const string MeterName = "Trailblazor";

    // The package's version, as OpenTelemetry's own instrumentation gives it: without the commit after the plus.
    public static readonly string? Version = typeof(TelemetryInstruments).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];

    // Seconds-sized buckets, since the OpenTelemetry SDK's defaults are sized for milliseconds. Same as ASP.NET Core's.
    public static readonly IReadOnlyList<double> LoadBuckets = [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5,
        5, 7.5, 10];

    // An interaction's time, with boundaries at 200 and 500 ms, where Interaction to Next Paint turns from good to
    // needing improvement and then to poor.
    public static readonly IReadOnlyList<double> InteractionBuckets = [0.025, 0.05, 0.075, 0.1, 0.15, 0.2, 0.3, 0.5,
        0.75, 1, 2.5, 5, 10];

    // People read and type in a dialog and a form, so their buckets reach half an hour.
    public static readonly IReadOnlyList<double> ReadingBuckets = [0.5, 1, 2, 5, 10, 30, 60, 120, 300, 600, 1800];

    public TelemetryInstruments(IMeterFactory meters, IOptions<TrailblazorOptions> options)
    {
        var meter = meters.Create(new MeterOptions(MeterName) { Version = Version });
        ControlsShown = meter.CreateCounter<long>("trailblazor.control.shown", "{control}",
            "Controls with a TelemetryName that rendered, counted once each.");
        ControlsUsed = meter.CreateCounter<long>("trailblazor.control.used", "{use}",
            "Uses of controls with a TelemetryName, such as clicks and choices.");
        ControlsFailed = meter.CreateCounter<long>("trailblazor.control.failed", "{failure}",
            "Loads, searches, exports, uploads, generated responses, extractions, copies, click handlers and error "
            + "boundaries' content that failed in controls with a TelemetryName.");
        LoadDuration = meter.CreateHistogram<double>("trailblazor.load.duration", "s",
            "How long loads, searches and other calls to the app's code took in controls with a TelemetryName, by "
            + "whether they succeeded or failed.", tags: null,
            new InstrumentAdvice<double> { HistogramBucketBoundaries = LoadBuckets });
        HandlerDuration = meter.CreateHistogram<double>("trailblazor.handler.duration", "s",
            "How long the app's click handlers took in controls with a TelemetryName, with error.type when one "
            + "threw.", tags: null, new InstrumentAdvice<double> { HistogramBucketBoundaries = LoadBuckets });
        InteractionDuration = meter.CreateHistogram<double>("trailblazor.interaction.duration", "s",
            "How long clicks on controls with a TelemetryName took to show on screen, timed in the browser from the "
            + "click to the paint after the app had handled it.", tags: null,
            new InstrumentAdvice<double> { HistogramBucketBoundaries = InteractionBuckets });
        DialogsClosed = meter.CreateCounter<long>("trailblazor.dialog.closed", "{dialog}",
            "Dialogs with a TelemetryName that closed, by how they closed.");
        DialogDuration = meter.CreateHistogram<double>("trailblazor.dialog.duration", "s",
            "How long dialogs with a TelemetryName stayed open, by how they closed.", tags: null,
            new InstrumentAdvice<double> { HistogramBucketBoundaries = ReadingBuckets });
        ToastsClosed = meter.CreateCounter<long>("trailblazor.toast.closed", "{toast}",
            "Toasts with a TelemetryName that closed, by how they closed.");
        FormsSubmitted = meter.CreateCounter<long>("trailblazor.form.submitted", "{submit}",
            "Submits of forms with a TelemetryName, valid or not.");
        FormsStarted = meter.CreateCounter<long>("trailblazor.form.started", "{form}",
            "Forms with a TelemetryName that people started to fill in.");
        FormsAbandoned = meter.CreateCounter<long>("trailblazor.form.abandoned", "{form}",
            "Forms with a TelemetryName that people started and then left without submitting them.");
        FormDuration = meter.CreateHistogram<double>("trailblazor.form.duration", "s",
            "How long forms with a TelemetryName took to fill in, from the first change to the submit that passed.",
            tags: null, new InstrumentAdvice<double> { HistogramBucketBoundaries = ReadingBuckets });
        FieldsInvalid = meter.CreateCounter<long>("trailblazor.field.invalid", "{field}",
            "Fields with a TelemetryName that had an error when their form was submitted.");
        meter.CreateObservableGauge("trailblazor.control.catalog",
            () => options.Value.Telemetry.Enabled ? Entries.Value : [], "{control}",
            "Controls with a TelemetryName that the app has, 1 each, whether or not they have been shown.");
    }

    private static readonly Lazy<Measurement<int>[]> Entries = new(() =>
    [
        .. AppAssemblies(AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.IsDynamic))
            .SelectMany(EntriesOf).DistinctBy(entry => (entry.Name, entry.Component))
            .Select(entry => new Measurement<int>(1, new(Telemetry.NameTag, entry.Name),
                new(Telemetry.ComponentTag, entry.Component))),
    ]);

    // An assembly loads only once its code runs, so a library nobody has reached yet is found through the references.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The catalog reports the controls it can find; "
        + "an assembly trimmed away has none to report.")]
    internal static List<Assembly> AppAssemblies(IEnumerable<Assembly> loaded)
    {
        var found = new List<Assembly>();
        var seen = new HashSet<string>();
        var waiting = new Queue<Assembly>(loaded);
        while (waiting.TryDequeue(out var assembly))
        {
            if (!seen.Add(assembly.FullName!) || IsFramework(assembly.GetName()))
            {
                continue;
            }

            found.Add(assembly);
            foreach (var name in assembly.GetReferencedAssemblies())
            {
                if (!seen.Contains(name.FullName) && !IsFramework(name) && Load(name) is { } referenced)
                {
                    waiting.Enqueue(referenced);
                }
            }
        }

        return found;
    }

    private static bool IsFramework(AssemblyName name) => name.Name is "mscorlib" or "netstandard"
        || name.Name?.StartsWith("System.", StringComparison.Ordinal) == true || name.Name == "System"
        || name.Name?.StartsWith("Microsoft.", StringComparison.Ordinal) == true;

    // A reference that isn't there yet, such as a WebAssembly assembly loaded lazily, stays out of the catalog.
    private static Assembly? Load(AssemblyName name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (Exception e) when (e is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            return null;
        }
    }

    // An assembly whose attributes can't be read, such as one naming a type that is missing, lists nothing.
    private static IEnumerable<TelemetryCatalogEntryAttribute> EntriesOf(Assembly assembly)
    {
        try
        {
            return assembly.GetCustomAttributes<TelemetryCatalogEntryAttribute>();
        }
        catch (Exception e) when (e is FileNotFoundException or FileLoadException or TypeLoadException)
        {
            return [];
        }
    }

    public Counter<long> ControlsShown { get; }

    public Counter<long> ControlsUsed { get; }

    public Counter<long> ControlsFailed { get; }

    public Histogram<double> LoadDuration { get; }

    public Histogram<double> HandlerDuration { get; }

    public Histogram<double> InteractionDuration { get; }

    public Counter<long> DialogsClosed { get; }

    public Histogram<double> DialogDuration { get; }

    public Counter<long> ToastsClosed { get; }

    public Counter<long> FormsSubmitted { get; }

    public Counter<long> FormsStarted { get; }

    public Counter<long> FormsAbandoned { get; }

    public Histogram<double> FormDuration { get; }

    public Counter<long> FieldsInvalid { get; }
}
