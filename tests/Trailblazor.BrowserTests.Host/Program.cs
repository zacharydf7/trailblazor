using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Localization;
using Trailblazor.BrowserTests.Host;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing.Server;

var builder = WebApplication.CreateBuilder(args);

// A test that cuts a page's connection counts on finding its circuit again a few seconds later. A full run ends
// thousands of circuits a minute, so the hundred disconnected ones a server keeps by default go at once; they are
// kept for less time instead, so no more of them pile up.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DisconnectedCircuitMaxRetained = 100_000;
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromSeconds(30);
    })
    .AddInteractiveWebAssemblyComponents();
// The interaction timing tests start the host again with TimeInteractions=true.
builder.Services.AddTrailblazor(options =>
{
    TestAppOptions.Configure(options);
    options.Telemetry.TimeInteractions = builder.Configuration.GetValue<bool>("TimeInteractions");
});
// The test clock tests start the host again with TestClock=true, and move its clock over HTTP.
var testClock = builder.Configuration.GetValue<bool>("TestClock");
if (testClock)
{
    builder.Services.AddTrailblazorTestClock();
}

var app = builder.Build();

// A test opens a page in another culture with ?culture=de-DE; every other page keeps the machine's.
var culture = CultureInfo.CurrentCulture;
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture),
    SupportedCultures = [culture, new CultureInfo("de-DE")],
    SupportedUICultures = [culture, new CultureInfo("de-DE")],
    RequestCultureProviders = [new QueryStringRequestCultureProvider()],
});
// TRAILBLAZOR_CSP=strict sends the strictest Content Security Policy the library supports, with a new nonce for each
// response.
if (Environment.GetEnvironmentVariable("TRAILBLAZOR_CSP") == "strict")
{
    app.Use((context, next) =>
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        context.Items[StrictPolicy.NonceKey] = nonce;
        context.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy.For(nonce);
        return next();
    });
}

app.UseAntiforgery();
app.MapStaticAssets();
// A style sheet that takes `wait` milliseconds to arrive and holds the rules in `css`, if any. With `gate`, it ignores
// `wait` and arrives once /open-gate is requested with the same gate, however long that takes.
var gates = new ConcurrentDictionary<string, TaskCompletionSource>();
app.MapGet("/slow.css", async (int wait, string? css, string? gate, CancellationToken gone) =>
{
    await (gate is null ? Task.Delay(wait, gone) : gates.GetOrAdd(gate, _ => new()).Task.WaitAsync(gone));
    return Results.Text(css ?? "", "text/css");
});
app.MapGet("/open-gate", (string gate) => gates.GetOrAdd(gate, _ => new()).TrySetResult());
if (testClock)
{
    app.MapTrailblazorTestClock();
}

app.MapRazorComponents<App>().AddInteractiveServerRenderMode().AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Routes).Assembly);

app.Run();
