# Trailblazor.PdfViewer.Server

The server endpoint behind [Trailblazor.PdfViewer](https://www.nuget.org/packages/Trailblazor.PdfViewer)'s
`PdfSource.FromStream`. A viewer rendered on the server shows a document the server reads, with range requests, and
no PDF bytes cross the circuit.

## Set up

Add it to the server project, at the same version as Trailblazor.PdfViewer:

```shell
dotnet add package Trailblazor.PdfViewer.Server --prerelease
```

```csharp
using Trailblazor.PdfViewer.Server;

builder.Services.AddPdfViewerStreams();

var app = builder.Build();
app.MapPdfViewerStreams();
```

Add authorization to the endpoint that `MapPdfViewerStreams` returns, as you would for any file the app serves.

The viewer's page is at [trailblazor.dev/components/pdf-viewer](https://trailblazor.dev/components/pdf-viewer). MIT
license.
