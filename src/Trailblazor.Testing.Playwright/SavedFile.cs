using System.Text;

namespace Trailblazor.Testing.Playwright;

/// <summary>A file the page saved through the save dialog of <see cref="FakeBrowser.UseFakeBrowserAsync"/>.</summary>
public sealed record SavedFile(string FileName, byte[] Content)
{
    /// <summary>The content read as UTF-8 text.</summary>
    public string Text => Encoding.UTF8.GetString(Content);
}
