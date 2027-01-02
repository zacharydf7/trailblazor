using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor.PdfViewer;

/// <summary>
/// Where a document comes from. Opening one sends no PDF bytes over the Blazor circuit: the browser fetches a URL
/// itself, using range requests when the server supports them, and reads a local file itself.
/// </summary>
public sealed class PdfSource : IEquatable<PdfSource>
{
    private readonly string? _url;
    private readonly IReadOnlyDictionary<string, string>? _headers;
    private readonly bool _withCredentials;
    private readonly ElementReference? _fileInput;
    private readonly TbFileUpload? _upload;
    private readonly IBrowserFile? _file;
    private readonly Func<CancellationToken, Task<Stream>>? _openStream;
    /// <summary>Tells one file selection or stream source from another, since nothing else about them can.</summary>
    private readonly Guid _selection;

    private PdfSource(string url, IReadOnlyDictionary<string, string>? headers, bool withCredentials)
    {
        _url = url;
        _headers = headers;
        _withCredentials = withCredentials;
    }

    private PdfSource(ElementReference fileInput)
    {
        _fileInput = fileInput;
        _selection = Guid.NewGuid();
    }

    private PdfSource(TbFileUpload upload, IBrowserFile file)
    {
        _upload = upload;
        _file = file;
        _selection = Guid.NewGuid();
    }

    private PdfSource(Func<CancellationToken, Task<Stream>> openStream, string? url, Guid selection)
    {
        _openStream = openStream;
        _url = url;
        _selection = selection;
    }

    /// <summary>
    /// A URL the browser fetches, with optional request headers and cross-origin credentials. A relative URL resolves
    /// against the page's base address, as a link's does. For a URL on the page's own origin, the viewer adds
    /// <c>Cache-Control: no-cache</c> unless <paramref name="headers"/> sets <c>Cache-Control</c>, so Chromium fetches
    /// its ranges together; set <c>Cache-Control</c> yourself to keep the browser's cache.
    /// </summary>
    public static PdfSource FromUrl(string url, IReadOnlyDictionary<string, string>? headers = null,
        bool withCredentials = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(url);
        return new PdfSource(url, headers, withCredentials);
    }

    /// <summary>
    /// The file currently selected in an <c>&lt;input type="file"&gt;</c>. Each call counts as a new source, so create
    /// one when the selection changes rather than during rendering.
    /// </summary>
    public static PdfSource FromFileInput(ElementReference fileInput) => new(fileInput);

    /// <summary>
    /// A file chosen in or dropped on a <see cref="TbFileUpload"/>. The browser reads it, so it opens without being
    /// uploaded. Any file the field lists opens, including one an appending field kept from an earlier choice. Each
    /// call counts as a new source, so create one when the file to show changes rather than during rendering.
    /// </summary>
    public static PdfSource FromBrowserFile(TbFileUpload upload, IBrowserFile file)
    {
        ArgumentNullException.ThrowIfNull(upload);
        ArgumentNullException.ThrowIfNull(file);
        return new(upload, file);
    }

    /// <summary>
    /// A document the server reads, such as a file in storage or a row in a database, for a viewer rendered on the
    /// server. The browser fetches it from the endpoint that <c>MapPdfViewerStreams</c> in
    /// <c>Trailblazor.PdfViewer.Server</c> maps, with range requests, so no PDF bytes cross the circuit. Each call
    /// counts as a new source, so create one when the document changes rather than during rendering.
    /// <paramref name="openStream"/> runs once for each request the browser makes, often several at once, inside
    /// that HTTP request rather than in your component's circuit, so it can't use the component's scoped services.
    /// Return a new stream each time, which is disposed after the response. One that can seek, such as a <see cref="FileStream"/>,
    /// lets the browser fetch only the parts it needs.
    /// </summary>
    public static PdfSource FromStream(Func<CancellationToken, Task<Stream>> openStream)
    {
        ArgumentNullException.ThrowIfNull(openStream);
        return new(openStream, null, Guid.NewGuid());
    }

