using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Trailblazor.BrowserTests.Host;

// The host's culture comes in ?culture=, which BrowserTest adds as it asks for WebAssembly, and which is empty for the
// invariant culture; without it, WebAssembly would take the browser's.
var search = OperatingSystem.IsBrowser()
    ? JSHost.GlobalThis.GetPropertyAsJSObject("location")?.GetPropertyAsString("search") : null;
var query = HttpUtility.ParseQueryString(search ?? "");
var name = query["culture"];
var culture = string.IsNullOrEmpty(name) ? CultureInfo.InvariantCulture : new CultureInfo(name);
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
// A test times clicks in WebAssembly with ?timing=on; the server's pages time them on the host started for that.
builder.Services.AddTrailblazor(options =>
{
    TestAppOptions.Configure(options);
    options.Telemetry.TimeInteractions = query["timing"] == "on";
});
await builder.Build().RunAsync();
