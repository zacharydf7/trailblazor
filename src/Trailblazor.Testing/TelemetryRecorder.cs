using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Testing;

/// <summary>Records what Trailblazor's components report in a bUnit test: the counts and durations of the
/// <c>Trailblazor</c> meter, and the spans of the <c>Trailblazor</c> source. Start it with
/// <c>this.CollectTelemetry()</c> and dispose of it to stop listening. Each read takes a control's
/// <c>TelemetryName</c> and returns what it reported since the recorder started, oldest first, with its tags.</summary>
/// <remarks>The counts come from the test's own <see cref="IMeterFactory"/>, and the spans are those started while the
/// test's own renderer was running a component, so other tests running alongside never show up in either, even with
/// the same <c>TelemetryName</c>.</remarks>
public sealed class TelemetryRecorder : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly MeterListener _meters;
    private readonly ActivityListener _spans;
    // Components report from the renderer's thread and from their loads while the test reads.
    private readonly Lock _lock = new();
    private ImmutableList<(string Instrument, string? Name, TelemetryMeasurement Measurement)> _measurements = [];
    private ImmutableList<Activity> _started = [];

    internal TelemetryRecorder(BunitContext context)
    {
        // The Trailblazor source serves the whole process, so a span is this test's when its renderer started it.
        _dispatcher = context.Renderer.Dispatcher;
        var factory = context.Services.GetRequiredService<IMeterFactory>();
        _meters = new()
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == TelemetryInstruments.MeterName && instrument.Meter.Scope == factory)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        _meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
        _meters.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
        _meters.Start();
        _spans = new()
        {
            // By name, since reading Telemetry.Spans here could create the source while this listener is being added.
            ShouldListenTo = source => source.Name == TelemetryInstruments.MeterName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => _dispatcher.CheckAccess()
                ? ActivitySamplingResult.AllDataAndRecorded : ActivitySamplingResult.None,
            ActivityStarted = Started,
        };
        ActivitySource.AddActivityListener(_spans);
    }

    /// <summary>Each time a control with this name counted as shown (<c>trailblazor.control.shown</c>).</summary>
    public IReadOnlyList<TelemetryMeasurement> Shown(string telemetryName) =>
        Read("trailblazor.control.shown", telemetryName);

    /// <summary>Each use of a control with this name (<c>trailblazor.control.used</c>), or only the uses with this
    /// <c>trailblazor.action</c>, such as <c>sort</c>, when <paramref name="action"/> is given.</summary>
    public IReadOnlyList<TelemetryMeasurement> Used(string telemetryName, string? action = null) =>
        Read("trailblazor.control.used", telemetryName, action);

    /// <summary>Each failure of a control with this name, such as a failed load, search, upload or copy
    /// (<c>trailblazor.control.failed</c>), or only those with this <c>trailblazor.action</c>, such as <c>load</c>,
    /// when <paramref name="action"/> is given, and its <see cref="TelemetryMeasurement.ErrorType"/> the exception's
    /// full type name when it threw.</summary>
    public IReadOnlyList<TelemetryMeasurement> Failed(string telemetryName, string? action = null) =>
        Read("trailblazor.control.failed", telemetryName, action);

    /// <summary>Each timed call of a control with this name, such as a load, search or upload
    /// (<c>trailblazor.load.duration</c>), or only those with this <c>trailblazor.action</c>, such as <c>search</c>,
    /// when <paramref name="action"/> is given: its
    /// <see cref="TelemetryMeasurement.Outcome"/> is <c>succeeded</c> or <c>failed</c>, its
    /// <see cref="TelemetryMeasurement.Value"/> how long it took, in seconds, and its
    /// <see cref="TelemetryMeasurement.ErrorType"/> the exception's full type name when it threw.</summary>
    public IReadOnlyList<TelemetryMeasurement> Loads(string telemetryName, string? action = null) =>
        Read("trailblazor.load.duration", telemetryName, action);

    /// <summary>Each run of the app's handler for a click on a control with this name, such as a button's
    /// <c>OnClick</c> (<c>trailblazor.handler.duration</c>), or only those with this <c>trailblazor.action</c> when
    /// <paramref name="action"/> is given: its <see cref="TelemetryMeasurement.Value"/> is how long it took, in
    /// seconds, and its <see cref="TelemetryMeasurement.ErrorType"/> the exception's type when it threw.</summary>
    public IReadOnlyList<TelemetryMeasurement> Handlers(string telemetryName, string? action = null) =>
        Read("trailblazor.handler.duration", telemetryName, action);

    /// <summary>Each close of a dialog with this name (<c>trailblazor.dialog.closed</c>), whose
    /// <see cref="TelemetryMeasurement.Outcome"/> says how it closed, such as <c>confirmed</c> or
    /// <c>closed_by_escape</c>.</summary>
    public IReadOnlyList<TelemetryMeasurement> DialogClosed(string telemetryName) =>
        Read("trailblazor.dialog.closed", telemetryName);

    /// <summary>Each submit of a form with this name (<c>trailblazor.form.submitted</c>), or only the valid or the
    /// invalid ones when <paramref name="valid"/> is given.</summary>
    public IReadOnlyList<TelemetryMeasurement> FormSubmitted(string telemetryName, bool? valid = null) =>
        Read("trailblazor.form.submitted", telemetryName, outcome: valid switch
        {
            true => "valid",
            false => "invalid",
            null => null,
        });

    /// <summary>Each span a control with this name started and ended, such as a data grid's
    /// <c>TbDataGrid load</c>, with its tags and status.</summary>
    public IReadOnlyList<Activity> Spans(string telemetryName) =>
    [
        .. _started.Where(span => span.IsStopped && Equals(span.GetTagItem(Telemetry.NameTag), telemetryName)),
    ];

    /// <summary>Stops listening. What was recorded can still be read.</summary>
    public void Dispose()
    {
        _meters.Dispose();
        _spans.Dispose();
    }

    private void Add(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var all = new Dictionary<string, object?>(tags.Length);
        foreach (var tag in tags)
        {
            all[tag.Key] = tag.Value;
        }

        var measurement = new TelemetryMeasurement(value, all);
        lock (_lock)
        {
            _measurements = _measurements.Add((instrument.Name, all.GetValueOrDefault(Telemetry.NameTag) as string,
                measurement));
        }
    }

    private void Started(Activity span)
    {
        if (_dispatcher.CheckAccess())
        {
            lock (_lock)
            {
                _started = _started.Add(span);
            }
        }
    }

    private List<TelemetryMeasurement> Read(string instrument, string telemetryName, string? action = null,
        string? outcome = null) =>
    [
        .. _measurements.Where(entry => entry.Instrument == instrument && entry.Name == telemetryName)
            .Select(entry => entry.Measurement)
            .Where(measurement => (action is null || measurement.Action == action)
                && (outcome is null || measurement.Outcome == outcome)),
    ];
}