    /// <summary>
    /// Lets a URL be used directly as a source, resolved as <see cref="FromUrl"/> resolves it. A null or empty URL gives
    /// no source, so a bound URL that hasn't been set yet leaves the viewer empty.
    /// </summary>
    public static implicit operator PdfSource?(string? url) => string.IsNullOrEmpty(url) ? null : FromUrl(url);

    /// <summary>The function that opens a stream source's document, or null for any other source.</summary>
    internal Func<CancellationToken, Task<Stream>>? OpenStream => _openStream;

    /// <summary>
    /// The URL a link to the document can use, which only a relative or http(s) URL source has. A data: URL would put the
    /// whole document in the page.
    /// </summary>
    internal string? LinkUrl => _url is not null && _openStream is null && IsWebUrl(_url) ? _url : null;

    /// <summary>
    /// The source as a log may name it: a web URL without the parts that can hold a secret, which are its user name and
    /// password, query and fragment, and otherwise only what kind of source it is.
    /// </summary>
    internal string LogName => _openStream is not null ? "a stream source" : _url is null ? "a chosen file"
        : IsWebUrl(_url) ? Regex.Replace(_url.Split('?', '#')[0], "^([^/]*//)[^/]*@", "$1") : $"a {_url[..(_url.IndexOf(':') + 1)]} URL";

    private static bool IsWebUrl(string url)
    {
        var colon = url.IndexOf(':');
        return colon < 0 || url.AsSpan(0, colon).IndexOfAny('/', '?', '#') >= 0
            || url.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>This stream source, served from <paramref name="url"/>, which equals the source it came from.</summary>
    internal PdfSource ServedFrom(string url) => new(_openStream!, url, _selection);

    /// <summary>
    /// Whether two sources are the same document: the same URL with the same options, or the same file input or
    /// stream source. The viewer opens a document again only when its source isn't equal to the last one, or when asked
    /// to by <see cref="PdfViewerController.ReloadAsync"/> or its Retry button.
    /// </summary>
    public bool Equals(PdfSource? other)
    {
        if (other is null)
        {
            return false;
        }
        if (_selection != Guid.Empty || other._selection != Guid.Empty)
        {
            return _selection == other._selection;
        }
        return _url == other._url && _withCredentials == other._withCredentials
            && HeadersEqual(_headers, other._headers);
    }

    /// <summary>Whether <paramref name="obj"/> is a source equal to this one.</summary>
    public override bool Equals(object? obj) => Equals(obj as PdfSource);

    /// <summary>A hash code that agrees with <see cref="Equals(PdfSource?)"/>.</summary>
    public override int GetHashCode() =>
        _selection == Guid.Empty ? HashCode.Combine(_url, _withCredentials) : _selection.GetHashCode();

    /// <summary>
    /// The shape the viewer's JavaScript expects. A stream source has to be served first, which gives it its URL.
    /// </summary>
    internal object ToInterop() => _file is { } file
        ? new
        {
            kind = "browser-file",
            input = _upload!.InputElement ?? throw new InvalidOperationException(
                "The TbFileUpload hasn't rendered yet, so it has no file input to read the file from. Create the source "
                + "after the field renders."),
            // The field's own test for the same file, so one of two with the same name and size opens.
            name = file.Name,
            size = file.Size,
            lastModified = file.LastModified.ToUnixTimeMilliseconds(),
        }
        : _fileInput is { } input
        ? new { kind = "file-input", input }
        : new
        {
            kind = "url",
            url = _url ?? throw new InvalidOperationException("A stream source opens only through TbPdfViewer."),
            headers = _headers,
            withCredentials = _withCredentials,
            // A stream's URL is the viewer's own endpoint, with no name in it to download under.
            fileName = _openStream is null ? null : "document.pdf",
        };

    private static bool HeadersEqual(IReadOnlyDictionary<string, string>? left,
        IReadOnlyDictionary<string, string>? right)
    {
        if (left is null || right is null)
        {
            return ReferenceEquals(left, right);
        }
        return left.Count == right.Count
            && left.All(pair => right.TryGetValue(pair.Key, out var value) && value == pair.Value);
    }
}
