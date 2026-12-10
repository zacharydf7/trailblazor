# Trailblazor.PdfViewer.Testing.Playwright

Playwright helpers that find and drive [Trailblazor.PdfViewer](https://www.nuget.org/packages/Trailblazor.PdfViewer)'s
`TbPdfViewer` in a real browser through its test contract: they wait until pages are drawn, draw regions with the
real mouse and read them in page units.

## Set up

Add it to the test project, at the same version as Trailblazor.PdfViewer:

```shell
dotnet add package Trailblazor.PdfViewer.Testing.Playwright --prerelease
```

```csharp
using Trailblazor.PdfViewer.Testing.Playwright;

var viewer = new TbPdfViewerLocator(page);
await viewer.WaitForReadyAsync();
await Expect(viewer.Regions()).ToHaveCountAsync(2);
```

The viewer's page, with its testing notes, is at
[trailblazor.dev/components/pdf-viewer](https://trailblazor.dev/components/pdf-viewer). MIT license.
