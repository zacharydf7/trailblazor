using System.Text;

namespace Trailblazor.Testing.Playwright;

/// <summary>A file the page saved through the save or folder dialog of <see cref="FakeBrowser.UseFakeBrowserAsync"/>.
/// </summary>
public sealed record SavedFile(string FileName, byte[] Content)
{
    /// <summary>The content read as UTF-8 text.</summary>
    public string Text => Encoding.UTF8.GetString(Content);

    /// <summary>The kinds of file the save dialog offered, with an empty description for a kind that had none. Empty
    /// for a file saved in a folder.</summary>
    public IReadOnlyList<SaveFileType> Types { get; init; } = [];

    /// <summary>Whether the save dialog left out its All files choice.</summary>
    public bool ExcludeAcceptAll { get; init; }
}
