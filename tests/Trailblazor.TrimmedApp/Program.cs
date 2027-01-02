using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Trailblazor;
using Trailblazor.TrimmedApp;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.Services.AddTrailblazor(options => options.Telemetry.TimeInteractions = true);

await builder.Build().RunAsync();
