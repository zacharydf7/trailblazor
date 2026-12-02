<img src="assets/icon.svg" alt="" width="72" height="72">

# Trailblazor

An MIT-licensed Blazor UI component library for .NET 10: accessible by default, styled with design tokens and
cascade layers, and built on the browser's native `<dialog>` and Popover API, with a small script placing popups
beside what opens them.

## Why Trailblazor

- **Everything an app needs, with nothing given up.** Fields, pickers and file uploads, a data grid that sorts, pages
  and selects, a virtualized tree view, dialogs, menus, popovers, tabs, toasts and more, each accessible and themed,
  with fields and forms that work before the page is interactive.
- **Easy to test.** `Trailblazor.Testing` sets up bUnit with fakes for the browser, time and JavaScript, and
  `Trailblazor.Testing.Playwright` drives components by their labels, the way users do:
  `await page.Tb().Select("Size").ChooseAsync("Medium")`.
- **Built-in telemetry.** Label a control with `TelemetryName` and the components count how often people see it and
  use it. The counts go through OpenTelemetry to the dashboard you already have, so features that are shown but never
  used stand out. Nothing is recorded until the app listens, and nothing about the user is recorded at all.

Trailblazor is in development, and there are no packages yet. Try the components on the documentation site:
https://trailblazor.dev/. Once the packages are out, `dotnet new install Trailblazor.Templates` and
`dotnet new trailblazor-app` start an app set up with Trailblazor; Getting Started lists the options. For a coding
assistant, every page is also published as Markdown, listed in https://trailblazor.dev/llms.txt (or all in one file,
llms-full.txt).

Trailblazor works in static server rendering and in the Server, WebAssembly and Auto render modes. Blazor Hybrid,
such as .NET MAUI, isn't tested yet. It needs at least Chrome or Edge 133, Firefox 128 or Safari 17.5, for CSS
`light-dark()`, relative colors and the Popover API; newer features, such as `@scope`, are used only where the
browser has them.

## Repository layout

```text
src/
  Trailblazor/               styled components, CSS, JS module
  Trailblazor.Primitives/    headless behaviors (focus scope, dismissable layer, anchored positioning)
  Trailblazor.Analyzers/     build warnings for accessibility and usage mistakes
  Trailblazor.Icons.Material/  Google's Material Symbols as icons for TbIcon (paths under Apache 2.0)
  Trailblazor.Icons.Tabler/  Tabler Icons' outline and filled icons for TbIcon (MIT)
  Trailblazor.Localization/  translations of the built-in strings and CLDR plural rules: AddTrailblazorLocalization()
  Trailblazor.PdfViewer/     TbPdfViewer, a side package with pdf.js (Apache 2.0) and its built script
  Trailblazor.PdfViewer.Server/  the endpoint that serves PdfSource.FromStream documents: MapPdfViewerStreams()
  Trailblazor.PdfViewer.Testing/  a fake PDF viewer for bUnit tests of apps that use TbPdfViewer
  Trailblazor.PdfViewer.Testing.Playwright/  Playwright helpers that drive TbPdfViewer through its test contract
  pdf-viewer-core/           the PDF viewer's TypeScript, built with esbuild into Trailblazor.PdfViewer
  Trailblazor.Testing/       bUnit setup for consumers: this.AddTrailblazor()
  Trailblazor.Testing.Playwright/  Playwright helpers for consumers: page.Tb().Select("Size").ChooseAsync("Medium")
  Trailblazor.Testing.Server/  a test clock an app maps, so Playwright tests can move its server's timers
  Trailblazor.Templates/     dotnet new trailblazor-app, a Blazor Web App set up with Trailblazor
docs/Trailblazor.Docs/       WebAssembly docs site
tools/Trailblazor.Icons.Generator/  the trailblazor-icons dotnet tool: an icon class from a folder of SVG files, and
                             the Material and Tabler packs' classes
tests/
  Trailblazor.Tests/         bUnit unit tests
  Trailblazor.Testing.Server.Tests/  unit tests of the test clock, in their own project since they need ASP.NET Core
  Trailblazor.Analyzers.Tests/  analyzer tests, on generated code and on a real Razor build
  Trailblazor.BrowserTests/  Playwright browser tests
  Trailblazor.Benchmarks/    BenchmarkDotNet timings, run by hand (see CONTRIBUTING)
  Trailblazor.PdfViewer.Tests/  the PDF viewer's bUnit tests, and its contract scenarios against the fake viewer
  Trailblazor.PdfViewer.BrowserTests/  its Playwright tests and the same scenarios, against its test host
```

## Building

Requires the .NET 10 SDK.

```shell
dotnet build
dotnet test
```

## License

[MIT](LICENSE)
