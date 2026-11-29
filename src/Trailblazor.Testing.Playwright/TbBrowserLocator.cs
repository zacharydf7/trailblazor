using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>What the page did with the browser, and what the browser answers, while
/// <see cref="FakeBrowser.UseFakeBrowserAsync"/> stands in for it. Each member throws when the page has no fake
/// browser.</summary>
public sealed class TbBrowserLocator(ILocator document)
{
    /// <summary>The text the page copied to the clipboard, oldest first.</summary>
    public async Task<IReadOnlyList<string>> CopiedAsync() =>
        await document.EvaluateAsync<string[]?>("() => window.trailblazorFakeBrowser?.copied ?? null")
            ?? throw NotFaked();

    /// <summary>Sets the color the user picks with the eyedropper from now on, as <c>#rrggbb</c>, or null, as at the
    /// start, for a user who cancels it.</summary>
    public Task SetPickedColorAsync(string? color) => SetAsync("pickedColor", color);

    private async Task SetAsync(string answer, object? value)
    {
        var faked = await document.EvaluateAsync<bool>("""
            (_, [answer, value]) => {
                const fake = window.trailblazorFakeBrowser;
                if (fake) {
                    fake[answer] = value;
                }
                return fake !== undefined;
            }
            """, new object?[] { answer, value });
        if (!faked)
        {
            throw NotFaked();
        }
    }

    private static InvalidOperationException NotFaked() => new("This page has no fake browser; call "
        + "page.UseFakeBrowserAsync() before the page opens the app, or reload the page after.");
}
