# Trailblazor.PdfViewer

`TbPdfViewer`, a PDF viewer for apps built with [Trailblazor](https://www.nuget.org/packages/Trailblazor): scrolling,
zoom, search, printing, and regions users draw, move and resize. It draws pages with pdf.js, which it bundles as static
web assets, and ships in its own package so apps without a viewer don't carry pdf.js.

## Set up

Set up Trailblazor first, then add the viewer at the same version:

```shell
dotnet add package Trailblazor.PdfViewer --prerelease
```

```razor
@using Trailblazor.PdfViewer

<TbPdfViewer Source="@("files/trail-guide.pdf")" />
```

On Blazor Server, Trailblazor.PdfViewer.Server opens a document your server reads. For tests, use
Trailblazor.PdfViewer.Testing with bUnit and Trailblazor.PdfViewer.Testing.Playwright in a browser.

The viewer's page is at [trailblazor.dev/components/pdf-viewer](https://trailblazor.dev/components/pdf-viewer). The
package's code is MIT-licensed. The pdf.js files it bundles are Apache 2.0, with BSD, MIT and CC0 parts, as
THIRD-PARTY-NOTICES.md in the package says.
