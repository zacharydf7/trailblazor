# Trailblazor.Templates

`dotnet new trailblazor-app`, a Blazor Web App set up with [Trailblazor](https://www.nuget.org/packages/Trailblazor):
its services, styles, theme and root are in place, with a page that opens a dialog and shows a toast. Options add a
bUnit and Playwright test project and telemetry.

## Set up

```shell
dotnet new install Trailblazor.Templates
dotnet new trailblazor-app --name TrailLog
cd TrailLog
dotnet run --project TrailLog
```

`dotnet new trailblazor-app --help` lists the options, such as `--interactivity Auto`, `--tests` and `--telemetry`.

Getting started is at [trailblazor.dev/guides/getting-started](https://trailblazor.dev/guides/getting-started). MIT
license.
