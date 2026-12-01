# Trailblazor

An MIT-licensed Blazor UI component library for .NET 10: accessible by default, styled with design tokens and cascade
layers, and built on the browser's native `<dialog>` and Popover API.

The packages ship together, at one version:

- **Trailblazor**: the components, their styles and scripts, and an analyzer that checks your markup.
- **Trailblazor.Primitives**: the headless behaviors the components share.
- **Trailblazor.Testing**: bUnit setup and a driver for each component, for testing apps built with Trailblazor.
- **Trailblazor.Testing.Playwright**: Playwright helpers that find components by role and label.
- **Trailblazor.Testing.Server**: a test clock for the app's server, so Playwright tests of an app running in its own
  process can move its timers.
- **Trailblazor.Icons.Material**: Material Symbols for `TbIcon`.
- **Trailblazor.Localization**: German, French, Spanish, Dutch, Polish, Italian, Portuguese, Japanese and Simplified
  Chinese text for the components' built-in strings, with plural rules, set up with `AddTrailblazorLocalization()`.
- **Trailblazor.Templates**: `dotnet new trailblazor-app`, a Blazor Web App set up with Trailblazor, with optional tests
  and telemetry. Install it with `dotnet new install Trailblazor.Templates`.

Getting started, the component pages and the guides are at [trailblazor.dev](https://trailblazor.dev/).
