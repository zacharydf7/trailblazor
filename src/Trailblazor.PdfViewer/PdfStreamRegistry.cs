using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Trailblazor.PdfViewer;

/// <summary>
/// The stream sources open in this app's viewers, each under an ID no one can guess, which the endpoint that
/// Trailblazor.PdfViewer.Server maps serves at <see cref="Path"/>. <c>AddPdfViewerStreams</c> registers it as a
/// singleton, since the endpoint runs outside the circuits that add to it.
/// </summary>
internal sealed class PdfStreamRegistry
{
    /// <summary>Where a stream is served, relative to the app's base path, followed by its ID.</summary>
    public const string Path = "_trailblazor/pdf-viewer/streams/";

    private readonly ConcurrentDictionary<string, Func<CancellationToken, Task<Stream>>> _streams = new();

    /// <summary>Serves a stream source until <see cref="Remove"/>, and returns its ID.</summary>
    public string Add(Func<CancellationToken, Task<Stream>> openStream)
    {
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        _streams[id] = openStream;
        return id;
    }

    public void Remove(string id) => _streams.TryRemove(id, out _);

    public Func<CancellationToken, Task<Stream>>? Find(string id) => _streams.GetValueOrDefault(id);
}
