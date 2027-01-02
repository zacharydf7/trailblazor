# Trailblazor

A Blazor UI component library for apps on .NET 10 and .NET 11: accessible by default, styled with design tokens and
cascade layers, and built on the browser's native `<dialog>` and Popover API. It's MIT-licensed, apart from the
Material Symbols paths in Trailblazor.Icons.Material, which are Apache 2.0, and the pdf.js files that
Trailblazor.PdfViewer bundles, which are Apache 2.0 with BSD, MIT and CC0 parts.

The packages ship together, at one version:

- **Trailblazor**: the components, their styles and scripts, and an analyzer that checks your markup. It also
  translates the built-in strings into German, French, Spanish, Dutch, Polish, Italian, Portuguese, Japanese and
  Simplified Chinese, with plural rules, once `AddTrailblazorLocalization()` is called.
- **Trailblazor.Testing**: bUnit setup and a driver for each component, for testing apps built with Trailblazor.
- **Trailblazor.Testing.Playwright**: Playwright helpers that find components by role and label.
- **Trailblazor.Testing.Server**: a test clock for the app's server, so Playwright tests of an app running in its own
  process can move its timers.
- **Trailblazor.Icons.Material**: Material Symbols for `TbIcon`.
- **Trailblazor.Icons.Tabler**: Tabler Icons for `TbIcon`, outline and filled.
- **Trailblazor.Icons.Generator**: `trailblazor-icons`, a dotnet tool that turns a folder of SVG files into a class of
  icons for `TbIcon`.
- **Trailblazor.Templates**: `dotnet new trailblazor-app`, a Blazor Web App set up with Trailblazor, with optional tests
  and telemetry. Install it with `dotnet new install Trailblazor.Templates`.
- **Trailblazor.PdfViewer**: an optional side package with `TbPdfViewer`, a PDF viewer that draws pages with pdf.js.
- **Trailblazor.PdfViewer.Server**: serves `PdfSource.FromStream` documents to the viewer from your server.
- **Trailblazor.PdfViewer.Testing**: a fake viewer for bUnit tests of apps that use `TbPdfViewer`.
- **Trailblazor.PdfViewer.Testing.Playwright**: Playwright helpers that drive `TbPdfViewer` through its test
  contract.

## Supported browsers and hosting

Trailblazor needs at least Chrome or Edge 133, Firefox 134 or Safari 17.5. It works in static server rendering, in the
Server, WebAssembly and Auto render modes, and in standalone WebAssembly apps. Blazor Hybrid, such as .NET MAUI, isn't
tested.

## Set up

```shell
dotnet add package Trailblazor --prerelease
```

Register the services in `Program.cs`, in both projects of an app with a `.Client` project:

```csharp
builder.Services.AddTrailblazor();
```

Then add `<TbStyles />` and `<TbThemeHead />` to the `<head>` in `App.razor`, `<TbRoot />` to the layout, and
`@using Trailblazor` to `_Imports.razor`.

Getting started, the component pages and the guides are at [trailblazor.dev](https://trailblazor.dev/).
