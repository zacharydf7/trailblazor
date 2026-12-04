namespace Trailblazor;

/// <summary>A folder the user chose with <see cref="IBrowserService.PickFolderAsync"/>, to save several files in.
/// Dispose of it once the files are saved.</summary>
public interface IBrowserFolder : IAsyncDisposable
{
    /// <summary>The folder's name, without its path, which the browser doesn't share.</summary>
    string Name { get; }

    /// <summary>Saves the stream as a file in the folder, replacing a file with the same name. The stream is read from
    /// its current position and left open.</summary>
    /// <exception cref="ArgumentException">The name isn't a plain file name such as <c>report.csv</c>: it's empty,
    /// <c>.</c> or <c>..</c>, or holds a <c>/</c> or <c>\</c>.</exception>
    Task SaveAsync(Stream content, string fileName);
}
