using System.Diagnostics.Metrics;
using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Benchmarks;

// One count, as a component makes when it's used, with no listener and with one that takes every measurement.
[MemoryDiagnoser]
public class TelemetryBenchmarks
{
    private ServiceProvider? _services;
    private AsyncServiceScope _scope;
    private Telemetry? _telemetry;
    private MeterListener? _listener;
    private readonly string _name = "save-hike";
    private readonly Type _component = typeof(TbButton);

    [ParamsAllValues]
    public bool Listening { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _services = new ServiceCollection().AddTrailblazor().BuildServiceProvider();
        _scope = _services.CreateAsyncScope();
        _telemetry = _scope.ServiceProvider.GetRequiredService<Telemetry>();
        if (Listening)
        {
            _listener = new MeterListener
            {
                InstrumentPublished = (instrument, listener) =>
                {
                    if (instrument.Meter.Name == TelemetryInstruments.MeterName)
                    {
                        listener.EnableMeasurementEvents(instrument);
                    }
                },
            };
            _listener.SetMeasurementEventCallback<long>((_, _, _, _) => { });
            _listener.Start();
        }
    }

    [GlobalCleanup]
    public async Task Cleanup()
    {
        _listener?.Dispose();
        await _scope.DisposeAsync();
        await _services!.DisposeAsync();
    }

    [Benchmark]
    public void ControlUsed() => _telemetry!.ControlUsed(_name, _component, "click", "pointer");
}
