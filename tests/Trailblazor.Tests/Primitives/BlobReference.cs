using Microsoft.JSInterop;

namespace Trailblazor.Tests.Primitives;

/// <summary>Stands in for a Blob a script returns, which .NET reads as a stream, and records its release.</summary>
internal sealed class BlobReference(byte[] bytes) : IJSStreamReference
{
    public bool Released { get; private set; }

    public long Length => bytes.Length;

    // As Blazor's does, it refuses a Blob larger than the reader allows.
    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return bytes.Length > maxAllowedSize
            ? throw new ArgumentOutOfRangeException(nameof(maxAllowedSize))
            : ValueTask.FromResult<Stream>(new MemoryStream(bytes, writable: false));
    }

    public ValueTask DisposeAsync()
    {
        Released = true;
        return ValueTask.CompletedTask;
    }
}
