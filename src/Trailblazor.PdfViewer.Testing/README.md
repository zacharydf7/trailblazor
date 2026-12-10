# Trailblazor.PdfViewer.Testing

A fake PDF viewer for bUnit tests of apps that use
[Trailblazor.PdfViewer](https://www.nuget.org/packages/Trailblazor.PdfViewer). It takes the browser's place, so a
test can set what the document holds and drive the viewer as a user would, such as by drawing a region. Use it with
Trailblazor.Testing.

## Set up

Add it to the test project, at the same version as Trailblazor.PdfViewer:

```shell
dotnet add package Trailblazor.PdfViewer.Testing --prerelease
```

```csharp
using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

this.AddTrailblazor();                        // Trailblazor.Testing's setup, with an interactive renderer
var viewer = Services.AddFakePdfViewer();     // before rendering
var page = Render<RegionEditor>();            // a page whose viewer has the draw tool on
await viewer.LoadDocumentAsync(pageCount: 3);

await viewer.SimulateDrawAsync(new PageRect(100, 150, 200, 40));
```

`Services.AddFakePdfViewers()` gives one fake for each viewer on a page with several. The viewer's page, with its
testing notes, is at [trailblazor.dev/components/pdf-viewer](https://trailblazor.dev/components/pdf-viewer). MIT
license.
