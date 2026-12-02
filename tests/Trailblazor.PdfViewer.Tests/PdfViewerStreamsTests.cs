using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trailblazor.PdfViewer.Server;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>Stream sources: the viewer serves them from the server's endpoint, which answers range requests.</summary>
public class PdfViewerStreamsTests : BunitContext
{
    private static readonly byte[] Document = [.. Enumerable.Range(0, 1000).Select(index => (byte)index)];

    private readonly FakePdfViewers _viewers;

    public PdfViewerStreamsTests()
    {
        this.AddTrailblazor();
        _viewers = Services.AddFakePdfViewers();
    }

    private static Func<CancellationToken, Task<Stream>> OpenDocument =>
        _ => Task.FromResult<Stream>(new MemoryStream(Document));

    /// <summary>The URL the browser was given for the source the fake viewer opened.</summary>
    private string ServedUrl()
    {
        var source = Assert.IsAssignableFrom<PdfSource>(_viewers.Viewer.Source);
        return JsonSerializer.SerializeToElement(source.ToInterop()).GetProperty("url").GetString()!;
    }

    private PdfStreamRegistry Streams => Services.GetRequiredService<PdfStreamRegistry>();

    [Fact]
    public void FromStream_ShouldOpenAUrlUnderTheAppsBase_WhenGivenToTheViewer()
    {
        var source = PdfSource.FromStream(OpenDocument);

        Render<TbPdfViewer>(parameters => parameters.Add(viewer => viewer.Source, source));

        Assert.Equal(source, _viewers.Viewer.Source);
        var url = ServedUrl();
        Assert.StartsWith("http://localhost/_trailblazor/pdf-viewer/streams/", url);
        Assert.NotNull(Streams.Find(url.Split('/')[^1]));
    }

    [Fact]
    public void FromStream_ShouldStopBeingServed_WhenTheSourceChanges()
    {
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.Source, PdfSource.FromStream(OpenDocument)));
        var id = ServedUrl().Split('/')[^1];

        viewer.Render(parameters => parameters.Add(component => component.Source, "/a.pdf"));

        Assert.Null(Streams.Find(id));
    }

    [Fact]
    public async Task FromStream_ShouldStopBeingServed_WhenTheViewerIsDisposed()
    {
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.Source, PdfSource.FromStream(OpenDocument)));
        var id = ServedUrl().Split('/')[^1];

        await viewer.Instance.DisposeAsync();

        Assert.Null(Streams.Find(id));
    }

    [Fact]
    public async Task MapPdfViewerStreams_ShouldAnswerARangeOfTheStream_WhenItsIdIsServed()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        await using var app = await StartAsync(token);
        var id = app.Services.GetRequiredService<PdfStreamRegistry>().Add(OpenDocument);
        using var client = Client(app);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"_trailblazor/pdf-viewer/streams/{id}");
        request.Headers.Range = new RangeHeaderValue(100, 199);

        using var response = await client.SendAsync(request, token);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal(Document[100..200], await response.Content.ReadAsByteArrayAsync(token));
        Assert.Equal(("application/pdf", "bytes", "no-store"), (response.Content.Headers.ContentType?.MediaType,
            response.Headers.AcceptRanges.Single(), response.Headers.CacheControl?.ToString()));
    }

    [Fact]
    public async Task MapPdfViewerStreams_ShouldAnswerNotFound_WhenTheIdIsUnknownOrRemoved()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        await using var app = await StartAsync(token);
        var streams = app.Services.GetRequiredService<PdfStreamRegistry>();
        var removed = streams.Add(OpenDocument);
        streams.Remove(removed);
        using var client = Client(app);

        var unknown = await client.GetAsync("_trailblazor/pdf-viewer/streams/0123456789abcdef", token);
        var gone = await client.GetAsync($"_trailblazor/pdf-viewer/streams/{removed}", token);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (unknown.StatusCode, gone.StatusCode));
    }

    private static async Task<WebApplication> StartAsync(CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddPdfViewerStreams();
        var app = builder.Build();
        app.MapPdfViewerStreams();
        await app.StartAsync(token);
        return app;
    }

    private static HttpClient Client(WebApplication app) => new()
    {
        BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
            .Addresses.Single() + "/"),
    };
}
