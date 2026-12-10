# Trailblazor.Testing.Server

A test clock for the server of an app built with [Trailblazor](https://www.nuget.org/packages/Trailblazor), so
Playwright tests of an app running in its own process can move the app's timers, such as a toast's timer or a
debounce. The tests move it with Trailblazor.Testing.Playwright's `page.Tb().AdvanceTimeAsync` and
`page.Tb().SetTimeAsync`.

## Set up

Add it to the app, not the test project, at the same version as Trailblazor:

```shell
dotnet add package Trailblazor.Testing.Server --prerelease
```

Register and map the clock only in a test build or a test environment; each call throws in Production.

```csharp
// Program.cs, run with ASPNETCORE_ENVIRONMENT=Testing
using Trailblazor.Testing.Server;

var testing = builder.Environment.IsEnvironment("Testing");
if (testing)
{
    builder.Services.AddTrailblazorTestClock();
}

var app = builder.Build();
if (testing)
{
    app.MapTrailblazorTestClock();
}
```

The testing guide is at [trailblazor.dev/guides/testing](https://trailblazor.dev/guides/testing). MIT license.
