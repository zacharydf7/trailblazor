using Microsoft.JSInterop;

namespace Trailblazor.Testing;

// A recording as the dictation button's script hands one over, read from these bytes.
internal sealed class RecordedAudio(byte[] audio) : IJSStreamReference
{
    public long Length => audio.Length;

    // As Blazor's does, it refuses a recording larger than the reader allows.
    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000,
        CancellationToken cancellationToken = default) => audio.Length > maxAllowedSize
        ? throw new ArgumentOutOfRangeException(nameof(maxAllowedSize), $"The recording of {audio.Length} bytes is "
            + $"larger than the {maxAllowedSize} allowed.")
        : ValueTask.FromResult<Stream>(new MemoryStream(audio, writable: false));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
