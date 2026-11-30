using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
#if (telemetry)
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
#endif
using Trailblazor;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddTrailblazor();
#if (telemetry)

// In Development the browser sends its counts to the app's server, which passes them on to the collector. Production
// needs an endpoint of its own that checks who is sending.
if (builder.HostEnvironment.IsDevelopment())
{
    builder.Services.AddOpenTelemetry()
        .WithMetrics(metrics => metrics
            .AddMeter("Trailblazor")
            .AddOtlpExporter(exporter =>
            {
                exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                var server = new Uri(builder.HostEnvironment.BaseAddress);
                exporter.Endpoint = new Uri(server, "_otlp/v1/metrics");
            }));
}

var host = builder.Build();
// WebAssembly runs no hosted services, so resolve the provider here to start OpenTelemetry listening.
host.Services.GetService<MeterProvider>();
await host.RunAsync();
#else

await builder.Build().RunAsync();
#endif
