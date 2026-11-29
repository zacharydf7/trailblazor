using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>What the page did with the browser while <see cref="FakeBrowser.UseFakeBrowserAsync"/> stands in for it.
/// Each read throws when the page has no fake browser.</summary>
public sealed class TbBrowserLocator(ILocator document)
{
    /// <summary>The text the page copied to the clipboard, oldest first.</summary>
    public async Task<IReadOnlyList<string>> CopiedAsync() =>
        await document.EvaluateAsync<string[]?>("() => window.trailblazorFakeBrowser?.copied ?? null")
            ?? throw NotFaked();

    private static InvalidOperationException NotFaked() => new("This page has no fake browser; call "
        + "page.UseFakeBrowserAsync() before the page opens the app, or reload the page after.");
}
