#if (telemetry && UseWebAssembly)
using Microsoft.AspNetCore.Mvc;
#endif
#if (telemetry)
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
#endif
using Trailblazor;
using TrailblazorApp.Components;

var builder = WebApplication.CreateBuilder(args);

#if (UseServer && UseWebAssembly)
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();
#elif (UseServer)
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
#else
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();
#endif
builder.Services.AddTrailblazor();
#if (telemetry)

// Trailblazor's counts and traces, sent to the collector that OTEL_EXPORTER_OTLP_ENDPOINT names.
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics.AddMeter("Trailblazor").AddOtlpExporter())
    .WithTracing(tracing => tracing.AddSource("Trailblazor").AddOtlpExporter());
#endif
#if (telemetry && UseWebAssembly)
builder.Services.AddHttpClient("otlp", client => client.Timeout = TimeSpan.FromSeconds(5)).RemoveAllLoggers();
#endif

var app = builder.Build();

#if (UseWebAssembly)
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
#else
if (!app.Environment.IsDevelopment())
#endif
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
#if (UseServer && UseWebAssembly)
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(TrailblazorApp.Client._Imports).Assembly);
#elif (UseServer)
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
#else
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(TrailblazorApp.Client._Imports).Assembly);
#endif
#if (telemetry && UseWebAssembly)

// In Development the WebAssembly client sends its counts here, and the server passes them on to the collector over
// OTLP/HTTP. Production needs an endpoint of its own that checks who is sending.
if (app.Environment.IsDevelopment())
{
    app.MapPost("/_otlp/v1/metrics", async (HttpRequest request, IHttpClientFactory clients, IConfiguration config) =>
    {
        var collector = (config["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? "http://localhost:4318").TrimEnd('/');
        using var metrics = new StreamContent(request.Body);
        metrics.Headers.ContentType = new("application/x-protobuf");
        try
        {
            using var response = await clients.CreateClient("otlp").PostAsync($"{collector}/v1/metrics", metrics);
            return Results.StatusCode((int)response.StatusCode);
        }
        catch (HttpRequestException)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }
        catch (TaskCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
        }
    }).WithMetadata(new SkipStatusCodePagesAttribute());
}
#endif

app.Run();
