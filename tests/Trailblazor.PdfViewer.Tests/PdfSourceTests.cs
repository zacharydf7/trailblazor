using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor.PdfViewer.Tests;

public class PdfSourceTests
{
    [Fact]
    public void Equals_ShouldBeTrue_WhenUrlSourcesMatch()
    {
        var headers = new Dictionary<string, string> { ["X-Key"] = "1" };
        var sameHeaders = new Dictionary<string, string> { ["X-Key"] = "1" };

        Assert.Equal(PdfSource.FromUrl("/a.pdf", headers), PdfSource.FromUrl("/a.pdf", sameHeaders));
    }

    [Fact]
    public void Equals_ShouldBeFalse_WhenUrlsDiffer() =>
        Assert.NotEqual(PdfSource.FromUrl("/a.pdf"), PdfSource.FromUrl("/b.pdf"));

    [Fact]
    public void Equals_ShouldBeFalse_WhenHeadersDiffer()
    {
        var first = PdfSource.FromUrl("/a.pdf", new Dictionary<string, string> { ["X-Key"] = "1" });
        var second = PdfSource.FromUrl("/a.pdf", new Dictionary<string, string> { ["X-Key"] = "2" });

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Equals_ShouldBeFalse_WhenCredentialsDiffer() =>
        Assert.NotEqual(PdfSource.FromUrl("/a.pdf"), PdfSource.FromUrl("/a.pdf", withCredentials: true));

    [Fact]
    public void Equals_ShouldBeFalse_WhenFileInputSourcesComeFromSeparateSelections()
    {
        var input = new ElementReference("input");

        Assert.NotEqual(PdfSource.FromFileInput(input), PdfSource.FromFileInput(input));
    }

    [Fact]
    public void Equals_ShouldBeTrue_WhenComparingFileInputSourceToItself()
    {
        var source = PdfSource.FromFileInput(new ElementReference("input"));

        Assert.True(source.Equals(source));
    }

    [Fact]
    public void Equals_ShouldBeFalse_WhenComparingUrlToFileInput() =>
        Assert.False(PdfSource.FromUrl("/a.pdf").Equals(PdfSource.FromFileInput(new ElementReference("input"))));

    [Fact]
    public void Equals_ShouldBeFalse_WhenStreamSourcesComeFromSeparateCalls()
    {
        Func<CancellationToken, Task<Stream>> open = _ => Task.FromResult<Stream>(new MemoryStream());

        Assert.NotEqual(PdfSource.FromStream(open), PdfSource.FromStream(open));
    }

    [Fact]
    public void Equals_ShouldBeTrue_WhenComparingStreamSourceToWhereItIsServed()
    {
        var source = PdfSource.FromStream(_ => Task.FromResult<Stream>(new MemoryStream()));

        Assert.Equal(source, source.ServedFrom("http://localhost/_trailblazor/pdf-viewer/streams/1"));
    }

    [Fact]
    public void FromStream_ShouldThrow_WhenGivenNoFunction() =>
        Assert.Throws<ArgumentNullException>(() => PdfSource.FromStream(null!));

    [Fact]
    public void ImplicitConversion_ShouldCreateUrlSource_WhenGivenString()
    {
        PdfSource? source = "/a.pdf";

        Assert.Equal(PdfSource.FromUrl("/a.pdf"), source);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ImplicitConversion_ShouldGiveNoSource_WhenGivenNoUrl(string? url)
    {
        PdfSource? source = url;

        Assert.Null(source);
    }

    [Fact]
    public void FromUrl_ShouldThrow_WhenGivenEmptyUrl() =>
        Assert.Throws<ArgumentException>(() => PdfSource.FromUrl(""));

    [Fact]
    public void ToInterop_ShouldNameAStreamsDownload_WhenServed()
    {
        var source = PdfSource.FromStream(_ => Task.FromResult<Stream>(new MemoryStream())).ServedFrom("/streams/abc");

        var json = System.Text.Json.JsonSerializer.Serialize(source.ToInterop());

        Assert.Contains("\"fileName\":\"document.pdf\"", json);
    }

    [Fact]
    public void Equals_ShouldBeFalse_WhenBrowserFileSourcesComeFromSeparateCalls()
    {
        var upload = new TbFileUpload();
        var file = new ChosenFile("trail.pdf", 10);

        Assert.NotEqual(PdfSource.FromBrowserFile(upload, file), PdfSource.FromBrowserFile(upload, file));
    }

    [Fact]
    public void ToInterop_ShouldThrow_WhenTheUploadHasNotRenderedInteractively() =>
        Assert.Throws<InvalidOperationException>(() =>
            PdfSource.FromBrowserFile(new TbFileUpload(), new ChosenFile("trail.pdf", 10)).ToInterop());

    [Fact]
    public void ToInterop_ShouldLeaveTheNameToTheUrl_WhenGivenAUrl()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(PdfSource.FromUrl("/files/trail.pdf").ToInterop());

        Assert.Contains("\"fileName\":null", json);
    }

    private sealed class ChosenFile(string name, long size) : IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => default;
        public long Size => size;
        public string ContentType => "application/pdf";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
